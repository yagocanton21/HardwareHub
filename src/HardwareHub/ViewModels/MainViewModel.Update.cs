using System.Windows.Input;
using HardwareHub.Services;

namespace HardwareHub.ViewModels
{
    public partial class MainViewModel
    {
        public ICommand CheckForUpdatesCommand { get; private set; } = null!;
        public ICommand ApplyUpdateCommand { get; private set; } = null!;
        public ICommand DismissUpdateBannerCommand { get; private set; } = null!;

        private UpdateInfo? _availableUpdate;
        private bool _isDownloadingUpdate;
        private double _updateDownloadProgress;
        private string _updateButtonText = "⚡ Atualizar Agora";

        public UpdateInfo? AvailableUpdate
        {
            get => _availableUpdate;
            set
            {
                _availableUpdate = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsUpdateAvailable));
                OnPropertyChanged(nameof(LatestVersionText));
                OnPropertyChanged(nameof(UpdateChangelogSummary));
                OnPropertyChanged(nameof(CanApplyUpdate));
                WhatsNew?.SyncPendingUpdate(_availableUpdate, _isDownloadingUpdate, _updateDownloadProgress, _updateButtonText);
            }
        }

        private bool _isUpdateBannerDismissed = false;
        public bool IsUpdateAvailable => !_isUpdateBannerDismissed && (_availableUpdate?.IsAvailable ?? false);
        public string LatestVersionText => _availableUpdate != null ? $"v{_availableUpdate.LatestVersion} ({_availableUpdate.FormattedSize})" : "";
        public string UpdateChangelogSummary => !string.IsNullOrWhiteSpace(_availableUpdate?.Changelog) ? _availableUpdate.Changelog.Trim() : "Melhorias de desempenho e correções de estabilidade.";

        public bool IsDownloadingUpdate
        {
            get => _isDownloadingUpdate;
            set
            {
                if (_isDownloadingUpdate != value)
                {
                    _isDownloadingUpdate = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CanApplyUpdate));
                    WhatsNew?.SyncPendingUpdate(_availableUpdate, _isDownloadingUpdate, _updateDownloadProgress, _updateButtonText);
                }
            }
        }

        public double UpdateDownloadProgress
        {
            get => _updateDownloadProgress;
            set
            {
                if (Math.Abs(_updateDownloadProgress - value) > 0.01)
                {
                    _updateDownloadProgress = value;
                    OnPropertyChanged();
                    WhatsNew?.SyncPendingUpdate(_availableUpdate, _isDownloadingUpdate, _updateDownloadProgress, _updateButtonText);
                }
            }
        }

        public string UpdateButtonText
        {
            get => _updateButtonText;
            set
            {
                if (_updateButtonText != value)
                {
                    _updateButtonText = value;
                    OnPropertyChanged();
                    WhatsNew?.SyncPendingUpdate(_availableUpdate, _isDownloadingUpdate, _updateDownloadProgress, _updateButtonText);
                }
            }
        }

        public bool CanApplyUpdate => !_isDownloadingUpdate && IsUpdateAvailable;

        private void InitializeUpdateCommands()
        {
            CheckForUpdatesCommand = new RelayCommand(async _ => await CheckForUpdatesAsync(silent: false));
            ApplyUpdateCommand = new RelayCommand(async _ => await ApplyUpdateAsync(), _ => CanApplyUpdate);
            DismissUpdateBannerCommand = new RelayCommand(_ =>
            {
                _isUpdateBannerDismissed = true;
                OnPropertyChanged(nameof(IsUpdateAvailable));
            });
        }

        public async Task CheckForUpdatesAsync(bool silent = false)
        {
            try
            {
                if (!silent)
                {
                    AppendLog("[ATUALIZAÇÃO] Verificando se há novas versões disponíveis no GitHub...");
                }

                var update = await _updateService.CheckForUpdatesAsync();
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    AvailableUpdate = update;
                    if (update.IsAvailable)
                    {
                        AppendLog($"[ATUALIZAÇÃO] Nova versão detectada: v{update.LatestVersion} ({update.FormattedSize}). Clique no banner 'Atualizar' para instalar.");
                    }
                    else if (!string.IsNullOrEmpty(update.ErrorMessage) && !silent)
                    {
                        AppendLog($"[ATUALIZAÇÃO] {update.ErrorMessage}");
                    }
                    else if (!silent)
                    {
                        AppendLog($"[ATUALIZAÇÃO] Você já está executando a versão mais recente (v{update.CurrentVersion}).");
                    }
                });
            }
            catch (Exception ex)
            {
                if (!silent)
                {
                    AppendLog($"[ERRO AO VERIFICAR ATUALIZAÇÃO] {ex.Message}");
                }
            }
        }

        public async Task ApplyUpdateAsync()
        {
            if (_availableUpdate == null || string.IsNullOrEmpty(_availableUpdate.DownloadUrl) || IsDownloadingUpdate)
                return;

            IsDownloadingUpdate = true;
            UpdateDownloadProgress = 0;
            UpdateButtonText = "Baixando 0%...";

            var progress = new Progress<double>(percent =>
            {
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    UpdateDownloadProgress = percent;
                    UpdateButtonText = $"Baixando {percent:F0}%...";
                });
            });

            try
            {
                AppendLog($"[ATUALIZAÇÃO] Baixando instalador da versão v{_availableUpdate.LatestVersion}...");
                await _updateService.DownloadAndInstallUpdateAsync(
                    _availableUpdate.DownloadUrl,
                    progress,
                    msg => System.Windows.Application.Current?.Dispatcher.Invoke(() => AppendLog(msg)),
                    _availableUpdate.Sha256SumsUrl,
                    _availableUpdate.AssetName);
            }
            catch (Exception ex)
            {
                AppendLog($"[ERRO NA ATUALIZAÇÃO] {ex.Message}");
                UpdateButtonText = "Tentar Novamente";
                IsDownloadingUpdate = false;
            }
        }
    }
}
