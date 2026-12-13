using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace CS2CompReady.Services
{
    public enum AppearanceTheme
    {
        Dark,
        Black,
        Blue,
        Custom
    }

    public enum MenuStyle
    {
        Sidebar,
        CompactSidebar,
        TopBar
    }

    public sealed class AppearanceSettings
    {
        public AppearanceTheme Theme { get; set; } = AppearanceTheme.Dark;
        public MenuStyle MenuStyle { get; set; } = MenuStyle.Sidebar;
        public AppearanceThemePalette? CustomPalette { get; set; }
    }

    public sealed class AppearanceThemePalette
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Background { get; set; } = "";
        public string Surface { get; set; } = "";
        public string Border { get; set; } = "";
        public string Text { get; set; } = "";
        public string Muted { get; set; } = "";
        public string Accent { get; set; } = "";
        public string Success { get; set; } = "";
        public string Warning { get; set; } = "";
        public string Danger { get; set; } = "";

        public bool IsValid()
        {
            if (!new[]
            {
                Background, Surface, Border, Text, Muted, Accent, Success, Warning, Danger
            }.All(IsHexColor))
                return false;

            return Contrast(Text, Background) >= 4.5 &&
                   Contrast(Text, Surface) >= 4.5 &&
                   Contrast(Muted, Background) >= 3.0 &&
                   Contrast(Accent, Surface) >= 3.0;
        }

        private static bool IsHexColor(string? color)
        {
            return color is { Length: 7 } &&
                   color[0] == '#' &&
                   color.Skip(1).All(Uri.IsHexDigit);
        }

        private static double Contrast(string foreground, string background)
        {
            double first = Luminance(foreground);
            double second = Luminance(background);
            return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
        }

        private static double Luminance(string color)
        {
            double Red = Convert.ToByte(color.Substring(1, 2), 16) / 255.0;
            double Green = Convert.ToByte(color.Substring(3, 2), 16) / 255.0;
            double Blue = Convert.ToByte(color.Substring(5, 2), 16) / 255.0;

            static double Linearize(double channel) =>
                channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

            return 0.2126 * Linearize(Red) +
                   0.7152 * Linearize(Green) +
                   0.0722 * Linearize(Blue);
        }
    }

    public static class AppearanceService
    {
        public static AppearanceSettings Current { get; private set; } = Load();

        private static string SettingsPath =>
            Path.Combine(AppInstallService.InstallDir, "appearance.json");

        public static AppearanceSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    return JsonSerializer.Deserialize<AppearanceSettings>(
                        File.ReadAllText(SettingsPath),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                        is AppearanceSettings settings && IsValid(settings)
                            ? settings
                            : new AppearanceSettings();
                }
            }
            catch (Exception ex)
            {
                try
                {
                    string logPath = Path.Combine(AppInstallService.InstallDir, "appearance-error.log");
                    Directory.CreateDirectory(AppInstallService.InstallDir);
                    File.AppendAllText(logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n");
                }
                catch { }
            }
            return new AppearanceSettings();
        }

        public static void Save(AppearanceSettings settings)
        {
            if (!IsValid(settings))
                throw new InvalidDataException("Настройки темы содержат недопустимые значения.");

            AppInstallService.EnsureDirectories();
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings));
            Current = settings;
        }

        public static bool IsValid(AppearanceSettings? settings)
        {
            if (settings == null ||
                !Enum.IsDefined(settings.Theme) ||
                !Enum.IsDefined(settings.MenuStyle))
                return false;

            return settings.Theme != AppearanceTheme.Custom ||
                   settings.CustomPalette?.IsValid() == true;
        }

        public static void Apply(AppearanceSettings settings)
        {
            if (Application.Current == null)
                return;

            var resources = Application.Current.Resources;

            switch (settings.Theme)
            {
                case AppearanceTheme.Black:
                    SetBrush(resources, "BgDark", "#050608");
                    SetBrush(resources, "SurfaceDark", "#101216");
                    SetBrush(resources, "SurfaceBorder", "#30343B");
                    SetBrush(resources, "TextPrimary", "#F7F7F7");
                    SetBrush(resources, "TextMuted", "#A1A1AA");
                    SetBrush(resources, "AccentBlue", "#7C3AED");
                    break;
                case AppearanceTheme.Blue:
                    SetBrush(resources, "BgDark", "#08111F");
                    SetBrush(resources, "SurfaceDark", "#0F1C30");
                    SetBrush(resources, "SurfaceBorder", "#29466A");
                    SetBrush(resources, "TextPrimary", "#F0F9FF");
                    SetBrush(resources, "TextMuted", "#93C5FD");
                    SetBrush(resources, "AccentBlue", "#2563EB");
                    break;
                case AppearanceTheme.Custom when settings.CustomPalette?.IsValid() == true:
                    SetBrush(resources, "BgDark", settings.CustomPalette.Background);
                    SetBrush(resources, "SurfaceDark", settings.CustomPalette.Surface);
                    SetBrush(resources, "SurfaceBorder", settings.CustomPalette.Border);
                    SetBrush(resources, "TextPrimary", settings.CustomPalette.Text);
                    SetBrush(resources, "TextMuted", settings.CustomPalette.Muted);
                    SetBrush(resources, "AccentBlue", settings.CustomPalette.Accent);
                    break;
                default:
                    SetBrush(resources, "BgDark", "#0B0F19");
                    SetBrush(resources, "SurfaceDark", "#131B2E");
                    SetBrush(resources, "SurfaceBorder", "#26334D");
                    SetBrush(resources, "TextPrimary", "#F8FAFC");
                    SetBrush(resources, "TextMuted", "#94A3B8");
                    SetBrush(resources, "AccentBlue", "#2563EB");
                    break;
            }

            if (settings.Theme == AppearanceTheme.Custom &&
                settings.CustomPalette?.IsValid() == true)
            {
                SetBrush(resources, "SuccessGreen", settings.CustomPalette.Success);
                SetBrush(resources, "WarningAmber", settings.CustomPalette.Warning);
                SetBrush(resources, "DangerRed", settings.CustomPalette.Danger);
            }
            else
            {
                SetBrush(resources, "SuccessGreen", "#10B981");
                SetBrush(resources, "WarningAmber", "#F59E0B");
                SetBrush(resources, "DangerRed", "#EF4444");
            }

            if (Application.Current.MainWindow is Window window)
            {
                window.Background = (Brush)resources["BgDark"];
                window.BorderBrush = (Brush)resources["SurfaceBorder"];
            }
        }

        private static void SetBrush(ResourceDictionary resources, string key, string color)
        {
            resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }
    }
}
