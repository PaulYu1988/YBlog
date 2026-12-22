namespace YBlog.Extensions
{
    public static class UrlSafetyExtensions
    {
        // 只放行站内相对路径或同 Host 绝对地址，返回可安全跳转的路径；其余返回 null
        public static string? ToSafeLocalPath(this HttpRequest request, string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return null;
            }
            url = url.Trim();
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                if ((uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    && string.Equals(uri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase)
                    && !uri.PathAndQuery.Any(char.IsControl))
                {
                    return uri.PathAndQuery;
                }
                return null;
            }
            if (url.StartsWith("/")
                && !url.StartsWith("//")
                && !url.StartsWith("/\\")
                && !url.Any(char.IsControl))
            {
                return url;
            }
            return null;
        }
    }
}
