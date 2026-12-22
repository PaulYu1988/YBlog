using Microsoft.AspNetCore.Mvc;
using YBlog.Extensions;
using YBlog.Models.Enums;
using YBlog.Services;

namespace YBlog.Areas.Common.Controllers
{
    [Area("Common")]
    public class UploadController : Controller
    {
        private const long MaxFileSize = 5 * 1024 * 1024;
        protected IWebHostEnvironment _env;
        protected IUploadService _uploadService;
        public UploadController(IWebHostEnvironment env, IUploadService uploadService)
        {
            _env = env;
            _uploadService = uploadService;
        }
        [HttpPost]
        public async Task<IActionResult> IndexAsync(string? source)
        {
            var uploadSource = Enum.TryParse<EnumUploadSources>(source, true, out var parsedSource) && Enum.IsDefined(typeof(EnumUploadSources), parsedSource)
                ? parsedSource
                : EnumUploadSources.Article;
            var ip = Request.GetRequestIpAddress();
            var userState = Request.GetUserState();
            if (!userState.IsLogin)
            {
                await _uploadService.RecordFailAsync(null, uploadSource, null, "未登录或登录已过期", ip);
                return this.Unauthorized();
            }
            if (userState.Type == EnumUserTypes.Common)
            {
                await _uploadService.RecordFailAsync(userState.Id, uploadSource, null, "普通用户无法上传图片", ip);
                return this.Forbid();
            }
            if (!Request.Form.Files.Any())
            {
                await _uploadService.RecordFailAsync(userState.Id, uploadSource, null, "未选择上传文件", ip);
                return this.BadRequest();
            }
            var file = Request.Form.Files[0];
            var extension = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(extension))
            {
                await _uploadService.RecordFailAsync(userState.Id, uploadSource, file.FileName, "无法获取文件扩展名", ip);
                return this.BadRequest();
            }
            extension = extension.ToLower();
            var allowedExtensions = new string[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp" };
            if (!allowedExtensions.Contains(extension))
            {
                await _uploadService.RecordFailAsync(userState.Id, uploadSource, file.FileName, $"不支持的文件类型：{extension}", ip);
                return this.BadRequest();
            }
            if (file.Length > MaxFileSize)
            {
                await _uploadService.RecordFailAsync(userState.Id, uploadSource, file.FileName, "文件大小不能超过5MB", ip);
                return this.BadRequest();
            }
            try
            {
                var header = new byte[12];
                int read;
                using (var stream = file.OpenReadStream())
                {
                    read = await stream.ReadAsync(header.AsMemory(0, header.Length));
                }
                if (read < 8 || !IsImage(header, read))
                {
                    await _uploadService.RecordFailAsync(userState.Id, uploadSource, file.FileName, "文件内容不是有效的图片", ip);
                    return this.BadRequest();
                }
                var newFileName = $"{DateTime.Now.ToString("HHmmssfff")}{extension}";
                var path = $"{DateTime.Now.ToString("yyyyMMdd")}";
                var url = $"/upload/{path}/{newFileName}";
                var filePath = $"{_env.WebRootPath}\\upload\\{path}";
                if (!Directory.Exists(filePath))
                {
                    Directory.CreateDirectory(filePath);
                }
                using (FileStream filestream = System.IO.File.Create($"{filePath}\\{newFileName}"))
                {
                    await file.CopyToAsync(filestream);
                    filestream.Flush();
                }
                await _uploadService.RecordSuccessAsync(userState.Id, uploadSource, url, ip);
                return this.Success(new { location = url });
            }
            catch (Exception ex)
            {
                await _uploadService.RecordFailAsync(userState.Id, uploadSource, file.FileName, $"上传失败：{ex.Message}", ip);
                return this.InternalServerError();
            }
        }
        private bool IsImage(byte[] data, int length)
        {
            if (length < 2)
            {
                return false;
            }
            // 检查 JPEG 文件头
            if (length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            {
                return true;
            }

            // 检查 PNG 文件头
            if (length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 && data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
            {
                return true;
            }

            // 检查 GIF 文件头（GIF87a / GIF89a）
            if (length >= 6
                && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38
                && (data[4] == 0x37 || data[4] == 0x39) && data[5] == 0x61)
            {
                return true;
            }

            // 检查 BMP 文件头
            if (data[0] == 0x42 && data[1] == 0x4D)
            {
                return true;
            }

            // 检查 WEBP 文件头
            if (length >= 12 && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 && data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
            {
                return true;
            }

            return false;
        }
    }
}
