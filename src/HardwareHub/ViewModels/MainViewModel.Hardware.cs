using System.Collections.ObjectModel;
using System.Windows.Input;
using HardwareHub.Models;
using HardwareHub.Services;

namespace HardwareHub.ViewModels
{
    public partial class MainViewModel
    {
        public ObservableCollection<DiskMetrics> Disks { get; } = new();
        public ObservableCollection<DiskHealthInfo> PhysicalDisks { get; } = new();
        public ObservableCollection<MaintenanceTool> MaintenanceTools { get; } = new();

        public ICommand RefreshDisksCommand { get; private set; } = null!;
        public ICommand BenchmarkDiskCommand { get; private set; } = null!;
        public ICommand RunMaintenanceCommand { get; private set; } = null!;
        public ICommand RunMaintenanceInCmdCommand { get; private set; } = null!;
        public ICommand TrimRamQuickCommand { get; private set; } = null!;

        private CpuMetrics _cpu = new();
        private GpuMetrics _gpu = new();
        private RamMetrics _ram = new();
        private SystemOverview _systemInfo = new();

        public CpuMetrics Cpu
        {
            get => _cpu;
            set 
            { 
                _cpu = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(IsPawnIOMissing));
            }
        }

        public GpuMetrics Gpu
        {
            get => _gpu;
            set { _gpu = value; OnPropertyChanged(); }
        }

        public RamMetrics Ram
        {
            get => _ram;
            set { _ram = value; OnPropertyChanged(); }
        }

        public SystemOverview SystemInfo
        {
            get => _systemInfo;
            set { _systemInfo = value; OnPropertyChanged(); }
        }

        private string _refreshDisksButtonText = "🔄 Atualizar S.M.A.R.T.";
        public string RefreshDisksButtonText
        {
            get => _refreshDisksButtonText;
            set { _refreshDisksButtonText = value; OnPropertyChanged(); }
        }

        private bool _isRefreshingDisks = false;
        public bool IsRefreshingDisks
        {
            get => _isRefreshingDisks;
            set
            {
                if (_isRefreshingDisks != value)
                {
                    _isRefreshingDisks = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CanRefreshDisks));
                }
            }
        }
        public bool CanRefreshDisks => !IsRefreshingDisks;

        private void InitializeHardwareCommands()
        {
            TrimRamQuickCommand = new RelayCommand(async _ =>
            {
                await HealthReport.TrimRamAsync();
                UpdateHardwareMetrics();
            });

            RefreshDisksCommand = new RelayCommand(async _ => await RefreshDisksHealthAsync());
            BenchmarkDiskCommand = new RelayCommand(async p =>
            {
                if (p is DiskHealthInfo disk)
                {
                    await _diskHealthService.RunSpeedBenchmarkAsync(disk, msg =>
                    {
                        System.Windows.Application.Current?.Dispatcher.Invoke(() => AppendLog($"[DISCO {disk.Index}] {msg}"));
                    });
                }
            });

            RunMaintenanceCommand = new RelayCommand(async p =>
            {
                if (p is MaintenanceTool tool && tool.CanExecute)
                {
                    await _maintenanceService.RunToolAsync(tool, msg =>
                    {
                        System.Windows.Application.Current?.Dispatcher.Invoke(() => AppendLog(msg));
                    });
                }
            });

            RunMaintenanceInCmdCommand = new RelayCommand(p =>
            {
                if (p is MaintenanceTool tool && tool.CanExecute)
                {
                    _maintenanceService.RunToolInCmd(tool, msg =>
                    {
                        System.Windows.Application.Current?.Dispatcher.Invoke(() => AppendLog(msg));
                    });
                }
            });

            // Carrega ferramentas de manutenção
            foreach (var t in _maintenanceService.GetTools())
            {
                MaintenanceTools.Add(t);
            }
        }

        private bool _isReadingMetrics;
        private bool _isDisposed;

        private async void UpdateHardwareMetrics()
        {
            // Uma leitura lenta não pode acumular outras atrás dela.
            if (_isReadingMetrics || _isDisposed) return;
            _isReadingMetrics = true;

            try
            {
                var physicalDisks = PhysicalDisks.ToList();
                var (cpu, gpu, ram, disks, sys) = await Task.Run(() =>
                {
                    var metrics = _hardwareService.GetCurrentMetrics();

                    // Atualiza sensores de discos físicos em tempo real se já carregados
                    if (physicalDisks.Count > 0)
                    {
                        _hardwareService.EnrichDisksWithSensors(physicalDisks);
                    }

                    return metrics;
                });

                if (_isDisposed) return;

                Cpu = cpu;
                Gpu = gpu;
                Ram = ram;
                SystemInfo = sys;

                // Atualiza coleção de discos se mudou
                if (Disks.Count != disks.Count)
                {
                    Disks.Clear();
                    foreach (var d in disks) Disks.Add(d);
                }
                else
                {
                    for (int i = 0; i < disks.Count; i++)
                    {
                        Disks[i] = disks[i];
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog($"[ERRO SENSOR] {ex.Message}");
            }
            finally
            {
                _isReadingMetrics = false;
            }
        }

        public async Task RefreshDisksHealthAsync()
        {
            if (IsRefreshingDisks) return;

            IsRefreshingDisks = true;
            RefreshDisksButtonText = "⏳ Lendo Sensores S.M.A.R.T....";
            AppendLog("[INFO] Lendo sensores S.M.A.R.T. e integridade dos discos físicos...");

            try
            {
                // Garante pelo menos 600ms de feedback visual caso o WMI responda instantaneamente
                var fetchTask = Task.Run(() => _diskHealthService.GetDisksHealth());
                var minWaitTask = Task.Delay(600);
                await Task.WhenAll(fetchTask, minWaitTask);

                var disks = await fetchTask;
                await Task.Run(() => _hardwareService.EnrichDisksWithSensors(disks));

                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    PhysicalDisks.Clear();
                    foreach (var d in disks)
                    {
                        PhysicalDisks.Add(d);
                    }
                });

                RefreshDisksButtonText = "✓ S.M.A.R.T. Atualizado!";
                AppendLog($"[SUCESSO] {disks.Count} discos físicos analisados com sucesso.");

                _ = Task.Run(async () =>
                {
                    await Task.Delay(2500);
                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                    {
                        RefreshDisksButtonText = "🔄 Atualizar S.M.A.R.T.";
                        IsRefreshingDisks = false;
                    });
                });
            }
            catch (Exception ex)
            {
                RefreshDisksButtonText = "❌ Falha ao Atualizar";
                AppendLog($"[ERRO S.M.A.R.T.] Falha ao analisar discos: {ex.Message}");
                _ = Task.Run(async () =>
                {
                    await Task.Delay(2500);
                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                    {
                        RefreshDisksButtonText = "🔄 Atualizar S.M.A.R.T.";
                        IsRefreshingDisks = false;
                    });
                });
            }
        }
    }
}
