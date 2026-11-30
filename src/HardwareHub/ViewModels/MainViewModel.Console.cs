using System.Windows.Input;

namespace HardwareHub.ViewModels
{
    public partial class MainViewModel
    {
        public ICommand ClearLogsCommand { get; private set; } = null!;

        private string _logOutput = "Console de atividades iniciado...\n";

        public string LogOutput
        {
            get => _logOutput;
            set { _logOutput = value; OnPropertyChanged(); }
        }

        private const int MaxConsoleLines = 2000;
        private readonly Queue<string> _consoleLines = new();

        private void AppendLog(string message)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(() => AppendLog(message)));
                return;
            }

            _consoleLines.Enqueue($"[{DateTime.Now:HH:mm:ss}] {message}\n");
            while (_consoleLines.Count > MaxConsoleLines) _consoleLines.Dequeue();
            LogOutput = string.Concat(_consoleLines);
        }

        private void InitializeConsole()
        {
            ClearLogsCommand = new RelayCommand(_ =>
            {
                _consoleLines.Clear();
                LogOutput = "";
            });
        }
    }
}
