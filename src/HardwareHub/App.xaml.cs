using System.Windows;
using HardwareHub.Services;

namespace HardwareHub
{
    public partial class App : Application
    {
        public App()
        {
            DispatcherUnhandledException += (s, e) =>
            {
                AppLog.Error("Exceção não tratada na interface", e.Exception);
                MessageBox.Show(
                    $"O Hardware HUB encontrou um erro e será fechado.\n\n{e.Exception.Message}\n\nDetalhes em:\n{AppLog.CurrentFilePath}",
                    "Hardware HUB",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            };

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                AppLog.Error("Exceção não tratada no processo", e.ExceptionObject as Exception);

            TaskScheduler.UnobservedTaskException += (s, e) =>
                AppLog.Error("Exceção não observada em tarefa", e.Exception);
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            _ = Task.Run(AppLog.PruneOldFiles);
        }
    }
}
