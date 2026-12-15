using YBlog.Models.Database;
using YBlog.Models.Enums;
using YBlog.Models.Queries;

namespace YBlog.Services.Mock
{
    public class MockUploadService : IUploadService
    {
        private List<Upload> GetList()
        {
            var now = DateTime.Now;
            var sources = (EnumUploadSources[])Enum.GetValues(typeof(EnumUploadSources));
            var ips = new[] { "127.0.0.1", "192.168.1.100", "10.0.0.8", "203.0.113.24" };
            var items = new List<Upload>();
            for (var id = 1; id <= 45; id++)
            {
                var createdAt = now.AddMinutes(-id * 23);
                var isSuccess = (id - 1) % 5 != 4;
                items.Add(new Upload
                {
                    Id = id,
                    UserId = id % 4 == 0 ? null : (id - 1) % 8 + 1,
                    Path = isSuccess ? $"/upload/{createdAt:yyyyMMdd}/sample{id}.jpg" : $"bad-file-{id}.exe",
                    Source = (int)sources[(id - 1) % sources.Length],
                    Status = (int)(isSuccess ? EnumUploadStatuses.Success : EnumUploadStatuses.Fail),
                    Ip = ips[(id - 1) % ips.Length],
                    Remark = isSuccess ? null : "文件内容不是有效的图片",
                    CreatedAt = createdAt,
                    LastModifiedAt = createdAt
                });
            }
            return items;
        }

        public Task<List<Upload>> GetAsync(UploadPagedQuery query)
        {
            var items = GetList();
            if (query.UserId.HasValue)
            {
                items = items.Where(x => x.UserId == query.UserId.Value).ToList();
            }
            if (query.Source.HasValue)
            {
                items = items.Where(x => x.Source == query.Source.Value).ToList();
            }
            if (query.Status.HasValue)
            {
                items = items.Where(x => x.Status == query.Status.Value).ToList();
            }
            if (!string.IsNullOrWhiteSpace(query.Path))
            {
                items = items.Where(x => x.Path != null && x.Path.Contains(query.Path)).ToList();
            }
            if (!string.IsNullOrWhiteSpace(query.Ip))
            {
                items = items.Where(x => x.Ip != null && x.Ip.Contains(query.Ip)).ToList();
            }
            items = items.OrderByDescending(x => x.Id).ToList();
            query.TotalCount = items.Count;
            query.PageCount = items.Count == 0 ? 0 : (items.Count + query.PageSize - 1) / query.PageSize;
            return Task.FromResult(items.Skip(((query.Page ?? 1) - 1) * query.PageSize).Take(query.PageSize).ToList());
        }

        public Task<Upload?> GetByIdAsync(int id)
        {
            return Task.FromResult(GetList().FirstOrDefault(x => x.Id == id));
        }

        public Task<bool> DeleteByIdAsync(int id)
        {
            return Task.FromResult(GetList().Any(x => x.Id == id));
        }

        public Task<bool> RecordSuccessAsync(int? userId, EnumUploadSources source, string? path = null, string? ip = null)
        {
            return Task.FromResult(true);
        }

        public Task<bool> RecordFailAsync(int? userId, EnumUploadSources source, string? path = null, string? remark = null, string? ip = null)
        {
            return Task.FromResult(true);
        }
    }
}
