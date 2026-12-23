using System;
using System.Security.Cryptography;
using System.Text;

namespace PoolTournament.Services
{
    public static class PasswordHasher
    {
        private const string Prefix = "PBKDF2";
        private const int DefaultIterations = 100_000;
        private const int SaltSize = 16;
        private const int KeySize = 32;

        public static string Hash(string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Mật khẩu không được để trống.", nameof(password));

            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] key = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                DefaultIterations,
                HashAlgorithmName.SHA256,
                KeySize);

            return $"{Prefix}${DefaultIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
        }

        public static bool Verify(string password, string? storedHash)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
                return false;

            // Định dạng mới: PBKDF2$<iterations>$<saltBase64>$<hashBase64>
            if (storedHash.StartsWith(Prefix + "$", StringComparison.Ordinal))
            {
                string[] parts = storedHash.Split('$');
                if (parts.Length != 4) return false;
                if (!int.TryParse(parts[1], out int iterations) || iterations < 10_000) return false;

                try
                {
                    byte[] salt = Convert.FromBase64String(parts[2]);
                    byte[] expected = Convert.FromBase64String(parts[3]);
                    byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                        password,
                        salt,
                        iterations,
                        HashAlgorithmName.SHA256,
                        expected.Length);

                    return CryptographicOperations.FixedTimeEquals(actual, expected);
                }
                catch
                {
                    return false;
                }
            }

            // Tương thích ngược với tài khoản cũ dùng SHA-256 hex (64 ký tự)
            if (storedHash.Length == 64)
            {
                string legacy = ComputeLegacySha256(password);
                byte[] a = Encoding.UTF8.GetBytes(legacy);
                byte[] b = Encoding.UTF8.GetBytes(storedHash.ToLowerInvariant());
                return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
            }

            return false;
        }

        public static bool NeedsRehash(string? storedHash) =>
            string.IsNullOrWhiteSpace(storedHash) ||
            !storedHash.StartsWith(Prefix + "$", StringComparison.Ordinal);

        public static string? ValidateStrength(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
                return "Vui lòng nhập mật khẩu.";
            if (password.Length < 6)
                return "Mật khẩu phải có ít nhất 6 ký tự.";
            if (password.Length > 64)
                return "Mật khẩu không được vượt quá 64 ký tự.";
            return null;
        }

        private static string ComputeLegacySha256(string input)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}