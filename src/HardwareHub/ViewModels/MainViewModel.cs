using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using HardwareHub.Services;

namespace HardwareHub.ViewModels
{
    public partial class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly HardwareService _hardwareService;
        private readonly SoftwareService _softwareService;
        private readonly DiskHealthService _diskHealthService;
        private readonly MaintenanceService _maintenanceService;
        private readonly StressTestService _stressTestService;
        private readonly GpuRenderService _gpuRenderService;
        private readonly UpdateService _updateService;
        private readonly DispatcherTimer _metricsTimer;
        private bool _isRefreshingInstalled;

        public OptimizationViewModel Optimization { get; }
        public ProgramsStartupViewModel ProgramsStartup { get; }
        public StorageToolsViewModel StorageTools { get; }
        public NetworkOptimizerViewModel NetworkOptimizer { get; }
        public DiagnosticsViewModel Diagnostics { get; }
        public DriversUpdateViewModel DriversUpdate { get; }
        public FormatBackupViewModel FormatBackup { get; }
        public FakeCapacityViewModel FakeCapacity { get; }
        public Windows11ViewModel Windows11 { get; }
        public RestorePointsViewModel RestorePoints { get; }
        public DiskOptimizationViewModel DiskOptimization { get; }
        public WindowsHealthReportViewModel HealthReport { get; }
        public AppsCatalogViewModel AppsCatalog { get; }
        public WhatsNewViewModel WhatsNew { get; }
        public string CurrentVersionLabel => WhatsNew.CurrentVersionLabel;

        public MainViewModel() : this(new MainViewModelServices())
        {
        }

        public MainViewModel(MainViewModelServices services)
        {
            _hardwareService = services.Hardware;
            _softwareService = services.Software;
            _diskHealthService = services.DiskHealth;
            _maintenanceService = services.Maintenance;
            _stressTestService = services.StressTest;
            _gpuRenderService = services.GpuRender;
            _updateService = services.Update;

            Action<string> logOnUi = msg =>
            {
                var dispatcher = System.Windows.Application.Current?.Dispatcher;
                if (dispatcher != null && !dispatcher.CheckAccess())
                    dispatcher.Invoke(() => AppendLog(msg));
                else
                    AppendLog(msg);
            };

            Optimization = new OptimizationViewModel(
                softwareService: _softwareService,
                logCallback: logOnUi);

            ProgramsStartup = new ProgramsStartupViewModel(
                logCallback: logOnUi);

            StorageTools = new StorageToolsViewModel(
                logCallback: logOnUi);

            NetworkOptimizer = new NetworkOptimizerViewModel(
                logCallback: logOnUi);

            Diagnostics = new DiagnosticsViewModel(
                logCallback: logOnUi);

            DriversUpdate = new DriversUpdateViewModel(
                logCallback: logOnUi);

            FormatBackup = new FormatBackupViewModel(
                logCallback: logOnUi);

            FakeCapacity = new FakeCapacityViewModel(
                logCallback: logOnUi);

            Windows11 = new Windows11ViewModel(
                logCallback: logOnUi);

            RestorePoints = new RestorePointsViewModel(
                logCallback: logOnUi);

            DiskOptimization = new DiskOptimizationViewModel(
                logCallback: logOnUi);

            HealthReport = new WindowsHealthReportViewModel(
                logCallback: logOnUi,
                navigateCallback: target => CurrentSection = target);

            AppsCatalog = new AppsCatalogViewModel(
                softwareService: _softwareService,
                logCallback: logOnUi);

            WhatsNew = new WhatsNewViewModel(
                checkUpdatesAsync: () => CheckForUpdatesAsync(silent: false),
                applyUpdateAsync: ApplyUpdateAsync,
                logCallback: logOnUi);

            InitializeNavigation();
            InitializeHardwareCommands();
            InitializeStressTest();
            InitializeDriverCommands();
            InitializeConsole();
            InitializeUpdateCommands();

            // Timer para atualização periódica de métricas de Hardware
            _metricsTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.0)
            };
            _metricsTimer.Tick += (s, e) => UpdateHardwareMetrics();
            _metricsTimer.Start();

            // Leitura imediata de métricas locais rápidas (discos C:/D:, uptime, memória RAM)
            UpdateHardwareMetrics();

            // Inicialização profunda de hardware em background (não bloqueia nada na tela)
            _ = Task.Run(async () =>
            {
                await _hardwareService.InitializeAsync();

                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    UpdateHardwareMetrics();
                });

                // Driver já instalado mas sem temperatura: apenas reinicializa os sensores.
                if (HardwareService.IsPawnIOInstalled && !_hardwareService.HasRealCpuTemperature)
                {
                    await _hardwareService.ReinitializeSensorsAsync();
                    System.Windows.Application.Current?.Dispatcher.Invoke(UpdateHardwareMetrics);
                }

                _ = RefreshDisksHealthAsync();
                _ = RefreshInstalledStatusAsync();
                if (!IsRunningUnderTestRunner())
                {
                    _ = CheckForUpdatesAsync(silent: true);
                    if (!HardwareService.IsPawnIOInstalled)
                    {
                        _ = System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(OfferPawnIOInstall));
                    }
                }
            });
        }

        private static bool IsRunningUnderTestRunner()
        {
            string friendly = AppDomain.CurrentDomain.FriendlyName ?? string.Empty;
            if (friendly.Contains("testhost", StringComparison.OrdinalIgnoreCase))
                return true;

            return AppDomain.CurrentDomain.GetAssemblies()
                .Any(a => string.Equals(a.GetName().Name, "xunit.core", StringComparison.OrdinalIgnoreCase));
        }

        private async Task RefreshInstalledStatusAsync()
        {
            if (_isRefreshingInstalled) return;
            _isRefreshingInstalled = true;
            AppendLog("[INFO] Verificando aplicativos instalados no Windows...");

            try
            {
                await AppsCatalog.RefreshInstalledStatusAsync();
                AppendLog($"[INFO] Verificação de aplicativos concluída. {AppsCatalog.InstalledCount} programas instalados.");
            }
            catch (Exception ex)
            {
                AppendLog($"[ERRO VERIFICAÇÃO] {ex.Message}");
            }
            finally
            {
                _isRefreshingInstalled = false;
            }
        }

        public void Dispose()
        {
            _isDisposed = true;
            _metricsTimer.Stop();
            _stressTestService?.StopCpuTest();
            _gpuRenderService?.Stop();
            ProgramsStartup?.CancelProgramsTask();
            StorageTools?.CancelActiveTask();
            NetworkOptimizer?.CancelActiveTask();
            DriversUpdate?.CancelActiveTask();
            FormatBackup?.CancelActiveTask();
            FakeCapacity?.CancelProbe();
            Windows11?.CancelActiveTask();
            RestorePoints?.CancelActiveTask();
            DiskOptimization?.CancelActiveTask();
            HealthReport?.Dispose();
            _hardwareService.Dispose();
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
