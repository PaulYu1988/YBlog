using System;
using System.Collections.Generic;

namespace YBlog.Models.Database;

public partial class Upload
{
    public int Id { get; set; }

    public int? UserId { get; set; }

    public string? Path { get; set; }

    public int Source { get; set; }

    public int Status { get; set; }

    public string? Ip { get; set; }

    public string? Remark { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime LastModifiedAt { get; set; }
}
