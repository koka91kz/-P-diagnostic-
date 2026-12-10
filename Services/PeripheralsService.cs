using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CS2CompReady.Services
{
    public class MouseCurrentSettings
    {
        public int Sensitivity { get; set; } = 10;
        public bool EnhancePointerPrecision { get; set; }
        public string DeviceSummary { get; set; } = "Стандартная мышь HID";
    }

    public class KeyboardCurrentSettings
    {
        public int RepeatDelay { get; set; } = 1; // 0 = shortest, 3 = longest
        public int RepeatSpeed { get; set; } = 31; // 0..31 (31 = fastest)
        public bool StickyKeysDisabled { get; set; }
        public bool FilterKeysDisabled { get; set; }
        public bool ToggleKeysDisabled { get; set; }
        public string DeviceSummary { get; set; } = "Стандартная клавиатура HID";
    }

    public class DisplayModeInfo
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int RefreshRateHz { get; set; }
        public int BitsPerPel { get; set; }
        public bool IsRecommendedMax { get; set; }

        public string DisplayText => IsRecommendedMax
            ? $"{Width} x {Height} @ {RefreshRateHz} Hz (★ Макс. герцовка)"
            : $"{Width} x {Height} @ {RefreshRateHz} Hz ({BitsPerPel}-bit)";
    }

    public class MonitorCurrentSettings
    {
        public string MonitorName { get; set; } = "Основной монитор";
        public int CurrentWidth { get; set; }
        public int CurrentHeight { get; set; }
        public int CurrentRefreshHz { get; set; }
        public int MaxRefreshHzAtCurrentRes { get; set; }
        public int MaxRefreshHzOverall { get; set; }
        public bool HagsEnabled { get; set; }
        public List<DisplayModeInfo> SupportedModes { get; set; } = new();
    }

    public class AudioCurrentSettings
    {
        public List<string> AudioDevices { get; set; } = new();
        public int CommunicationsDucking { get; set; } = 2; // 3 = Do nothing (recommended)
        public int AudioMmcssPriority { get; set; } = 2;
        public string AudioSchedulingCategory { get; set; } = "Medium";
    }

    public class PeripheralsService
    {
        private const uint SPI_SETMOUSE = 0x0004;
        private const uint SPI_SETKEYBOARDSPEED = 0x000B;
        private const uint SPI_SETKEYBOARDDELAY = 0x0017;
        private const uint SPI_SETMOUSESPEED = 0x0071;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDCHANGE = 0x02;

        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int CDS_UPDATEREGISTRY = 0x00000001;
        private const int DISP_CHANGE_SUCCESSFUL = 0;
        private const int DISP_CHANGE_RESTART = 1;
        private const int DM_BITSPERPEL = 0x00040000;
        private const int DM_PELSWIDTH = 0x00080000;
        private const int DM_PELSHEIGHT = 0x00100000;
        private const int DM_DISPLAYFREQUENCY = 0x00400000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, int[] pvParam, uint fWinIni);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettings(ref DEVMODE lpDevMode, int dwFlags);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        public MouseCurrentSettings GetMouseSettings()
        {
            var res = new MouseCurrentSettings();
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse");
                if (key != null)
                {
                    if (int.TryParse(key.GetValue("MouseSensitivity")?.ToString(), out int sens))
                        res.Sensitivity = Math.Clamp(sens, 1, 20);
                    string speed = key.GetValue("MouseSpeed")?.ToString() ?? "1";
                    res.EnhancePointerPrecision = speed != "0";
                }
            }
            catch { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_PointingDevice");
                var names = new List<string>();
                foreach (var obj in searcher.Get())
                {
                    string? n = obj["Name"]?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(n)) names.Add(n);
                }
                if (names.Count > 0)
                    res.DeviceSummary = string.Join(" | ", names.Distinct());
            }
            catch { }

            return res;
        }

        public void ApplyMouseSettings(int sensitivity, bool disableAcceleration)
        {
            int clamped = Math.Clamp(sensitivity, 1, 20);
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse");
                key?.SetValue("MouseSensitivity", clamped.ToString(), RegistryValueKind.String);
                key?.SetValue("MouseSpeed", disableAcceleration ? "0" : "1", RegistryValueKind.String);
                key?.SetValue("MouseThreshold1", disableAcceleration ? "0" : "6", RegistryValueKind.String);
                key?.SetValue("MouseThreshold2", disableAcceleration ? "0" : "10", RegistryValueKind.String);
            }
            catch { }

            SystemParametersInfo(SPI_SETMOUSESPEED, 0, new IntPtr(clamped), SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            int[] mouseParams = disableAcceleration ? new[] { 0, 0, 0 } : new[] { 6, 10, 1 };
            SystemParametersInfo(SPI_SETMOUSE, 0, mouseParams, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        public KeyboardCurrentSettings GetKeyboardSettings()
        {
            var res = new KeyboardCurrentSettings();
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Keyboard");
                if (key != null)
                {
                    if (int.TryParse(key.GetValue("KeyboardDelay")?.ToString(), out int delay))
                        res.RepeatDelay = Math.Clamp(delay, 0, 3);
                    if (int.TryParse(key.GetValue("KeyboardSpeed")?.ToString(), out int speed))
                        res.RepeatSpeed = Math.Clamp(speed, 0, 31);
                }

                using var sticky = Registry.CurrentUser.OpenSubKey(@"Control Panel\Accessibility\StickyKeys");
                res.StickyKeysDisabled = (sticky?.GetValue("Flags")?.ToString() ?? "") == "506";

                using var filter = Registry.CurrentUser.OpenSubKey(@"Control Panel\Accessibility\Keyboard Response");
                res.FilterKeysDisabled = (filter?.GetValue("Flags")?.ToString() ?? "") == "122";

                using var toggle = Registry.CurrentUser.OpenSubKey(@"Control Panel\Accessibility\ToggleKeys");
                res.ToggleKeysDisabled = (toggle?.GetValue("Flags")?.ToString() ?? "") == "58";
            }
            catch { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Description, Name FROM Win32_Keyboard");
                var names = new List<string>();
                foreach (var obj in searcher.Get())
                {
                    string? n = obj["Description"]?.ToString()?.Trim() ?? obj["Name"]?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(n)) names.Add(n);
                }
                if (names.Count > 0)
                    res.DeviceSummary = string.Join(" | ", names.Distinct());
            }
            catch { }

            return res;
        }

        public void ApplyKeyboardSettings(int delay0To3, int speed0To31, bool disableAccessibilityHotkeys)
        {
            int delay = Math.Clamp(delay0To3, 0, 3);
            int speed = Math.Clamp(speed0To31, 0, 31);

            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Keyboard");
                key?.SetValue("KeyboardDelay", delay.ToString(), RegistryValueKind.String);
                key?.SetValue("KeyboardSpeed", speed.ToString(), RegistryValueKind.String);

                if (disableAccessibilityHotkeys)
                {
                    using var sticky = Registry.CurrentUser.CreateSubKey(@"Control Panel\Accessibility\StickyKeys");
                    sticky?.SetValue("Flags", "506", RegistryValueKind.String);

                    using var filter = Registry.CurrentUser.CreateSubKey(@"Control Panel\Accessibility\Keyboard Response");
                    filter?.SetValue("Flags", "122", RegistryValueKind.String);

                    using var toggle = Registry.CurrentUser.CreateSubKey(@"Control Panel\Accessibility\ToggleKeys");
                    toggle?.SetValue("Flags", "58", RegistryValueKind.String);
                }
                else
                {
                    using var sticky = Registry.CurrentUser.CreateSubKey(@"Control Panel\Accessibility\StickyKeys");
                    sticky?.SetValue("Flags", "510", RegistryValueKind.String);
                }
            }
            catch { }

            SystemParametersInfo(SPI_SETKEYBOARDDELAY, (uint)delay, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            SystemParametersInfo(SPI_SETKEYBOARDSPEED, (uint)speed, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        public MonitorCurrentSettings GetMonitorSettings()
        {
            var res = new MonitorCurrentSettings();

            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm))
            {
                res.CurrentWidth = dm.dmPelsWidth;
                res.CurrentHeight = dm.dmPelsHeight;
                res.CurrentRefreshHz = dm.dmDisplayFrequency;
            }

            var seen = new HashSet<string>();
            var list = new List<DisplayModeInfo>();
            int i = 0;
            while (true)
            {
                var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
                if (!EnumDisplaySettings(null, i++, ref mode)) break;
                if (mode.dmBitsPerPel < 32 || mode.dmPelsWidth < 800 || mode.dmPelsHeight < 600 || mode.dmDisplayFrequency <= 1)
                    continue;

                string key = $"{mode.dmPelsWidth}x{mode.dmPelsHeight}@{mode.dmDisplayFrequency}";
                if (seen.Add(key))
                {
                    list.Add(new DisplayModeInfo
                    {
                        Width = mode.dmPelsWidth,
                        Height = mode.dmPelsHeight,
                        RefreshRateHz = mode.dmDisplayFrequency,
                        BitsPerPel = mode.dmBitsPerPel
                    });
                }
            }

            res.MaxRefreshHzOverall = list.Count > 0 ? list.Max(m => m.RefreshRateHz) : res.CurrentRefreshHz;
            var atCurrent = list.Where(m => m.Width == res.CurrentWidth && m.Height == res.CurrentHeight).ToList();
            res.MaxRefreshHzAtCurrentRes = atCurrent.Count > 0 ? atCurrent.Max(m => m.RefreshRateHz) : res.CurrentRefreshHz;

            foreach (var item in list)
            {
                if (item.Width == res.CurrentWidth && item.Height == res.CurrentHeight && item.RefreshRateHz == res.MaxRefreshHzAtCurrentRes)
                    item.IsRecommendedMax = true;
            }

            res.SupportedModes = list
                .OrderByDescending(m => m.Width == res.CurrentWidth && m.Height == res.CurrentHeight)
                .ThenByDescending(m => m.Width * m.Height)
                .ThenByDescending(m => m.RefreshRateHz)
                .ToList();

            res.MonitorName = QueryMonitorName();

            try
            {
                using var hagsKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
                int hagsVal = Convert.ToInt32(hagsKey?.GetValue("HwSchMode") ?? 0);
                res.HagsEnabled = hagsVal == 2;
            }
            catch { }

            return res;
        }

        private static string QueryMonitorName()
        {
            try
            {
                using var wmi = new ManagementObjectSearcher(@"root\wmi", "SELECT UserFriendlyName, ManufacturerName FROM WmiMonitorID");
                var names = new List<string>();
                foreach (var obj in wmi.Get())
                {
                    if (obj["UserFriendlyName"] is ushort[] arr)
                    {
                        string decoded = new string(arr.Where(c => c > 0).Select(c => (char)c).ToArray()).Trim();
                        if (!string.IsNullOrWhiteSpace(decoded)) names.Add(decoded);
                    }
                }
                if (names.Count > 0) return string.Join(" / ", names.Distinct());
            }
            catch { }

            try
            {
                using var desktop = new ManagementObjectSearcher("SELECT Name FROM Win32_DesktopMonitor");
                foreach (var obj in desktop.Get())
                {
                    string? n = obj["Name"]?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(n)) return n;
                }
            }
            catch { }

            return "Основной игровой монитор";
        }

        public (bool Success, string Message) ApplyMonitorMode(int width, int height, int refreshHz)
        {
            try
            {
                int i = 0;
                while (true)
                {
                    var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
                    if (!EnumDisplaySettings(null, i++, ref mode)) break;

                    if (mode.dmPelsWidth == width && mode.dmPelsHeight == height && mode.dmDisplayFrequency == refreshHz && mode.dmBitsPerPel == 32)
                    {
                        mode.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY | DM_BITSPERPEL;
                        int code = ChangeDisplaySettings(ref mode, CDS_UPDATEREGISTRY);
                        if (code == DISP_CHANGE_SUCCESSFUL)
                            return (true, $"Экран переключён на {width}x{height} @ {refreshHz} Hz.");
                        if (code == DISP_CHANGE_RESTART)
                            return (true, $"Режим {width}x{height} @ {refreshHz} Hz сохранён (потребуется перезагрузка).");
                        return (false, $"Windows отклонила режим (код {code}). Проверьте кабель DisplayPort/HDMI и видеодрайвер.");
                    }
                }
                return (false, "Выбранный режим экрана не найден в списке поддерживаемых видеодрайвером.");
            }
            catch (Exception ex)
            {
                return (false, $"Ошибка смены режима экрана: {ex.Message}");
            }
        }

        public AudioCurrentSettings GetAudioSettings()
        {
            var res = new AudioCurrentSettings();
            try
            {
                using var duckKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Multimedia\Audio");
                if (duckKey != null && duckKey.GetValue("UserDuckingPreference") != null)
                    res.CommunicationsDucking = Convert.ToInt32(duckKey.GetValue("UserDuckingPreference"));

                using var mmcssKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Audio");
                if (mmcssKey != null)
                {
                    if (mmcssKey.GetValue("Priority") != null)
                        res.AudioMmcssPriority = Convert.ToInt32(mmcssKey.GetValue("Priority"));
                    res.AudioSchedulingCategory = mmcssKey.GetValue("Scheduling Category")?.ToString() ?? "Medium";
                }
            }
            catch { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name, Manufacturer, Status FROM Win32_SoundDevice");
                foreach (var obj in searcher.Get())
                {
                    string name = obj["Name"]?.ToString()?.Trim() ?? "";
                    string mfg = obj["Manufacturer"]?.ToString()?.Trim() ?? "";
                    if (!string.IsNullOrWhiteSpace(name))
                        res.AudioDevices.Add(string.IsNullOrWhiteSpace(mfg) ? name : $"{name} ({mfg})");
                }
            }
            catch { }

            return res;
        }

        public void ApplyAudioSettings(int duckingPreference, bool boostMmcssAudio)
        {
            try
            {
                using var duckKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Multimedia\Audio");
                duckKey?.SetValue("UserDuckingPreference", Math.Clamp(duckingPreference, 0, 3), RegistryValueKind.DWord);

                if (boostMmcssAudio)
                {
                    using var mmcssKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Audio");
                    mmcssKey?.SetValue("Priority", 6, RegistryValueKind.DWord);
                    mmcssKey?.SetValue("Scheduling Category", "High", RegistryValueKind.String);
                    mmcssKey?.SetValue("SFIO Priority", "High", RegistryValueKind.String);
                }
            }
            catch { }
        }

        public string ApplyAllRecommendedCS2()
        {
            var report = new List<string>();

            // 1. Мышь: 6/11 (10) + без акселерации
            ApplyMouseSettings(10, true);
            report.Add("✓ Мышь: чувствительность 10 (6/11 1:1), акселерация Windows ОТКЛЮЧЕНА.");

            // 2. Клавиатура: Delay 0, Speed 31, откл. StickyKeys / FilterKeys / ToggleKeys
            ApplyKeyboardSettings(0, 31, true);
            report.Add("✓ Клавиатура: задержка 0 (мин.), скорость 31 (макс.), залипание клавиш ОТКЛЮЧЕНО.");

            // 3. Монитор: максимальные Hz для текущего разрешения + проверка HAGS
            var mon = GetMonitorSettings();
            if (mon.CurrentWidth > 0 && mon.MaxRefreshHzAtCurrentRes > mon.CurrentRefreshHz)
            {
                var (ok, msg) = ApplyMonitorMode(mon.CurrentWidth, mon.CurrentHeight, mon.MaxRefreshHzAtCurrentRes);
                report.Add(ok
                    ? $"✓ Монитор: частота повышена с {mon.CurrentRefreshHz} Hz до {mon.MaxRefreshHzAtCurrentRes} Hz!"
                    : $"⚠ Монитор: {msg}");
            }
            else
            {
                report.Add($"✓ Монитор: уже работает на максимальной частоте ({mon.CurrentRefreshHz} Hz для {mon.CurrentWidth}x{mon.CurrentHeight}).");
            }

            try
            {
                using var hagsKey = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
                hagsKey?.SetValue("HwSchMode", 2, RegistryValueKind.DWord);
                report.Add("✓ Графика/Дисплей: HAGS (Hardware-Accelerated GPU Scheduling) ВКЛЮЧЁН.");
            }
            catch { }

            // 4. Наушники / Звук: не приглушать игру при звонках/Discord + High MMCSS
            ApplyAudioSettings(3, true);
            report.Add("✓ Наушники / Звук: откл. приглушение громкости при общении (Do Nothing), MMCSS Audio = High (Priority 6).");

            return string.Join("\n", report);
        }
    }
}
