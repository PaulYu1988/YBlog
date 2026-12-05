using Microsoft.AspNetCore.Mvc;
using System.Net;
using YBlog.Models.Enums;
using YBlog.Models.Queries;
using YBlog.Services;

namespace YBlog.Areas.Web.Controllers
{
    [Area("Web")]
    public class CategoriesController : Controller
    {
        protected IArticleService _articleService;
        protected ICategoryService _categoryService;
        protected ICacheService _cacheService;
        public CategoriesController(IArticleService articleService, ICategoryService categoryService, ICacheService cacheService)
        {
            _articleService = articleService;
            _categoryService = categoryService;
            _cacheService = cacheService;
        }

        public async Task<IActionResult> IndexAsync(int? id, int? page)
        {
            if (!id.HasValue)
            {
                Response.StatusCode = (int)HttpStatusCode.NotFound;
                return View("~/Areas/Web/Views/Home/404.cshtml");
            }
            var category = await _categoryService.GetByIdAsync(id.Value);
            if (category == null)
            {
                Response.StatusCode = (int)HttpStatusCode.NotFound;
                return View("~/Areas/Web/Views/Home/404.cshtml");
            }
            ViewBag.Category = category;
            var query = new ArticlePagedQuery()
            {
                Page = page,
                CategoryId = id,
                Status = (int)EnumCommentStatuses.Approved
            };
            var items = await _articleService.GetAsync(query);
            ViewBag.Articles = items;
            ViewBag.Query = query;
            ViewBag.TopArticles = _cacheService.GetTopArticles();
            return View();
        }
    }
}
