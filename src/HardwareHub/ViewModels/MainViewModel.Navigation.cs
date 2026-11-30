using System.Windows.Input;

namespace HardwareHub.ViewModels
{
    public partial class MainViewModel
    {
        public ICommand NavigateCommand { get; private set; } = null!;
        public ICommand OpenWhatsNewCommand { get; private set; } = null!;

        private string _currentSection = "Dashboard";

        public string CurrentSection
        {
            get => _currentSection;
            set
            {
                if (_currentSection != value)
                {
                    _currentSection = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsDashboardActive));
                    OnPropertyChanged(nameof(IsHardwareActive));
                    OnPropertyChanged(nameof(IsDisksActive));
                    OnPropertyChanged(nameof(IsMaintenanceActive));
                    OnPropertyChanged(nameof(IsOptimizationActive));
                    OnPropertyChanged(nameof(IsPostFormatActive));
                    OnPropertyChanged(nameof(IsAppsActive));
                    OnPropertyChanged(nameof(IsProgramsManagerActive));
                    OnPropertyChanged(nameof(IsStartupManagerActive));
                    OnPropertyChanged(nameof(IsStorageToolsActive));
                    OnPropertyChanged(nameof(IsNetworkOptimizerActive));
                    OnPropertyChanged(nameof(IsDiagnosticsActive));
                    OnPropertyChanged(nameof(IsBatteryNavActive));
                    OnPropertyChanged(nameof(IsPeripheralsNavActive));
                    OnPropertyChanged(nameof(IsDriversUpdateActive));
                    OnPropertyChanged(nameof(IsFormatBackupActive));
                    OnPropertyChanged(nameof(IsFakeCapacityActive));
                    OnPropertyChanged(nameof(IsWindows11Active));
                    OnPropertyChanged(nameof(IsRestorePointsActive));
                    OnPropertyChanged(nameof(IsDiskOptimizationActive));
                    OnPropertyChanged(nameof(IsHealthReportActive));
                    OnPropertyChanged(nameof(IsWhatsNewActive));
                    OnPropertyChanged(nameof(IsSettingsActive));
                    OnPropertyChanged(nameof(IsStressTestActive));

                    if (value == "ProgramsManager")
                        ProgramsStartup?.EnsureProgramsLoaded();
                    else if (value == "StartupManager")
                        ProgramsStartup?.EnsureStartupLoaded();
                    else if (value == "StorageTools")
                        StorageTools?.EnsureLoaded();
                    else if (value == "NetworkOptimizer")
                        NetworkOptimizer?.EnsureLoaded();
                    else if (value == "Diagnostics" && Diagnostics?.IsBatteryTabActive == true)
                        Diagnostics.EnsureBatteryLoaded();
                    else if (value == "DriversUpdate")
                        DriversUpdate?.EnsureLoaded();
                    else if (value == "FakeCapacity")
                        FakeCapacity?.EnsureLoaded();
                    else if (value == "Windows11")
                        Windows11?.EnsureLoaded();
                    else if (value == "RestorePoints")
                        RestorePoints?.EnsureLoaded();
                    else if (value == "DiskOptimization")
                        DiskOptimization?.EnsureLoaded();
                    else if (value == "HealthReport")
                        _ = HealthReport?.EnsureInitializedAsync();
                }
            }
        }

        public bool IsDashboardActive => CurrentSection == "Dashboard";
        public bool IsHardwareActive => CurrentSection == "Hardware";
        public bool IsDisksActive => CurrentSection == "Disks";
        public bool IsMaintenanceActive => CurrentSection == "Maintenance";
        public bool IsOptimizationActive => CurrentSection == "Optimization";
        public bool IsPostFormatActive => CurrentSection == "PostFormat";
        public bool IsAppsActive => CurrentSection == "Apps";
        public bool IsProgramsManagerActive => CurrentSection == "ProgramsManager";
        public bool IsStartupManagerActive => CurrentSection == "StartupManager";
        public bool IsStorageToolsActive => CurrentSection == "StorageTools";
        public bool IsNetworkOptimizerActive => CurrentSection == "NetworkOptimizer";
        public bool IsDiagnosticsActive => CurrentSection == "Diagnostics";
        public bool IsBatteryNavActive => IsDiagnosticsActive && Diagnostics.IsBatteryTabActive;
        public bool IsPeripheralsNavActive => IsDiagnosticsActive && !Diagnostics.IsBatteryTabActive;
        public bool IsDriversUpdateActive => CurrentSection == "DriversUpdate";
        public bool IsFormatBackupActive => CurrentSection == "FormatBackup";
        public bool IsFakeCapacityActive => CurrentSection == "FakeCapacity";
        public bool IsWindows11Active => CurrentSection == "Windows11";
        public bool IsRestorePointsActive => CurrentSection == "RestorePoints";
        public bool IsDiskOptimizationActive => CurrentSection == "DiskOptimization";
        public bool IsHealthReportActive => CurrentSection == "HealthReport";
        public bool IsWhatsNewActive => CurrentSection == "WhatsNew";
        public bool IsSettingsActive => CurrentSection == "Settings";
        public bool IsStressTestActive => CurrentSection == "StressTest";

        private void InitializeNavigation()
        {
            OpenWhatsNewCommand = new RelayCommand(_ => CurrentSection = "WhatsNew");

            Diagnostics.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(DiagnosticsViewModel.ActiveSubTab))
                {
                    OnPropertyChanged(nameof(IsBatteryNavActive));
                    OnPropertyChanged(nameof(IsPeripheralsNavActive));
                }
            };

            NavigateCommand = new RelayCommand(p =>
            {
                if (p is string raw)
                {
                    int sep = raw.IndexOf(':');
                    if (sep > 0)
                    {
                        string section = raw[..sep];
                        string subTab = raw[(sep + 1)..];
                        if (section == "Diagnostics")
                            Diagnostics.ActiveSubTab = subTab;
                        CurrentSection = section;
                    }
                    else
                    {
                        if (raw == "Diagnostics")
                            Diagnostics.ActiveSubTab = "Battery";
                        CurrentSection = raw;
                    }
                }
            });
        }
    }
}
