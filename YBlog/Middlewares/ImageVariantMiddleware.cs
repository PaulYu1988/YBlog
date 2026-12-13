using System.Security.Cryptography;
using System.Text;
using SkiaSharp;

namespace YBlog.Middlewares
{
    public class ImageVariantOptions
    {
        public HashSet<(int Width, int Height)> Sizes { get; } = new();

        public static ImageVariantOptions FromConfiguration(IConfiguration configuration)
        {
            var options = new ImageVariantOptions();
            var values = configuration.GetSection("ImageVariants:Sizes").Get<string[]>();
            if (values != null)
            {
                foreach (var value in values)
                {
                    var parts = value?.Trim().Split('x', 'X');
                    if (parts != null && parts.Length == 2
                        && int.TryParse(parts[0], out var width) && int.TryParse(parts[1], out var height)
                        && width > 0 && height > 0 && width <= 2000 && height <= 2000)
                    {
                        options.Sizes.Add((width, height));
                    }
                }
            }
            if (options.Sizes.Count == 0)
            {
                options.Sizes.Add((240, 160));
            }
            return options;
        }
    }

    public class ImageVariantMiddleware
    {
        private const long MaxDecodedPixels = 30_000_000;
        private const int JpegQuality = 80;
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp" };
        private readonly RequestDelegate _next;
        private readonly string _webRootPath;
        private readonly string _cacheRootPath;
        private readonly ImageVariantOptions _options;
        private readonly SemaphoreSlim _gate = new(Math.Min(4, Environment.ProcessorCount));

        public ImageVariantMiddleware(RequestDelegate next, IWebHostEnvironment environment, ImageVariantOptions options)
        {
            _next = next;
            _webRootPath = Path.GetFullPath(environment.WebRootPath);
            _cacheRootPath = Path.Combine(environment.ContentRootPath, "imagecache");
            _options = options;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var request = context.Request;
            if (_options.Sizes.Count == 0
                || (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
                || !request.Path.StartsWithSegments("/upload", StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }

            var widthValues = request.Query["width"];
            var heightValues = request.Query["height"];
            if (widthValues.Count == 0 && heightValues.Count == 0)
            {
                await _next(context);
                return;
            }

            if (!int.TryParse(widthValues.ToString(), out var width)
                || !int.TryParse(heightValues.ToString(), out var height)
                || !_options.Sizes.Contains((width, height)))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            var relativePath = request.Path.Value ?? string.Empty;
            if (!AllowedExtensions.Contains(Path.GetExtension(relativePath).ToLowerInvariant()))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            string sourcePath;
            try
            {
                sourcePath = Path.GetFullPath(Path.Combine(_webRootPath, relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
            }
            catch (Exception)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            if (!sourcePath.StartsWith(_webRootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            var sourceInfo = new FileInfo(sourcePath);
            if (!sourceInfo.Exists)
            {
                await _next(context);
                return;
            }

            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{relativePath.ToLowerInvariant()}|{sourceInfo.LastWriteTimeUtc.Ticks}|{width}x{height}")))[..32];
            var cachePath = Path.Combine(_cacheRootPath, key[..2], key + ".jpg");
            var etag = $"\"{key}\"";

            context.Response.Headers.ETag = etag;
            context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
            if (request.Headers.IfNoneMatch == etag)
            {
                context.Response.StatusCode = StatusCodes.Status304NotModified;
                return;
            }

            if (!File.Exists(cachePath))
            {
                bool generated;
                await _gate.WaitAsync(context.RequestAborted);
                try
                {
                    generated = File.Exists(cachePath) || TryGenerateVariant(sourcePath, cachePath, width, height);
                }
                finally
                {
                    _gate.Release();
                }
                if (!generated)
                {
                    // 解码失败或原图小于目标尺寸时不放大，退回原图
                    context.Response.Headers.Remove("ETag");
                    context.Response.Headers.Remove("Cache-Control");
                    await _next(context);
                    return;
                }
            }

            var cacheInfo = new FileInfo(cachePath);
            context.Response.ContentType = "image/jpeg";
            context.Response.ContentLength = cacheInfo.Length;
            if (HttpMethods.IsHead(request.Method))
            {
                return;
            }
            await context.Response.SendFileAsync(cachePath, context.RequestAborted);
        }

        private static bool TryGenerateVariant(string sourcePath, string cachePath, int width, int height)
        {
            using var sourceStream = File.OpenRead(sourcePath);
            using var codec = SKCodec.Create(sourceStream);
            if (codec == null)
            {
                return false;
            }
            var info = codec.Info;
            if ((long)info.Width * info.Height > MaxDecodedPixels)
            {
                return false;
            }
            using var bitmap = SKBitmap.Decode(codec);
            if (bitmap == null)
            {
                return false;
            }
            using var finalImage = ResizeCover(bitmap, width, height);
            if (finalImage == null)
            {
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
            var tempPath = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writeStream = File.Create(tempPath))
                using (var jpegData = finalImage.Encode(SKEncodedImageFormat.Jpeg, JpegQuality))
                {
                    jpegData.SaveTo(writeStream);
                }
                File.Move(tempPath, cachePath, true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            return true;
        }

        // 与 GenerateThumbnailAsync 相同的逻辑：等比缩放至恰好覆盖目标尺寸后居中裁剪；原图小于目标尺寸时返回 null（不放大）。
        private static SKImage? ResizeCover(SKBitmap bitmap, int width, int height)
        {
            var newWidth = 0;
            var newHeight = 0;
            var canCover = false;
            if (bitmap.Width >= width)
            {
                newWidth = width;
                newHeight = (width * bitmap.Height) / bitmap.Width;
                if (newHeight >= height)
                {
                    canCover = true;
                }
            }
            if (!canCover && bitmap.Height >= height)
            {
                newHeight = height;
                newWidth = (height * bitmap.Width) / bitmap.Height;
                if (newWidth >= width)
                {
                    canCover = true;
                }
            }
            if (!canCover)
            {
                return null;
            }
            using (var resized = bitmap.Resize(new SKImageInfo(newWidth, newHeight), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)))
            {
                if (resized == null)
                {
                    return null;
                }
                using (var surface = SKSurface.Create(new SKImageInfo(width, height)))
                {
                    if (surface == null)
                    {
                        return null;
                    }
                    var canvas = surface.Canvas;
                    using (var image = SKImage.FromBitmap(resized))
                    {
                        if (newWidth == width)
                        {
                            canvas.DrawImage(image, new SKPoint(0, (height - newHeight) / 2));
                        }
                        else
                        {
                            canvas.DrawImage(image, new SKPoint((width - newWidth) / 2, 0));
                        }
                    }
                    return surface.Snapshot();
                }
            }
        }
    }

    public static class ImageVariantExtensions
    {
        public static IApplicationBuilder UseImageVariants(this IApplicationBuilder app)
        {
            var options = ImageVariantOptions.FromConfiguration(app.ApplicationServices.GetRequiredService<IConfiguration>());
            return app.UseMiddleware<ImageVariantMiddleware>(options);
        }
    }
}
