using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace CS2CompReady
{
    public partial class App : Application
    {
        private static Mutex? _singleInstanceMutex;
        private static bool _mainWindowShown;

        [DllImport("kernel32.dll")]
        private static extern uint SetErrorMode(uint uMode);

        private const uint SEM_FAILCRITICALERRORS = 0x0001;
        private const uint SEM_NOGPFAULTERRORBOX = 0x0002;
        private const uint SEM_NOOPENFILEERRORBOX = 0x8000;

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            // Подавляем системные окна ошибок Windows вроде "Unexpected parameters" при опросе устройств/WMI
            try
            {
                SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX | SEM_NOOPENFILEERRORBOX);
            }
            catch { }

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, _) =>
                {
                    if (s is Window win)
                    {
                        try { CS2CompReady.Services.HumanTooltipService.ApplyToWindow(win); }
                        catch { }
                    }
                }));

            try
            {
                if (CS2CompReady.Services.AppInstallService.HandleStartupInstallAndRelocate(e.Args))
                {
                    Shutdown(0);
                    return;
                }
            }
            catch { }

            bool createdNew = true;
            try
            {
                const string mutexName = @"Local\CS2CompReady_SingleInstance_Mutex";
                _singleInstanceMutex = new Mutex(true, mutexName, out createdNew);
            }
            catch
            {
                createdNew = true;
            }

            if (!createdNew)
            {
                MessageBox.Show(
                    "CS2 CompReady уже запущен (проверьте значок в трее возле часов в правом нижнем углу).",
                    "CS2 CompReady",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                Shutdown(0);
                return;
            }

            try
            {
                var mainWindow = new MainWindow();
                MainWindow = mainWindow;
                mainWindow.Show();
                _mainWindowShown = true;
            }
            catch (Exception ex)
            {
                LogCrash("Application_Startup", ex);
                MessageBox.Show(
                    $"Не удалось запустить CS2 CompReady.\n\nПричина: {ex.Message}\n\nПодробности записаны в C:\\CS2CompReady\\crash_log.txt",
                    "Ошибка запуска CS2 CompReady",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown(1);
            }
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LogCrash("DispatcherUnhandledException", e.Exception);
            if (!_mainWindowShown)
            {
                MessageBox.Show(
                    $"Ошибка при открытии окна CS2 CompReady:\n{e.Exception.Message}",
                    "CS2 CompReady",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            e.Handled = true;
        }

        private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
                LogCrash("AppDomainUnhandledException", ex);
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            LogCrash("UnobservedTaskException", e.Exception);
            e.SetObserved();
        }

        private static void LogCrash(string source, Exception ex)
        {
            try
            {
                string logPath = CS2CompReady.Services.AppInstallService.GetAppDataPath("crash_log.txt");
                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex}\n\n";
                File.AppendAllText(logPath, line, Encoding.UTF8);
            }
            catch { }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                _singleInstanceMutex?.ReleaseMutex();
                _singleInstanceMutex?.Dispose();
            }
            catch { }
            base.OnExit(e);
        }
    }
}