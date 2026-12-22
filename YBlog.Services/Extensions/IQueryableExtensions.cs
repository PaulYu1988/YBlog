using YBlog.Models.Queries;
using Microsoft.EntityFrameworkCore;

namespace YBlog.Services.Extensions
{
    public static class IQueryableExtensions
    {
        public static async Task<List<T>> ToPagedListAsync<T>(this IQueryable<T> queryable, PagedQuery query)
        {
            var totalCount = await queryable.CountAsync();
            query.TotalCount = totalCount;
            var pageSize = query.PageSize;
            query.PageCount = totalCount % pageSize == 0 ? totalCount / pageSize : (totalCount / pageSize + 1);
            var page = query.Page ?? 1;
            var skip = (long)(page - 1) * pageSize;
            if (skip >= totalCount)
            {
                return new List<T>();
            }
            return await queryable.Skip((int)skip).Take(pageSize).ToListAsync();
        }
    }
}
