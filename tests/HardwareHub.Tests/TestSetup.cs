using System.Runtime.CompilerServices;
using HardwareHub.Services;

namespace HardwareHub.Tests
{
    internal static class TestSetup
    {
        [ModuleInitializer]
        internal static void Initialize() => HardwareService.NativeSensorsEnabled = false;
    }
}
