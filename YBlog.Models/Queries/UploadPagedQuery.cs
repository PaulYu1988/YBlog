namespace YBlog.Models.Queries
{
    public class UploadPagedQuery : PagedQuery
    {
        public int? UserId { get; set; }
        public int? Source { get; set; }
        public int? Status { get; set; }
        public string? Path { get; set; }
        public string? Ip { get; set; }
    }
}
