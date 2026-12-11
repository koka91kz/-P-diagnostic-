using System;
using System.Threading;
using System.Windows;

namespace CS2CompReady
{
    public partial class App : Application
    {
        private static Mutex? _singleInstanceMutex;

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            if (CS2CompReady.Services.AppInstallService.HandleStartupInstallAndRelocate(e.Args))
            {
                Environment.Exit(0);
                return;
            }

            const string mutexName = @"Global\CS2CompReady_SingleInstance_Mutex";
            _singleInstanceMutex = new Mutex(true, mutexName, out bool createdNew);

            if (!createdNew)
            {
                MessageBox.Show("CS2 CompReady уже запущен.", "CS2 CompReady", MessageBoxButton.OK, MessageBoxImage.Information);
                Environment.Exit(0);
                return;
            }

            var mainWindow = new MainWindow();
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
            base.OnExit(e);
        }
    }
}