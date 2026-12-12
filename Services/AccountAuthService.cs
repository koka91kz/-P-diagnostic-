using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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

        // Windows native DPAPI (crypt32.dll) — шифрует сохранённый пароль под текущего пользователя Windows
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DATA_BLOB
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(
            ref DATA_BLOB pDataIn,
            string? szDataDescr,
            IntPtr pOptionalEntropy,
            IntPtr pvReserved,
            IntPtr pPromptStruct,
            int dwFlags,
            out DATA_BLOB pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(
            ref DATA_BLOB pDataIn,
            IntPtr ppszDataDescr,
            IntPtr pOptionalEntropy,
            IntPtr pvReserved,
            IntPtr pPromptStruct,
            int dwFlags,
            out DATA_BLOB pDataOut);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LocalFree(IntPtr hMem);

        private static string ProtectTextDpapi(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            byte[] input = Encoding.UTF8.GetBytes(plain);
            DATA_BLOB inBlob = new() { cbData = input.Length, pbData = Marshal.AllocHGlobal(input.Length) };
            DATA_BLOB outBlob = new();
            try
            {
                Marshal.Copy(input, 0, inBlob.pbData, input.Length);
                if (!CryptProtectData(ref inBlob, "BoostLabAccount", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out outBlob))
                    return "";

                byte[] encrypted = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, encrypted, 0, outBlob.cbData);
                return Convert.ToBase64String(encrypted);
            }
            finally
            {
                if (inBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(inBlob.pbData);
                if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
            }
        }

        private static string? UnprotectTextDpapi(string encryptedB64)
        {
            if (string.IsNullOrWhiteSpace(encryptedB64)) return null;
            byte[] input;
            try { input = Convert.FromBase64String(encryptedB64); } catch { return null; }

            DATA_BLOB inBlob = new() { cbData = input.Length, pbData = Marshal.AllocHGlobal(input.Length) };
            DATA_BLOB outBlob = new();
            try
            {
                Marshal.Copy(input, 0, inBlob.pbData, input.Length);
                if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out outBlob))
                    return null;

                byte[] plain = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, plain, 0, outBlob.cbData);
                return Encoding.UTF8.GetString(plain);
            }
            finally
            {
                if (inBlob.pbData != IntPtr.Zero) Marshal.FreeHGlobal(inBlob.pbData);
                if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
            }
        }
    }
}
