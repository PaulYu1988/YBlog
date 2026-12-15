using YBlog.Models.Database;
using YBlog.Models.Enums;
using YBlog.Models.Queries;

namespace YBlog.Services
{
    public interface IUploadService
    {
        Task<List<Upload>> GetAsync(UploadPagedQuery query);
        Task<Upload?> GetByIdAsync(int id);
        Task<bool> DeleteByIdAsync(int id);
        Task<bool> RecordSuccessAsync(int? userId, EnumUploadSources source, string? path = null, string? ip = null);
        Task<bool> RecordFailAsync(int? userId, EnumUploadSources source, string? path = null, string? remark = null, string? ip = null);
    }
}
