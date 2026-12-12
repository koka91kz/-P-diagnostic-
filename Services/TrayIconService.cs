using System;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CS2CompReady.Services
{
    public sealed class TrayIconService : IDisposable
    {
        private readonly Forms.NotifyIcon _notifyIcon;
        private readonly Forms.ContextMenuStrip _menu;
        private readonly Forms.ToolStripMenuItem _statusItem;
        private readonly System.Threading.Timer _telemetryTimer;

        private readonly Func<bool> _isAutoBoostEnabled;
        private readonly Func<bool> _isLaptopDevice;
        private readonly Action _openMainPanelAction;
        private readonly Action _preMatchCleanAction;
        private readonly Action _enableThermalProtectionAction;
        private readonly Action _fullExitAction;

        private DateTime _lastThermalAlertUtc = DateTime.MinValue;
        private int _tickBusy;
        private int _wmiTempFailures;
        private bool _disposed;
        private Drawing.Icon? _ownedIcon;

        public TrayIconService(
            Func<bool> isAutoBoostEnabled,
            Func<bool> isLaptopDevice,
            Action openMainPanelAction,
            Action preMatchCleanAction,
            Action enableThermalProtectionAction,
            Action fullExitAction)
        {
            _isAutoBoostEnabled = isAutoBoostEnabled;
            _isLaptopDevice = isLaptopDevice;
            _openMainPanelAction = openMainPanelAction;
            _preMatchCleanAction = preMatchCleanAction;
            _enableThermalProtectionAction = enableThermalProtectionAction;
            _fullExitAction = fullExitAction;

            _menu = new Forms.ContextMenuStrip();
            _statusItem = new Forms.ToolStripMenuItem("CPU: — | Пинг: — | Буст: Выкл")
            {
                Enabled = false
            };

            var openItem = new Forms.ToolStripMenuItem("Открыть панель", null, (_, _) => RunOnUi(_openMainPanelAction));
            var cleanItem = new Forms.ToolStripMenuItem("Чистый старт перед матчем", null, (_, _) => RunOnUi(_preMatchCleanAction));
            var thermalItem = new Forms.ToolStripMenuItem("Включить защиту от перегрева (99% ЦП)", null, (_, _) => RunOnUi(_enableThermalProtectionAction));
            var exitItem = new Forms.ToolStripMenuItem("Полный выход", null, (_, _) => RunOnUi(_fullExitAction));

            _menu.Items.Add(_statusItem);
            _menu.Items.Add(new Forms.ToolStripSeparator());
            _menu.Items.Add(openItem);
            _menu.Items.Add(cleanItem);
            _menu.Items.Add(thermalItem);
            _menu.Items.Add(new Forms.ToolStripSeparator());
            _menu.Items.Add(exitItem);

            Drawing.Icon icon = Drawing.SystemIcons.Application;
            try
            {
                var resInfo = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app_icon.ico", UriKind.Absolute));
                if (resInfo?.Stream != null)
                {
                    using var stream = resInfo.Stream;
                    _ownedIcon = new Drawing.Icon(stream);
                    icon = _ownedIcon;
                }
            }
            catch { }

            _notifyIcon = new Forms.NotifyIcon
            {
                Icon = icon,
                Visible = true,
                ContextMenuStrip = _menu,
                Text = ClampTooltip("CS2 CompReady Engine v1.5")
            };

            _notifyIcon.DoubleClick += (_, _) => RunOnUi(_openMainPanelAction);

            _telemetryTimer = new System.Threading.Timer(_ => _ = RefreshTelemetryTickAsync(), null, 1000, 5000);
        }

        public void ShowHiddenToTrayNotice()
        {
            if (_disposed) return;
            try
            {
                _notifyIcon.ShowBalloonTip(
                    3000,
                    "CS2 CompReady Engine v1.5",
                    "Авто-буст и мониторинг продолжают работу в системном трее.",
                    Forms.ToolTipIcon.Info);
            }
            catch { }
        }

        private async Task RefreshTelemetryTickAsync()
        {
            if (_disposed) return;
            if (System.Threading.Interlocked.Exchange(ref _tickBusy, 1) == 1) return;

            try
            {
                double? cpuTemp = null;
                if (_wmiTempFailures < 2)
                {
                    cpuTemp = HardwareDiagnosticService.ReadCpuTempQuick();
                    if (!cpuTemp.HasValue) _wmiTempFailures++;
                    else _wmiTempFailures = 0;
                }
                int pingMs = await MeasureQuickPingAsync();
                bool boostOn = _isAutoBoostEnabled();

                string tempText = cpuTemp.HasValue ? $"{cpuTemp.Value:F0}°C" : "N/A";
                string pingText = pingMs > 0 ? $"{pingMs}ms" : "—";
                string boostText = boostOn ? "Вкл" : "Выкл";

                string line = $"CPU: {tempText} | Ping: {pingText} | Буст: {boostText}";
                string tooltip = ClampTooltip($"CS2 CompReady v1.5\nCPU: {tempText} | Ping: {pingText}\nБуст: {boostText}");

                RunOnUi(() =>
                {
                    if (_disposed) return;
                    _statusItem.Text = line;
                    _notifyIcon.Text = tooltip;

                    if (cpuTemp.HasValue && cpuTemp.Value >= 90.0 && (DateTime.UtcNow - _lastThermalAlertUtc).TotalMinutes >= 5)
                    {
                        _lastThermalAlertUtc = DateTime.UtcNow;
                        string hint = _isLaptopDevice()
                            ? $"Температура CPU достигла {cpuTemp.Value:F0}°C! Нажмите в трее «Включить защиту от перегрева (99% ЦП)»."
                            : $"Температура CPU достигла {cpuTemp.Value:F0}°C! Проверьте охлаждение и пыль в системе.";

                        _notifyIcon.ShowBalloonTip(5000, "Перегрев CPU (>= 90°C)", hint, Forms.ToolTipIcon.Warning);
                    }
                });
            }
            catch { }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _tickBusy, 0);
            }
        }

        private static async Task<int> MeasureQuickPingAsync()
        {
            try
            {
                using var p = new Ping();
                var reply = await p.SendPingAsync("1.1.1.1", 1200);
                if (reply.Status == IPStatus.Success)
                    return (int)reply.RoundtripTime;
            }
            catch { }
            return -1;
        }

        private static string ClampTooltip(string text)
        {
            if (string.IsNullOrEmpty(text)) return "CS2 CompReady";
            return text.Length > 63 ? text[..63] : text;
        }

        private static void RunOnUi(Action action)
        {
            try
            {
                var disp = Application.Current?.Dispatcher;
                if (disp != null && !disp.HasShutdownStarted)
                {
                    disp.BeginInvoke(action);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _telemetryTimer.Dispose(); } catch { }
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            catch { }
            try { _menu.Dispose(); } catch { }
            try { _ownedIcon?.Dispose(); } catch { }
            _ownedIcon = null;
        }
    }
}
