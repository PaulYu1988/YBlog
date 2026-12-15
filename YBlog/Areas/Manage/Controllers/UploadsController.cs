using Microsoft.AspNetCore.Mvc;
using YBlog.Attributes;
using YBlog.Extensions;
using YBlog.Models.Enums;
using YBlog.Models.Queries;
using YBlog.Services;

namespace YBlog.Areas.Manage.Controllers
{
    [Area("Manage")]
    [ManagePostLogin]
    public class UploadsController : Controller
    {
        protected IWebHostEnvironment _env;
        protected IUploadService _uploadService;
        protected IOperationService _operationService;
        public UploadsController(IWebHostEnvironment env, IUploadService uploadService, IOperationService operationService)
        {
            _env = env;
            _uploadService = uploadService;
            _operationService = operationService;
        }
        public async Task<IActionResult> IndexAsync(UploadPagedQuery query)
        {
            var items = await _uploadService.GetAsync(query);
            ViewBag.Query = query;
            return View(items);
        }
        [HttpDelete]
        public async Task<IActionResult> IndexAsync(int id)
        {
            var item = await _uploadService.GetByIdAsync(id);
            if (item == null)
            {
                return this.NotFound();
            }
            var result = await _uploadService.DeleteByIdAsync(id);
            if (result)
            {
                DeleteUploadFile(item.Path);
                var userState = Request.GetUserState();
                await _operationService.CreateAsync(userState.Id, EnumOperationTypes.Delete, EnumOperationReferenceTypes.File, null, item.Path);
                return this.Success();
            }
            return this.InternalServerError();
        }
        private void DeleteUploadFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            try
            {
                var relativePath = path.Split('?', '#')[0];
                if (!relativePath.StartsWith("/upload/", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                var webRoot = Path.GetFullPath(_env.WebRootPath);
                var fullPath = Path.GetFullPath(Path.Combine(webRoot, relativePath.TrimStart('/', '\\')));
                if (!fullPath.StartsWith(webRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
            catch
            {
            }
        }
    }
}
