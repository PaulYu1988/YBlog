using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Text.RegularExpressions;
using YBlog.Attributes;
using YBlog.Extensions;
using YBlog.Models.Enums;
using YBlog.Models.Queries;
using YBlog.Models.Requests;
using YBlog.Services;
using Ganss.Xss;

namespace YBlog.Areas.Manage.Controllers
{
    [Area("Manage")]
    [ManagePostLogin]
    public class ArticlesController : Controller
    {
        private static readonly Regex ImgSourceRegex = new Regex(@"<img\b[^<>]*?\bsrc[\s\t\r\n]*=[\s\t\r\n]*[""']?[\s\t\r\n]*(?<imgUrl>[^\s\t\r\n""'<>]*)[^<>]*?/?[\s\t\r\n]*>");

        protected IWebHostEnvironment _env;
        protected IArticleService _articleService;
        protected ICategoryService _categoryService;
        protected ITagService _tagService;
        protected ICacheService _cacheService;
        protected IOperationService _operationService;
        protected IUploadService _uploadService;
        public ArticlesController(IWebHostEnvironment env, IArticleService articleService, ICategoryService categoryService, ITagService tagService, ICacheService cacheService, IOperationService operationService, IUploadService uploadService)
        {
            _env = env;
            _articleService = articleService;
            _categoryService = categoryService;
            _tagService = tagService;
            _cacheService = cacheService;
            _operationService = operationService;
            _uploadService = uploadService;
        }
        public async Task<IActionResult> IndexAsync(ArticlePagedQuery query, string orderBy, string orderDirection)
        {
            var validOrderBys = new List<string>() { "Id", "ReadCount", "CommentCount" };
            if (!string.IsNullOrWhiteSpace(orderBy) && validOrderBys.Any(x => x == orderBy))
            {
                query.SetOrderBy(orderBy);
                query.SetOrderDirection(orderDirection == "ASC" ? EnumOrderDirections.Asc : EnumOrderDirections.Desc);
            }
            else
            {
                query.SetOrderBy("Id");
                query.SetOrderDirection(EnumOrderDirections.Desc);
            }
            var items = await _articleService.GetAsync(query);
            var categories = await _categoryService.GetAllAsync();
            ViewBag.Categories = categories;
            ViewBag.Query = query;
            return View(items);
        }
        [HttpGet]
        public async Task<IActionResult> EditAsync(int? id)
        {
            var article = new ArticleRequest();
            if (id.HasValue)
            {
                var item = await _articleService.GetByIdAsync(id.Value, tracking: false);
                if (item != null)
                {
                    article.ArticleContent = item.ArticleContent;
                    article.Status = (EnumArticleStatuses)item.Status;
                    article.Title = item.Title;
                    article.Description = item.Description;
                    article.CategoryId = item.CategoryId;
                    article.Id = item.Id;
                    article.Thumbnail = item.Thumbnail;
                    article.IsTop = item.IsTop;
                    var tags = await _tagService.GetArticleTagsAsync(item.Id);
                    article.Tags = string.Join(",", tags.Select(x => x.Text).ToArray());
                }
            }
            ViewBag.Categories = await _categoryService.GetAllAsync();
            ViewBag.Tags = await _tagService.GetAllAsync();
            return View(article);
        }

        [HttpPost]
        public async Task<IActionResult> EditAsync(ArticleRequest request)
        {
            if (!ModelState.IsValid)
                return this.BadRequest();
            var userState = Request.GetUserState();
            var htmlSanitizer = new HtmlSanitizer();
            htmlSanitizer.AllowedTags.Add("pre");
            htmlSanitizer.AllowedAttributes.Add("class");
            request.ArticleContent = htmlSanitizer.Sanitize(request.ArticleContent ?? string.Empty);
            if (HttpContext.Request.Form.Files.Count > 0 || string.IsNullOrWhiteSpace(request.Thumbnail))
            {
                if (!await GenerateThumbnailAsync(request))
                {
                    return this.BadRequest();
                }
            }
            else
            {
                request.Thumbnail = this.DecodeHtmlEntities(request.Thumbnail);
            }
            var success = false;
            if (request.Id.HasValue)
            {
                success = await _articleService.UpdateAsync(request);
                if (success)
                {
                    await _operationService.CreateAsync(userState.Id, EnumOperationTypes.Update, EnumOperationReferenceTypes.Article, request.Id, request.Title);
                    await _tagService.UpdateArticleTagsAsync(request.Tags ?? string.Empty, request.Id.Value);
                }
            }
            else
            {
                success = await _articleService.CreateAsync(request, userState.Id);
                if (success && request.Id.HasValue)
                {
                    await _operationService.CreateAsync(userState.Id, EnumOperationTypes.Create, EnumOperationReferenceTypes.Article, request.Id, request.Title);
                    await _tagService.CreateArticleTagsAsync(request.Tags ?? string.Empty, request.Id.Value);
                }
            }
            if (success)
            {
                _cacheService.Clear(EnumCacheNames.TopArticles);
                _cacheService.Clear(EnumCacheNames.HotTags);
                return this.Success(request);
            }
            return this.InternalServerError();
        }
        [HttpDelete]
        public async Task<IActionResult> IndexAsync(int id)
        {
            var curr = await _articleService.GetByIdAsync(id, tracking: false);
            if (curr == null)
            {
                return this.NotFound();
            }
            var result = await _articleService.DeleteByIdAsync(id);
            if (result)
            {
                _cacheService.Clear(EnumCacheNames.TopArticles);
                _cacheService.Clear(EnumCacheNames.HotTags);
                var userState = Request.GetUserState();
                await _operationService.CreateAsync(userState.Id, EnumOperationTypes.Delete, EnumOperationReferenceTypes.Article, id, curr.Title);
                return this.Success();
            }
            return this.InternalServerError();
        }
        private async Task<bool> GenerateThumbnailAsync(ArticleRequest request)
        {
            if (HttpContext.Request.Form.Files.Count > 0)
            {
                var file = HttpContext.Request.Form.Files[0];
                var userState = Request.GetUserState();
                var userId = userState.IsLogin ? userState.Id : (int?)null;
                var ip = Request.GetRequestIpAddress();
                if (!await file.IsValidImageAsync())
                {
                    await _uploadService.RecordFailAsync(userId, EnumUploadSources.Article, file.FileName, "文件内容不是有效的图片", ip);
                    return false;
                }
                var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
                var newFileName = $"{DateTime.Now.ToString("HHmmssfff")}{extension}";
                var path = $"{DateTime.Now.ToString("yyyyMMdd")}";
                var url = $"/upload/{path}/{newFileName}";
                var filePath = Path.Combine(_env.WebRootPath, "upload", path);
                try
                {
                    Directory.CreateDirectory(filePath);
                    using (FileStream filestream = System.IO.File.Create(Path.Combine(filePath, newFileName)))
                    {
                        await file.CopyToAsync(filestream);
                        filestream.Flush();
                    }
                }
                catch (Exception ex)
                {
                    await _uploadService.RecordFailAsync(userId, EnumUploadSources.Article, file.FileName, $"上传失败：{ex.Message}", ip);
                    throw;
                }
                await _uploadService.RecordSuccessAsync(userId, EnumUploadSources.Article, url, ip);
                request.Thumbnail = url;
            }
            if (!string.IsNullOrWhiteSpace(request.Thumbnail))
            {
                return true;
            }
            var matches = ImgSourceRegex.Matches(request.ArticleContent ?? string.Empty);
            foreach (Match m in matches)
            {
                var imageUrl = WebUtility.HtmlDecode(m.Groups["imgUrl"].Value);
                // 只接受站内相对路径，外链一律跳过（不下载、不拼参数）
                if (string.IsNullOrWhiteSpace(imageUrl)
                    || !imageUrl.StartsWith("/")
                    || imageUrl.StartsWith("//")
                    || imageUrl.StartsWith("/\\"))
                {
                    continue;
                }
                var separator = imageUrl.Contains('?') ? "&" : "?";
                request.Thumbnail = $"{imageUrl}{separator}width=240&height=160";
                break;
            }
            return true;
        }
    }
}
