using System.Security.Cryptography;
using System.Text;

namespace YBlog.Services.Extensions
{
    public static class StringExtensions
    {
        public static string ToMD5(this string? str)
        {
            if (string.IsNullOrWhiteSpace(str))
                return string.Empty;
            byte[] inputBytes = Encoding.UTF8.GetBytes(str);
            using (MD5 md5 = MD5.Create())
            {
                byte[] hashBytes = md5.ComputeHash(inputBytes);
                StringBuilder sb = new StringBuilder();
                foreach (byte b in hashBytes)
                {
                    sb.Append(b.ToString("x2"));
                }
                return sb.ToString();
            }
        }
    }
}
