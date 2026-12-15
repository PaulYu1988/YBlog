using System.ComponentModel;

namespace YBlog.Models.Enums
{
    public enum EnumUploadSources
    {
        [Description("头像")]
        Avatar = 1,
        [Description("帖子")]
        Post = 2,
        [Description("回帖")]
        PostComment = 3,
        [Description("文章")]
        Article = 4,
        [Description("版块图标")]
        ForumIcon = 5,
        [Description("网站配置")]
        WebConfig = 6
    }
}
