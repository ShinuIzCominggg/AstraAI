using System;
using System.Security.Cryptography;
using System.Text;

namespace AstraCosmeris_
{
    public static class SecretProtector
    {
        private const string DpapiPrefix = "dpapi:";
        private const string PlainFallbackPrefix = "plain:";

        public static string Protect(string secret)
        {
            if (string.IsNullOrEmpty(secret)) return "";

            byte[] plainBytes = Encoding.UTF8.GetBytes(secret);

            try
            {
                byte[] protectedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
                return DpapiPrefix + Convert.ToBase64String(protectedBytes);
            }
            catch
            {
                return PlainFallbackPrefix + Convert.ToBase64String(plainBytes);
            }
        }

        public static string Unprotect(string storedSecret)
        {
            if (string.IsNullOrEmpty(storedSecret)) return "";

            try
            {
                if (storedSecret.StartsWith(DpapiPrefix, StringComparison.Ordinal))
                {
                    byte[] protectedBytes = Convert.FromBase64String(storedSecret[DpapiPrefix.Length..]);
                    byte[] plainBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                    return Encoding.UTF8.GetString(plainBytes);
                }

                if (storedSecret.StartsWith(PlainFallbackPrefix, StringComparison.Ordinal))
                {
                    byte[] plainBytes = Convert.FromBase64String(storedSecret[PlainFallbackPrefix.Length..]);
                    return Encoding.UTF8.GetString(plainBytes);
                }
            }
            catch
            {
                return "";
            }

            return storedSecret;
        }
    }
}
