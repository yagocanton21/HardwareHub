using System.Windows.Input;
using HardwareHub.Services;

namespace HardwareHub.ViewModels
{
    public partial class MainViewModel
    {
        public ICommand StartCpuStressCommand { get; private set; } = null!;
        public ICommand StartCpuBenchmarkCommand { get; private set; } = null!;
        public ICommand StopCpuTestCommand { get; private set; } = null!;
        public ICommand StartGpuRenderCommand { get; private set; } = null!;
        public ICommand StopGpuRenderCommand { get; private set; } = null!;

        public bool IsCpuStressRunning => _stressTestService.IsCpuStressRunning;
        public bool IsCpuBenchRunning => _stressTestService.IsCpuBenchRunning;
        public bool IsGpuRenderRunning => _gpuRenderService.IsRunning;
        public double SingleCoreScore => _stressTestService.SingleCoreScore;
        public double MultiCoreScore => _stressTestService.MultiCoreScore;
        public double MultiThreadRatio => _stressTestService.MultiThreadRatio;
        public double CpuMaxObservedTemp => _stressTestService.MaxObservedTemp;
        public double CpuStartTemp => _stressTestService.StartTemp;
        public string CpuStressElapsed => _stressTestService.ElapsedTime.ToString(@"mm\:ss");
        public int GpuRenderFps => _gpuRenderService.CurrentFps;
        public string GpuRenderElapsed => _gpuRenderService.ElapsedTime.ToString(@"mm\:ss");
        public bool IsThermalWarning => Cpu.Temperature >= 85.0;
        public System.Windows.Media.Media3D.MeshGeometry3D TorusMesh { get; } = GpuRenderService.CreateTorusMesh();

        private void InitializeStressTest()
        {
            _stressTestService.StateChanged += () =>
            {
                OnPropertyChanged(nameof(IsCpuStressRunning));
                OnPropertyChanged(nameof(IsCpuBenchRunning));
                OnPropertyChanged(nameof(SingleCoreScore));
                OnPropertyChanged(nameof(MultiCoreScore));
                OnPropertyChanged(nameof(MultiThreadRatio));
                OnPropertyChanged(nameof(CpuMaxObservedTemp));
                OnPropertyChanged(nameof(CpuStartTemp));
                OnPropertyChanged(nameof(CpuStressElapsed));
                OnPropertyChanged(nameof(IsThermalWarning));
            };

            _gpuRenderService.StateChanged += () =>
            {
                OnPropertyChanged(nameof(IsGpuRenderRunning));
                OnPropertyChanged(nameof(GpuRenderFps));
                OnPropertyChanged(nameof(GpuRenderElapsed));
            };

            StartCpuStressCommand = new RelayCommand(async _ =>
            {
                await _stressTestService.StartCpuStressAsync(() => Cpu.Temperature, AppendLog);
            });

            StartCpuBenchmarkCommand = new RelayCommand(async _ =>
            {
                await _stressTestService.StartCpuBenchmarkAsync(() => Cpu.Temperature, AppendLog);
            });

            StopCpuTestCommand = new RelayCommand(_ =>
            {
                _stressTestService.StopCpuTest();
            });

            StartGpuRenderCommand = new RelayCommand(_ =>
            {
                _gpuRenderService.Start();
                AppendLog("[GPU 3D RENDER] Teste de renderização gráfica 3D iniciado.");
            });

            StopGpuRenderCommand = new RelayCommand(_ =>
            {
                _gpuRenderService.Stop();
                AppendLog("[GPU 3D RENDER] Teste de renderização gráfica 3D finalizado.");
            });
        }
    }
}
