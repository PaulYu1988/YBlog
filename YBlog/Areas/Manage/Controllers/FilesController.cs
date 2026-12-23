using Microsoft.AspNetCore.Mvc;
using YBlog.Models.Custom;
using YBlog.Attributes;
using YBlog.Extensions;
using YBlog.Services;
using YBlog.Models.Enums;

namespace YBlog.Areas.Manage.Controllers
{
    [Area("Manage")]
    [ManagePostLogin]
    public class FilesController : Controller
    {
        protected IWebHostEnvironment _env;
        protected IOperationService _operationService;
        private static readonly SemaphoreSlim ClearThumbnailCacheLock = new(1, 1);
        public FilesController(IWebHostEnvironment env, IOperationService operationService)
        {
            _env = env;
            _operationService = operationService;
        }
        [HttpGet]
        public IActionResult Index(string? path)
        {
            ViewBag.Path = path;
            var fileItems = new List<FileItem>();
            var directoryItems = new List<DirectoryItem>();
            var filePath = Path.GetFullPath(_env.WebRootPath);
            var currPath = ResolvePath(path);
            if (currPath == null)
            {
                return this.NotFound();
            }
            if (Directory.Exists(currPath))
            {
                ViewBag.Exists = true;
                var currentDirectoryInfo = new DirectoryInfo(currPath);
                var parentDirectoryInfo = currentDirectoryInfo.Parent;
                var parent = parentDirectoryInfo?.FullName ?? string.Empty;
                if (parent.Contains(filePath))
                {
                    parent = parent.Replace(filePath, string.Empty);
                }
                else
                {
                    parent = string.Empty;
                }
                ViewBag.Parent = parent;
                var files = Directory.GetFiles(currPath);
                foreach (var f in files)
                {
                    var fileInfo = new FileInfo(f);
                    var fileItem = new FileItem()
                    {
                        Name = fileInfo.Name,
                        Extension = fileInfo.Extension.ToLower(),
                        RelativePath = f.Replace(filePath, string.Empty),
                        CreationTime = fileInfo.CreationTime
                    };
                    fileItems.Add(fileItem);
                }
                ViewBag.FileItems = fileItems.OrderByDescending(x => x.CreationTime).ToList();
                var directories = Directory.GetDirectories(currPath);
                foreach (var d in directories)
                {
                    var directoryInfo = new DirectoryInfo(d);
                    var directoryItem = new DirectoryItem()
                    {
                        Name = directoryInfo.Name,
                        RelativePath = d.Replace(filePath, string.Empty),
                        CreationTime = directoryInfo.CreationTime
                    };
                    directoryItems.Add(directoryItem);
                }
                ViewBag.DirectoryItems = directoryItems.OrderByDescending(x => x.CreationTime).ToList(); ;
            }
            return View();
        }

        [HttpDelete]
        public async Task<IActionResult> DeleteAsync(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return this.BadRequest();
            }
            var userState = Request.GetUserState();
            var currPath = ResolvePath(id);
            if (currPath == null)
            {
                return this.NotFound();
            }
            if (System.IO.File.Exists(currPath))
            {
                try
                {
                    System.IO.File.Delete(currPath);
                    await _operationService.CreateAsync(userState.Id, EnumOperationTypes.Delete, EnumOperationReferenceTypes.File, null, id);
                    return this.Success();
                }
                catch (Exception ex)
                {
                    return this.InternalServerError(ex);
                }
            }
            else
            {
                return this.NotFound();
            }
        }

        [HttpPost]
        public async Task<IActionResult> ClearThumbnailCacheAsync()
        {
            if (!await ClearThumbnailCacheLock.WaitAsync(0))
            {
                Response.StatusCode = StatusCodes.Status409Conflict;
                return Json(new
                {
                    Message = "正在清理缩略图缓存，请稍候"
                });
            }
            try
            {
                var cachePath = Path.Combine(_env.ContentRootPath, "imagecache");
                long totalBytes = 0;
                if (Directory.Exists(cachePath))
                {
                    foreach (var file in Directory.EnumerateFiles(cachePath, "*", SearchOption.AllDirectories))
                    {
                        totalBytes += new FileInfo(file).Length;
                    }
                    Directory.Delete(cachePath, true);
                    Directory.CreateDirectory(cachePath);
                }
                var sizeMB = Math.Round(totalBytes / 1024d / 1024d, 2);
                return this.Success(new
                {
                    SizeMB = sizeMB
                });
            }
            catch (Exception ex)
            {
                return this.InternalServerError(new
                {
                    ex.Message
                });
            }
            finally
            {
                ClearThumbnailCacheLock.Release();
            }
        }

        private string? ResolvePath(string? relativePath)
        {
            try
            {
                var webRoot = Path.GetFullPath(_env.WebRootPath);
                var rel = (relativePath ?? string.Empty).TrimStart('/', '\\');
                var fullPath = Path.GetFullPath(Path.Combine(webRoot, rel));
                if (!fullPath.Equals(webRoot, StringComparison.OrdinalIgnoreCase) &&
                    !fullPath.StartsWith(webRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
                return fullPath;
            }
            catch
            {
                return null;
            }
        }
    }
}
