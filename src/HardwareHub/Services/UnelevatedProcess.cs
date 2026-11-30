using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace HardwareHub.Services
{
    /// <summary>
    /// Abre um processo sem elevação, usando o token do Explorer do usuário conectado.
    /// Instaladores por usuário (Spotify, por exemplo) falham quando executados como administrador.
    /// </summary>
    internal static class UnelevatedProcess
    {
        public static bool IsCurrentProcessElevated()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// <summary>
        /// Executa o comando e aguarda o término. Retorna o código de saída.
        /// Lança <see cref="Win32Exception"/> ou <see cref="InvalidOperationException"/> quando
        /// não é possível abrir sem elevação; nesse caso nada foi executado.
        /// </summary>
        public static async Task<int> RunAsync(string exe, string args, string? workingDirectory, CancellationToken ct)
        {
            using SafeAccessTokenHandle token = DuplicateShellToken();

            var startup = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>() };
            var commandLine = new StringBuilder($"\"{exe}\" {args}");
            if (!CreateProcessWithTokenW(token, 0, null, commandLine, 0, IntPtr.Zero, workingDirectory, ref startup, out var info))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            CloseHandle(info.hThread);
            using var handle = new SafeProcessHandle(info.hProcess, ownsHandle: true);
            using var exited = new ManualResetEvent(false) { SafeWaitHandle = new SafeWaitHandle(info.hProcess, ownsHandle: false) };

            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(
                exited, (_, _) => completion.TrySetResult(), null, Timeout.Infinite, executeOnlyOnce: true);
            try
            {
                await completion.Task.WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    using var process = Process.GetProcessById(info.dwProcessId);
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception ex)
                {
                    AppLog.Swallowed(ex);
                }
                throw;
            }
            finally
            {
                wait.Unregister(null);
            }

            if (!GetExitCodeProcess(handle, out uint exitCode))
            {
                AppLog.Swallowed(new Win32Exception(Marshal.GetLastWin32Error()));
                return -1;
            }
            return unchecked((int)exitCode);
        }

        private static SafeAccessTokenHandle DuplicateShellToken()
        {
            IntPtr shellWindow = GetShellWindow();
            if (shellWindow == IntPtr.Zero)
            {
                throw new InvalidOperationException("O Explorer não está em execução.");
            }

            GetWindowThreadProcessId(shellWindow, out int shellPid);
            using var shell = Process.GetProcessById(shellPid);

            const uint TokenQueryAndDuplicate = 0x0008 | 0x0002;
            if (!OpenProcessToken(shell.SafeHandle, TokenQueryAndDuplicate, out SafeAccessTokenHandle shellToken))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            using (shellToken)
            {
                // Se o app foi elevado com a conta de outra pessoa, HKCU pertence a essa conta,
                // e executar como o usuário do Explorer atingiria o perfil errado.
                using var shellUser = new WindowsIdentity(shellToken.DangerousGetHandle());
                using var currentUser = WindowsIdentity.GetCurrent();
                if (!Equals(shellUser.User, currentUser.User))
                {
                    throw new InvalidOperationException("O usuário do Explorer é diferente do usuário do aplicativo.");
                }

                // QUERY | DUPLICATE | ASSIGN_PRIMARY | ADJUST_DEFAULT | ADJUST_SESSIONID
                const uint PrimaryTokenAccess = 0x0008 | 0x0002 | 0x0001 | 0x0080 | 0x0100;
                const int SecurityImpersonation = 2;
                const int TokenPrimary = 1;
                if (!DuplicateTokenEx(shellToken, PrimaryTokenAccess, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out SafeAccessTokenHandle primary))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                return primary;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfo
        {
            public int cb;
            public IntPtr lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInformation
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(SafeAccessTokenHandle token, uint access, IntPtr attributes, int impersonationLevel, int tokenType, out SafeAccessTokenHandle newToken);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcessWithTokenW(SafeAccessTokenHandle token, int logonFlags, string? applicationName, StringBuilder commandLine, int creationFlags, IntPtr environment, string? currentDirectory, ref StartupInfo startupInfo, out ProcessInformation processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(SafeProcessHandle process, out uint exitCode);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
