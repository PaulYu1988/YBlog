using Microsoft.EntityFrameworkCore;
using YBlog.Models.Database;
using YBlog.Models.Enums;
using YBlog.Models.Queries;
using YBlog.Services.Extensions;

namespace YBlog.Services.Implement
{
    public class UploadService : IUploadService
    {
        private const int MaxPathLength = 300;
        private const int MaxIpLength = 100;

        protected YBlogContext _context;

        public UploadService(YBlogContext context)
        {
            _context = context;
        }

        public async Task<bool> DeleteByIdAsync(int id)
        {
            var item = await GetByIdAsync(id);
            if (item == null)
            {
                return false;
            }
            _context.Uploads.Remove(item);
            return (await _context.SaveChangesAsync()) > 0;
        }

        public Task<List<Upload>> GetAsync(UploadPagedQuery query)
        {
            var queryable = _context.Uploads.AsQueryable();
            if (query.UserId.HasValue)
            {
                queryable = queryable.Where(x => x.UserId == query.UserId.Value);
            }
            if (query.Source.HasValue)
            {
                queryable = queryable.Where(x => x.Source == query.Source.Value);
            }
            if (query.Status.HasValue)
            {
                queryable = queryable.Where(x => x.Status == query.Status.Value);
            }
            if (!string.IsNullOrWhiteSpace(query.Path))
            {
                queryable = queryable.Where(x => x.Path != null && x.Path.Contains(query.Path));
            }
            if (!string.IsNullOrWhiteSpace(query.Ip))
            {
                queryable = queryable.Where(x => x.Ip != null && x.Ip.Contains(query.Ip));
            }
            return queryable.OrderByDescending(x => x.Id).ToPagedListAsync(query);
        }

        public Task<Upload?> GetByIdAsync(int id)
        {
            return _context.Uploads.FirstOrDefaultAsync(x => x.Id == id);
        }

        public Task<bool> RecordSuccessAsync(int? userId, EnumUploadSources source, string? path = null, string? ip = null)
        {
            return CreateAsync(new Upload
            {
                UserId = userId,
                Path = path,
                Source = (int)source,
                Status = (int)EnumUploadStatuses.Success,
                Ip = ip,
                CreatedAt = DateTime.Now,
                LastModifiedAt = DateTime.Now
            });
        }

        public Task<bool> RecordFailAsync(int? userId, EnumUploadSources source, string? path = null, string? remark = null, string? ip = null)
        {
            return CreateAsync(new Upload
            {
                UserId = userId,
                Path = path,
                Source = (int)source,
                Status = (int)EnumUploadStatuses.Fail,
                Remark = remark,
                Ip = ip,
                CreatedAt = DateTime.Now,
                LastModifiedAt = DateTime.Now
            });
        }

        private async Task<bool> CreateAsync(Upload item)
        {
            if (item.Path != null && item.Path.Length > MaxPathLength)
            {
                item.Path = item.Path.Substring(0, MaxPathLength);
            }
            if (item.Ip != null && item.Ip.Length > MaxIpLength)
            {
                item.Ip = item.Ip.Substring(0, MaxIpLength);
            }
            _context.Uploads.Add(item);
            return (await _context.SaveChangesAsync()) > 0;
        }
    }
}
