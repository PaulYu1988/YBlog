using System.Security.Cryptography;

namespace YBlog.Services.Extensions
{
    public static class PasswordHasher
    {
        private const string Prefix = "pbkdf2-sha256$";
        private const int CurrentIterations = 100_000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public static string Hash(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, CurrentIterations, HashAlgorithmName.SHA256, HashSize);
            return $"{Prefix}{CurrentIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        // 兼容旧的无盐 MD5：验证通过后由调用方按新格式重写
        public static bool Verify(string? stored, string password, out bool needsRehash)
        {
            needsRehash = false;
            if (string.IsNullOrWhiteSpace(stored))
            {
                return false;
            }
            stored = stored.Trim();
            if (stored.StartsWith(Prefix, StringComparison.Ordinal))
            {
                var parts = stored.Split('$');
                if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations) || iterations <= 0)
                {
                    return false;
                }
                byte[] salt;
                byte[] expected;
                try
                {
                    salt = Convert.FromBase64String(parts[2]);
                    expected = Convert.FromBase64String(parts[3]);
                }
                catch (FormatException)
                {
                    return false;
                }
                if (expected.Length == 0)
                {
                    return false;
                }
                var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                if (!CryptographicOperations.FixedTimeEquals(actual, expected))
                {
                    return false;
                }
                needsRehash = iterations < CurrentIterations;
                return true;
            }
            var verified = string.Equals(password.ToMD5(), stored, StringComparison.OrdinalIgnoreCase);
            needsRehash = verified;
            return verified;
        }
    }
}
