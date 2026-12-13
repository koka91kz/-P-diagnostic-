using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CS2CompReady.Services
{
    public sealed class SavedUserAccount
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Provider { get; set; } = "Google"; // "Google" or "Local"
        public string AvatarInitials { get; set; } = "BL";
        public string AvatarColor { get; set; } = "#2563EB";
        public string PasswordSaltBase64 { get; set; } = "";
        public string PasswordHashBase64 { get; set; } = "";
        public bool RememberPassword { get; set; }
        public string EncryptedPasswordBase64 { get; set; } = "";
        public string LastSignedInLocal { get; set; } = "";
    }

    public sealed class AccountVaultState
    {
        public string ActiveEmail { get; set; } = "";
        public bool RememberMe { get; set; }
        public List<SavedUserAccount> Accounts { get; set; } = new();
    }

    public sealed class AuthActionResult
    {
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = "";
        public SavedUserAccount? Account { get; set; }
    }

    /// <summary>
    /// Safe local account vault (Registration, Login, Google profile link, Remember Me, DPAPI-encrypted Remember Password).
    /// Zero hardcoded users or fictional accounts.
    /// </summary>
    public class AccountAuthService
    {
        private static string VaultPath => Path.Combine(AppInstallService.InstallDir, "accounts_vault.json");

        public AccountVaultState LoadVault()
        {
            try
            {
                if (!File.Exists(VaultPath)) return new AccountVaultState();
                string json = File.ReadAllText(VaultPath, Encoding.UTF8);
                return JsonSerializer.Deserialize<AccountVaultState>(json) ?? new AccountVaultState();
            }
            catch
            {
                return new AccountVaultState();
            }
        }

        private void SaveVault(AccountVaultState state)
        {
            AppInstallService.EnsureDirectories();
            string json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(VaultPath, json, Encoding.UTF8);
        }

        public List<SavedUserAccount> GetSavedAccounts()
        {
            return LoadVault().Accounts
                .Where(a => !string.IsNullOrWhiteSpace(a.Email))
                .ToList();
        }

        public SavedUserAccount? GetAutoLoginAccount()
        {
            var vault = LoadVault();
            if (!vault.RememberMe || string.IsNullOrWhiteSpace(vault.ActiveEmail))
                return null;

            return vault.Accounts.FirstOrDefault(a =>
                a.Email.Equals(vault.ActiveEmail, StringComparison.OrdinalIgnoreCase));
        }

        public string? TryGetRememberedPassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return null;
            var acc = LoadVault().Accounts.FirstOrDefault(a =>
                a.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase));

            if (acc == null || !acc.RememberPassword || string.IsNullOrWhiteSpace(acc.EncryptedPasswordBase64))
                return null;

            return UnprotectTextDpapi(acc.EncryptedPasswordBase64);
        }

        public AuthActionResult RegisterAccount(
            string displayName,
            string email,
            string password,
            bool rememberMe,
            bool rememberPassword,
            string provider = "Google")
        {
            string cleanEmail = NormalizeEmail(email);
            if (string.IsNullOrWhiteSpace(cleanEmail) || !cleanEmail.Contains('@'))
                return new AuthActionResult { Success = false, ErrorMessage = "Введите корректный Email или Google-почту." };

            if (string.IsNullOrWhiteSpace(password) || password.Length < 4)
                return new AuthActionResult { Success = false, ErrorMessage = "Пароль должен содержать минимум 4 символа." };

            var vault = LoadVault();
            var existing = vault.Accounts.FirstOrDefault(a => a.Email.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
                return new AuthActionResult { Success = false, ErrorMessage = "Аккаунт с этим Email уже зарегистрирован. Переключитесь на вкладку «Вход»." };

            string finalName = ResolveDisplayName(displayName, cleanEmail);
            var (salt, hash) = HashPassword(password);

            var acc = new SavedUserAccount
            {
                Id = $"acc_{Guid.NewGuid():N}".Substring(0, 14),
                DisplayName = finalName,
                Email = cleanEmail,
                Provider = provider,
                AvatarInitials = BuildInitials(finalName),
                AvatarColor = PickAvatarColor(cleanEmail),
                PasswordSaltBase64 = salt,
                PasswordHashBase64 = hash,
                RememberPassword = rememberPassword,
                EncryptedPasswordBase64 = rememberPassword ? ProtectTextDpapi(password) : "",
                LastSignedInLocal = DateTime.Now.ToString("dd.MM.yyyy HH:mm")
            };

            vault.Accounts.Insert(0, acc);
            vault.ActiveEmail = acc.Email;
            vault.RememberMe = rememberMe;
            SaveVault(vault);

            return new AuthActionResult { Success = true, Account = acc };
        }

        public AuthActionResult SignInWithPassword(
            string email,
            string password,
            bool rememberMe,
            bool rememberPassword)
        {
            string cleanEmail = NormalizeEmail(email);
            if (string.IsNullOrWhiteSpace(cleanEmail) || !cleanEmail.Contains('@'))
                return new AuthActionResult { Success = false, ErrorMessage = "Введите корректный Email." };

            var vault = LoadVault();
            var acc = vault.Accounts.FirstOrDefault(a => a.Email.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));
            if (acc == null)
                return new AuthActionResult { Success = false, ErrorMessage = "Аккаунт не найден. Нажмите «Регистрация» или «Войти через Google»." };

            if (!string.IsNullOrEmpty(acc.PasswordHashBase64))
            {
                if (!VerifyPassword(password ?? "", acc.PasswordSaltBase64, acc.PasswordHashBase64))
                    return new AuthActionResult { Success = false, ErrorMessage = "Неверный пароль для этого аккаунта." };
            }

            acc.RememberPassword = rememberPassword;
            acc.EncryptedPasswordBase64 = rememberPassword && !string.IsNullOrEmpty(password)
                ? ProtectTextDpapi(password)
                : "";
            acc.LastSignedInLocal = DateTime.Now.ToString("dd.MM.yyyy HH:mm");

            vault.ActiveEmail = acc.Email;
            vault.RememberMe = rememberMe;
            SaveVault(vault);

            return new AuthActionResult { Success = true, Account = acc };
        }

        public AuthActionResult SignInOrLinkGoogle(
            string displayName,
            string email,
            string? optionalPassword,
            bool rememberMe,
            bool rememberPassword)
        {
            string cleanEmail = NormalizeEmail(email);
            if (string.IsNullOrWhiteSpace(cleanEmail) || !cleanEmail.Contains('@'))
                return new AuthActionResult { Success = false, ErrorMessage = "Укажите вашу Google-почту (например, name@gmail.com)." };

            var vault = LoadVault();
            var acc = vault.Accounts.FirstOrDefault(a => a.Email.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase));

            if (acc == null)
            {
                string finalName = ResolveDisplayName(displayName, cleanEmail);
                string salt = "";
                string hash = "";
                if (!string.IsNullOrEmpty(optionalPassword))
                {
                    (salt, hash) = HashPassword(optionalPassword);
                }

                acc = new SavedUserAccount
                {
                    Id = $"goog_{Guid.NewGuid():N}".Substring(0, 14),
                    DisplayName = finalName,
                    Email = cleanEmail,
                    Provider = "Google",
                    AvatarInitials = BuildInitials(finalName),
                    AvatarColor = "#2563EB",
                    PasswordSaltBase64 = salt,
                    PasswordHashBase64 = hash,
                    RememberPassword = rememberPassword && !string.IsNullOrEmpty(optionalPassword),
                    EncryptedPasswordBase64 = (rememberPassword && !string.IsNullOrEmpty(optionalPassword))
                        ? ProtectTextDpapi(optionalPassword)
                        : "",
                    LastSignedInLocal = DateTime.Now.ToString("dd.MM.yyyy HH:mm")
                };
                vault.Accounts.Insert(0, acc);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    acc.DisplayName = displayName.Trim();
                    acc.AvatarInitials = BuildInitials(acc.DisplayName);
                }
                acc.Provider = "Google";
                acc.LastSignedInLocal = DateTime.Now.ToString("dd.MM.yyyy HH:mm");

                if (!string.IsNullOrEmpty(optionalPassword))
                {
                    if (string.IsNullOrEmpty(acc.PasswordHashBase64))
                    {
                        var (s, h) = HashPassword(optionalPassword);
                        acc.PasswordSaltBase64 = s;
                        acc.PasswordHashBase64 = h;
                    }
                    acc.RememberPassword = rememberPassword;
                    acc.EncryptedPasswordBase64 = rememberPassword ? ProtectTextDpapi(optionalPassword) : "";
                }
                else if (!rememberPassword)
                {
                    acc.RememberPassword = false;
                    acc.EncryptedPasswordBase64 = "";
                }
            }

            vault.ActiveEmail = acc.Email;
            vault.RememberMe = rememberMe;
            SaveVault(vault);
            return new AuthActionResult { Success = true, Account = acc };
        }

        public void SignOut()
        {
            var vault = LoadVault();
            vault.ActiveEmail = "";
            vault.RememberMe = false;
            SaveVault(vault);
        }

        public void DeleteSavedAccount(string email)
        {
            var vault = LoadVault();
            vault.Accounts.RemoveAll(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            if (vault.ActiveEmail.Equals(email, StringComparison.OrdinalIgnoreCase))
            {
                vault.ActiveEmail = "";
                vault.RememberMe = false;
            }
            SaveVault(vault);
        }

        private static string NormalizeEmail(string? raw)
        {
            string s = (raw ?? "").Trim();
            if (string.IsNullOrWhiteSpace(s)) return "";
            if (!s.Contains('@')) s += "@gmail.com";
            return s;
        }

        private static string ResolveDisplayName(string? customName, string email)
        {
            if (!string.IsNullOrWhiteSpace(customName)) return customName.Trim();
            string prefix = email.Split('@')[0].Replace('.', ' ').Replace('_', ' ').Replace('-', ' ').Trim();
            return string.IsNullOrWhiteSpace(prefix) ? "BoostLab User" : char.ToUpperInvariant(prefix[0]) + prefix.Substring(1);
        }

        private static string BuildInitials(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
            return name.Length >= 2 ? name.Substring(0, 2).ToUpperInvariant() : "BL";
        }

        private static string PickAvatarColor(string seed)
        {
            string[] colors = { "#2563EB", "#7C3AED", "#0891B2", "#059669", "#D97706", "#DC2626" };
            int idx = Math.Abs(seed.GetHashCode()) % colors.Length;
            return colors[idx];
        }

        private static (string Salt, string Hash) HashPassword(string password)
        {
            byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
            byte[] hashBytes = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                saltBytes,
                50_000,
                HashAlgorithmName.SHA256,
                32);
            return (Convert.ToBase64String(saltBytes), Convert.ToBase64String(hashBytes));
        }

        private static bool VerifyPassword(string password, string saltB64, string expectedHashB64)
        {
            try
            {
                byte[] salt = Convert.FromBase64String(saltB64);
                byte[] expected = Convert.FromBase64String(expectedHashB64);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                    Encoding.UTF8.GetBytes(password),
                    salt,
                    50_000,
                    HashAlgorithmName.SHA256,
                    32);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch
            {
                return false;
            }
        }

        // Чисто управляемое шифрование .NET (AES-256 + HMAC-SHA256, привязанное к текущему пользователю и ПК Windows)
        // Исключает любые нативные вызовы P/Invoke и ошибки памяти 0xc0000005
        private const string ManagedPrefix = "M1:";

        private static (byte[] EncKey, byte[] MacKey) DeriveMachineUserKeys()
        {
            string identity = $"{Environment.UserDomainName}|{Environment.UserName}|{Environment.MachineName}|CS2CompReady_BoostLab_Vault_v1";
            byte[] salt = SHA256.HashData(Encoding.UTF8.GetBytes($"SALT::{Environment.MachineName}::{Environment.UserName}"));
            byte[] keyMaterial = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(identity),
                salt,
                10_000,
                HashAlgorithmName.SHA256,
                64);

            byte[] encKey = new byte[32];
            byte[] macKey = new byte[32];
            Buffer.BlockCopy(keyMaterial, 0, encKey, 0, 32);
            Buffer.BlockCopy(keyMaterial, 32, macKey, 0, 32);
            return (encKey, macKey);
        }

        private static string ProtectTextDpapi(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            try
            {
                var (encKey, macKey) = DeriveMachineUserKeys();
                byte[] plainBytes = Encoding.UTF8.GetBytes(plain);

                using var aes = Aes.Create();
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.GenerateIV();
                byte[] iv = aes.IV;

                using var enc = aes.CreateEncryptor();
                byte[] cipher = enc.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

                byte[] payload = new byte[iv.Length + cipher.Length];
                Buffer.BlockCopy(iv, 0, payload, 0, iv.Length);
                Buffer.BlockCopy(cipher, 0, payload, iv.Length, cipher.Length);

                using var hmac = new HMACSHA256(macKey);
                byte[] tag = hmac.ComputeHash(payload);

                byte[] full = new byte[payload.Length + tag.Length];
                Buffer.BlockCopy(payload, 0, full, 0, payload.Length);
                Buffer.BlockCopy(tag, 0, full, payload.Length, tag.Length);

                return ManagedPrefix + Convert.ToBase64String(full);
            }
            catch
            {
                return "";
            }
        }

        private static string? UnprotectTextDpapi(string encryptedB64)
        {
            if (string.IsNullOrWhiteSpace(encryptedB64)) return null;
            if (!encryptedB64.StartsWith(ManagedPrefix, StringComparison.Ordinal))
            {
                // Старый формат нативного DPAPI пропускаем безопасно без вызова crypt32.dll
                return null;
            }

            try
            {
                byte[] full = Convert.FromBase64String(encryptedB64.Substring(ManagedPrefix.Length));
                if (full.Length < 16 + 16 + 32) return null;

                int payloadLen = full.Length - 32;
                byte[] payload = new byte[payloadLen];
                byte[] tag = new byte[32];
                Buffer.BlockCopy(full, 0, payload, 0, payloadLen);
                Buffer.BlockCopy(full, payloadLen, tag, 0, 32);

                var (encKey, macKey) = DeriveMachineUserKeys();
                using var hmac = new HMACSHA256(macKey);
                byte[] expectedTag = hmac.ComputeHash(payload);
                if (!CryptographicOperations.FixedTimeEquals(tag, expectedTag))
                    return null;

                byte[] iv = new byte[16];
                byte[] cipher = new byte[payloadLen - 16];
                Buffer.BlockCopy(payload, 0, iv, 0, 16);
                Buffer.BlockCopy(payload, 16, cipher, 0, cipher.Length);

                using var aes = Aes.Create();
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;

                using var dec = aes.CreateDecryptor();
                byte[] plainBytes = dec.TransformFinalBlock(cipher, 0, cipher.Length);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                return null;
            }
        }
    }
}
