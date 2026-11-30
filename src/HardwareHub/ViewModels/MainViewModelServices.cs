using HardwareHub.Services;

namespace HardwareHub.ViewModels
{
    /// <summary>
    /// Serviços usados pela janela principal. Cada um pode ser substituído, por exemplo em testes.
    /// </summary>
    public sealed class MainViewModelServices
    {
        public HardwareService Hardware { get; init; } = new();
        public SoftwareService Software { get; init; } = new();
        public DiskHealthService DiskHealth { get; init; } = new();
        public MaintenanceService Maintenance { get; init; } = new();
        public StressTestService StressTest { get; init; } = new();
        public GpuRenderService GpuRender { get; init; } = new();
        public UpdateService Update { get; init; } = new();
    }
}
