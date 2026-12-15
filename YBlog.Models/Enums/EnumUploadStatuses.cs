using System.ComponentModel;

namespace YBlog.Models.Enums
{
    public enum EnumUploadStatuses
    {
        [Description("成功")]
        Success = 1,
        [Description("失败")]
        Fail = 2
    }
}
