using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using YBlog.Models.Database;
using YBlog.Models.Enums;
using YBlog.Models.Queries;
using YBlog.Models.Requests;
using YBlog.Services.Extensions;

namespace YBlog.Services.Implement
{
    public class ArticleService : IArticleService
    {
        protected YBlogContext _context;
        protected ICategoryService _categoryService;
        private static readonly Expression<Func<Article, Article>> ListProjection = x => new Article
        {
            Id = x.Id,
            Title = x.Title,
            Description = x.Description,
            Thumbnail = x.Thumbnail,
            CategoryId = x.CategoryId,
            IsTop = x.IsTop,
            Status = x.Status,
            ReadCount = x.ReadCount,
            CommentCount = x.CommentCount,
            CreatedAt = x.CreatedAt,
            LastModifiedAt = x.LastModifiedAt
        };
        public ArticleService(YBlogContext context, ICategoryService categoryService)
        {
            _context = context;
            _categoryService = categoryService;
        }

        public async Task<bool> CreateAsync(ArticleRequest request, int userId)
        {
            if (!request.CategoryId.HasValue)
                return false;
            var category = await _categoryService.GetByIdAsync(request.CategoryId.Value);
            if (category == null)
                return false;
            var article = new Article()
            {
                Title = request.Title ?? string.Empty,
                Description = request.Description,
                Status = (int)(request.Status ?? EnumArticleStatuses.Draft),
                ArticleContent = request.ArticleContent ?? string.Empty,
                CategoryId = request.CategoryId.Value,
                Thumbnail = request.Thumbnail,
                UserId = userId,
                IsDeleted = false,
                IsTop = request.IsTop
            };
            _context.Articles.Add(article);
            var result = (await _context.SaveChangesAsync()) > 0;
            if (result)
            {
                request.Id = article.Id;
            }
            return result;
        }

        public async Task<bool> DeleteByIdAsync(int id)
        {
            var item = await _context.Articles.FirstOrDefaultAsync(x => x.Id == id);
            if (item == null)
            {
                return false;
            }
            item.IsDeleted = true;
            item.LastModifiedAt = DateTime.Now;
            return (await _context.SaveChangesAsync()) > 0;
        }

        public Task<List<Article>> GetAllAsync()
        {
            return _context.Articles
                .AsNoTracking()
                .Where(x => x.Status == (int)EnumArticleStatuses.Publish && x.IsDeleted == false)
                .Select(x => new Article { Id = x.Id, LastModifiedAt = x.LastModifiedAt })
                .ToListAsync();
        }

        public async Task<List<Article>> GetAsync(ArticlePagedQuery query)
        {
            var queryable = _context.Articles.AsQueryable();
            if (query.CategoryId.HasValue)
            {
                queryable = queryable.Where(x => x.CategoryId == query.CategoryId);
            }
            if (!string.IsNullOrWhiteSpace(query.Title))
            {
                queryable = queryable.Where(x => x.Title.Contains(query.Title));
            }
            if (query.Status.HasValue)
            {
                queryable = queryable.Where(x => x.Status == query.Status);
            }
            queryable = queryable.Where(x => x.IsDeleted == false);
            switch (query.OrderBy)
            {
                case "Id":
                    queryable = query.OrderDirection == EnumOrderDirections.Asc ? queryable.OrderByDescending(x => x.IsTop).ThenBy(x => x.Id) : queryable.OrderByDescending(x => x.IsTop).ThenByDescending(x => x.Id);
                    break;
                case "ReadCount":
                    queryable = query.OrderDirection == EnumOrderDirections.Asc ? queryable.OrderByDescending(x => x.IsTop).ThenBy(x => x.ReadCount) : queryable.OrderByDescending(x => x.IsTop).ThenByDescending(x => x.ReadCount);
                    break;
                case "CommentCount":
                    queryable = query.OrderDirection == EnumOrderDirections.Asc ? queryable.OrderByDescending(x => x.IsTop).ThenBy(x => x.CommentCount) : queryable.OrderByDescending(x => x.IsTop).ThenByDescending(x => x.CommentCount);
                    break;
                default:
                    queryable = query.OrderDirection == EnumOrderDirections.Asc ? queryable.OrderByDescending(x => x.IsTop).ThenBy(x => x.Id) : queryable.OrderByDescending(x => x.IsTop).ThenByDescending(x => x.Id);
                    break;
            }
            var items = await queryable.Select(ListProjection).AsNoTracking().ToPagedListAsync(query);
            return items;
        }

        public async Task<List<Article>> GetAsync(ArticleTagPagedQuery query)
        {
            var queryable = from at in _context.ArticleTags
                            join a in _context.Articles
                            on at.ArticleId equals a.Id
                            select new
                            {
                                ArticleTags = at,
                                Article = a
                            };
            queryable = queryable.Where(x => x.Article.Status == (int)EnumArticleStatuses.Publish && x.Article.IsDeleted == false);
            if (query.TagId.HasValue)
            {
                queryable = queryable.Where(x => x.ArticleTags.TagId == query.TagId);
            }
            var items = await queryable.OrderByDescending(x => x.ArticleTags.Id).Select(x => x.Article).Select(ListProjection).AsNoTracking().ToPagedListAsync(query);
            return items;
        }

        public Task<Article?> GetByIdAsync(int id, bool tracking = true)
        {
            var query = _context.Articles.Where(x => x.Id == id && x.IsDeleted == false);
            if (!tracking)
            {
                query = query.AsNoTracking();
            }
            return query.FirstOrDefaultAsync();
        }

        public Task<List<Article>> GetByIdsAsync(int[] ids)
        {
            return _context.Articles
                .AsNoTracking()
                .Where(x => ids.Contains(x.Id) && x.IsDeleted == false)
                .Select(x => new Article { Id = x.Id, Title = x.Title, Status = x.Status })
                .ToListAsync();
        }

        public async Task<List<Article>> GetRelatedAsync(int articleId, int take = 8)
        {
            var result = new List<Article>();
            var relatedQuery =
                from at1 in _context.ArticleTags
                join at2 in _context.ArticleTags on at1.TagId equals at2.TagId
                where at2.ArticleId == articleId && at1.ArticleId != articleId
                group at2 by at1.ArticleId into g
                select new
                {
                    ArticleId = g.Key,
                    MatchPriority = g.Min(x => x.Id)
                };
            var relatedArticles = await (
                from a in _context.Articles
                join m in relatedQuery on a.Id equals m.ArticleId
                where a.Status == (int)EnumArticleStatuses.Publish && a.IsDeleted == false
                orderby m.MatchPriority, Guid.NewGuid() descending
                select a
            ).Select(ListProjection).AsNoTracking().Take(take).ToListAsync();
            result.AddRange(relatedArticles);
            int len = result.Count();
            if (len < take)
            {
                var ids = result.Select(x => x.Id).ToList();
                ids.Add(articleId);
                var others = await _context.Articles
                    .AsNoTracking()
                    .Where(x => x.Status == (int)EnumArticleStatuses.Publish && x.IsDeleted == false && !ids.Contains(x.Id))
                    .OrderBy(x => Guid.NewGuid())
                    .Select(ListProjection)
                    .Take(take - len)
                    .ToListAsync();
                result.AddRange(others);
            }
            return result;
        }

        public async Task<bool> ReadAsync(int id)
        {
            var article = await _context.Articles.FirstOrDefaultAsync(x => x.Id == id);
            if (article == null)
                return false;
            if (article.IsDeleted || article.Status != (int)EnumArticleStatuses.Publish)
                return false;
            article.ReadCount++;
            var type = (int)EnumDailyStatisticTypes.Article;
            var date = DateTime.Now.Date;
            var articleDailyStatistic = await _context.DailyStatistics.FirstOrDefaultAsync(x => x.Type == type && x.Date == date);
            if (articleDailyStatistic != null)
            {
                articleDailyStatistic.Count++;
                articleDailyStatistic.LastModifiedAt = DateTime.Now;
            }
            else
            {
                articleDailyStatistic = new DailyStatistic()
                {
                    Type = type,
                    Date = date,
                    Count = 1
                };
                _context.DailyStatistics.Add(articleDailyStatistic);
            }
            if ((await _context.SaveChangesAsync()) > 0)
            {
                return true;
            }
            return false;
        }

        public async Task<bool> RecordBotAsync(int id)
        {
            var type = (int)EnumDailyStatisticTypes.ArticleBot;
            var date = DateTime.Now.Date;
            var articleDailyStatistic = await _context.DailyStatistics.FirstOrDefaultAsync(x => x.Type == type && x.Date == date);
            if (articleDailyStatistic != null)
            {
                articleDailyStatistic.Count++;
                articleDailyStatistic.LastModifiedAt = DateTime.Now;
            }
            else
            {
                articleDailyStatistic = new DailyStatistic()
                {
                    Type = type,
                    Date = date,
                    Count = 1
                };
                _context.DailyStatistics.Add(articleDailyStatistic);
            }
            if ((await _context.SaveChangesAsync()) > 0)
            {
                return true;
            }
            return false;
        }

        public async Task<bool> UpdateAsync(ArticleRequest request)
        {
            if (!request.Id.HasValue)
                return false;
            if (!request.CategoryId.HasValue)
                return false;
            var category = await _categoryService.GetByIdAsync(request.CategoryId.Value);
            if (category == null)
                return false;
            var curr = await GetByIdAsync(request.Id.Value);
            if (curr == null)
                return false;
            curr.Title = request.Title ?? string.Empty;
            curr.Description = request.Description;
            curr.Status = (int)(request.Status ?? EnumArticleStatuses.Draft);
            curr.ArticleContent = request.ArticleContent ?? string.Empty;
            curr.CategoryId = request.CategoryId.Value;
            curr.Thumbnail = request.Thumbnail;
            curr.LastModifiedAt = DateTime.Now;
            curr.IsTop = request.IsTop;
            return (await _context.SaveChangesAsync()) > 0;
        }
    }
}
