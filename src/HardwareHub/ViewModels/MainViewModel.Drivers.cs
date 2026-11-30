using System.Windows.Input;
using HardwareHub.Services;

namespace HardwareHub.ViewModels
{
    public partial class MainViewModel
    {
        public ICommand InstallPawnIOCommand { get; private set; } = null!;
        public ICommand DismissPawnBannerCommand { get; private set; } = null!;

        private bool _isPawnBannerDismissed = false;
        private bool _isInstallingPawn = false;
        public bool IsPawnIOMissing => !_isPawnBannerDismissed && _hardwareService.IsInitialized && (!HardwareService.IsPawnIOInstalled || !_hardwareService.HasRealCpuTemperature);
        public bool IsInstallingPawn => _isInstallingPawn;
        public bool CanInstallPawn => !_isInstallingPawn;
        public string PawnButtonText => _isInstallingPawn ? "⏳ Instalando..." : "Instalar Driver ➔";

        private void InitializeDriverCommands()
        {
            InstallPawnIOCommand = new RelayCommand(async _ =>
            {
                if (_isInstallingPawn) return;
                _isInstallingPawn = true;
                OnPropertyChanged(nameof(IsInstallingPawn));
                OnPropertyChanged(nameof(CanInstallPawn));
                OnPropertyChanged(nameof(PawnButtonText));
                AppendLog("[DRIVER] Iniciando instalação do driver de sensores PawnIO...");

                try
                {
                    // 1. Tenta instalação direta via instalador embutido / GitHub (instantâneo e funciona offline!)
                    if (!HardwareService.IsPawnIOInstalled)
                    {
                        AppendLog("[DRIVER] Iniciando instalação do driver de sensores PawnIO integrado...");
                        await _softwareService.InstallPawnIODirectAsync(msg =>
                        {
                            System.Windows.Application.Current?.Dispatcher.Invoke(() => AppendLog(msg));
                        });
                    }

                    // 2. Se falhar o instalador direto, tenta pelo winget
                    if (!HardwareService.IsPawnIOInstalled)
                    {
                        var pawnItem = _softwareService.GetCatalog().FirstOrDefault(x => x.Id == "pawnio");
                        if (pawnItem != null)
                        {
                            await _softwareService.InstallPackageAsync(pawnItem, msg =>
                            {
                                System.Windows.Application.Current?.Dispatcher.Invoke(() => AppendLog(msg));
                            });
                        }
                    }

                    if (HardwareService.IsPawnIOInstalled)
                    {
                        AppendLog("[DRIVER] Driver PawnIO instalado com sucesso! Reinicializando sensores da CPU...");
                        await _hardwareService.ReinitializeSensorsAsync();
                        UpdateHardwareMetrics();
                    }
                    else
                    {
                        AppendLog("[DRIVER] Não foi possível concluir a instalação automática. Você pode baixar em https://pawnio.eu");
                    }
                }
                catch (Exception ex)
                {
                    AppendLog($"[ERRO DRIVER] {ex.Message}");
                }
                finally
                {
                    _isInstallingPawn = false;
                    OnPropertyChanged(nameof(IsInstallingPawn));
                    OnPropertyChanged(nameof(CanInstallPawn));
                    OnPropertyChanged(nameof(PawnButtonText));
                    OnPropertyChanged(nameof(IsPawnIOMissing));
                }
            }, _ => !_isInstallingPawn);

            DismissPawnBannerCommand = new RelayCommand(_ =>
            {
                _isPawnBannerDismissed = true;
                OnPropertyChanged(nameof(IsPawnIOMissing));
            });
        }

        private static string PawnIODeclinedMarkerPath => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HardwareHub", "pawnio-declined");

        /// <summary>
        /// Pergunta antes de instalar o driver de kernel. A recusa é lembrada;
        /// a instalação continua disponível pelo botão da interface.
        /// </summary>
        private void OfferPawnIOInstall()
        {
            if (System.IO.File.Exists(PawnIODeclinedMarkerPath))
            {
                AppendLog("[DRIVER] PawnIO não instalado. Use o botão de instalação do driver para ler as temperaturas.");
                return;
            }

            var answer = System.Windows.MessageBox.Show(
                "Para ler as temperaturas da CPU, o Hardware HUB precisa do PawnIO (driver de kernel assinado, de namazso).\n\nDeseja instalar agora?",
                "Instalar driver de sensores",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question,
                System.Windows.MessageBoxResult.No);

            if (answer == System.Windows.MessageBoxResult.Yes)
            {
                InstallPawnIOCommand.Execute(null);
                return;
            }

            AppendLog("[DRIVER] Instalação do PawnIO recusada. Você pode instalar depois pelo botão do driver.");
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PawnIODeclinedMarkerPath)!);
                System.IO.File.WriteAllText(PawnIODeclinedMarkerPath, "");
            }
            catch (Exception ex)
            {
                AppendLog($"[DRIVER] Não foi possível salvar a preferência: {ex.Message}");
            }
        }
    }
}
