using System.Diagnostics;
using System.IO;
using System.Text;

namespace HardwareHub.Services
{
    /// <summary>
    /// Ponto único de execução do winget: localização do executável, fila e leitura de saída.
    /// </summary>
    public static class WingetCli
    {
        internal const string MutexName = @"Local\HardwareHub-winget-instalacao";

        private sealed class Lease(ManualResetEventSlim releaseSignal) : IDisposable
        {
            private int _released;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _released, 1) == 0) releaseSignal.Set();
            }
        }

        /// <summary>
        /// Alias oficial do perfil atual, depois a pasta protegida WindowsApps e por fim o PATH.
        /// </summary>
        public static string GetPath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string alias = Path.Combine(localAppData, "Microsoft", "WindowsApps", "winget.exe");
            if (File.Exists(alias)) return alias;

            try
            {
                string windowsApps = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
                string? newest = Directory
                    .EnumerateDirectories(windowsApps, "Microsoft.DesktopAppInstaller_*")
                    .Select(dir => Path.Combine(dir, "winget.exe"))
                    .Where(File.Exists)
                    .OrderByDescending(File.GetLastWriteTime)
                    .FirstOrDefault();
                if (newest != null) return newest;
            }
            catch (Exception ex)
            {
                AppLog.Swallowed(ex);
            }

            return "winget.exe";
        }

        /// <summary>
        /// Reserva a vez de usar o winget entre telas e entre instâncias do aplicativo.
        /// O mutex tem afinidade de thread, por isso uma thread dedicada o adquire e libera:
        /// quem chama nunca bloqueia (inclusive a thread da interface).
        /// </summary>
        public static Task<IDisposable> AcquireLockAsync(Action? onWaiting = null, CancellationToken ct = default)
        {
            var acquired = new TaskCompletionSource<IDisposable>(TaskCreationOptions.RunContinuationsAsynchronously);

            var thread = new Thread(() =>
            {
                try
                {
                    using var releaseSignal = new ManualResetEventSlim(false);
                    using var mutex = new Mutex(false, MutexName);
                    bool holdsMutex = false;
                    bool notified = false;
                    int waitMs = 0;

                    while (!holdsMutex)
                    {
                        if (ct.IsCancellationRequested)
                        {
                            acquired.TrySetCanceled(ct);
                            return;
                        }

                        try
                        {
                            holdsMutex = mutex.WaitOne(waitMs);
                        }
                        catch (AbandonedMutexException)
                        {
                            holdsMutex = true;
                        }

                        waitMs = 200;
                        if (!holdsMutex && !notified)
                        {
                            notified = true;
                            onWaiting?.Invoke();
                        }
                    }

                    acquired.TrySetResult(new Lease(releaseSignal));
                    releaseSignal.Wait();
                    mutex.ReleaseMutex();
                }
                catch (Exception ex)
                {
                    acquired.TrySetException(ex);
                }
            })
            {
                IsBackground = true,
                Name = "HardwareHub-WingetLock"
            };
            thread.Start();

            return acquired.Task;
        }

        /// <summary>
        /// Executa um processo sem janela, entregando cada linha (separada por CR ou LF) conforme chega.
        /// O retorno traz a saída padrão seguida da saída de erro. Cancelar encerra a árvore do processo.
        /// </summary>
        public static async Task<(int ExitCode, string Output)> RunAsync(
            string fileName,
            string arguments,
            Action<string>? onLine = null,
            CancellationToken ct = default)
        {
            var psi = new ProcessStartInfo(fileName, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var proc = Process.Start(psi)
                ?? throw new InvalidOperationException($"Não foi possível iniciar '{fileName}'.");

            var output = new StringBuilder();
            Task readOut = ReadLinesAsync(proc.StandardOutput, output, onLine, ct);
            Task<string> readErr = proc.StandardError.ReadToEndAsync(ct);

            try
            {
                await proc.WaitForExitAsync(ct);
                await readOut;
                output.Append(await readErr);
            }
            catch (OperationCanceledException)
            {
                try { proc.Kill(entireProcessTree: true); }
                catch (Exception ex) { AppLog.Swallowed(ex); }
                throw;
            }

            return (proc.ExitCode, output.ToString());
        }

        private static async Task ReadLinesAsync(
            StreamReader reader,
            StringBuilder output,
            Action<string>? onLine,
            CancellationToken ct)
        {
            char[] buffer = new char[1024];
            var line = new StringBuilder();

            void Flush()
            {
                string text = line.ToString();
                line.Clear();
                if (!string.IsNullOrWhiteSpace(text)) onLine?.Invoke(text.Trim());
            }

            int read;
            while ((read = await reader.ReadAsync(buffer.AsMemory(), ct)) > 0)
            {
                for (int i = 0; i < read; i++)
                {
                    char ch = buffer[i];
                    output.Append(ch);
                    if (ch is '\n' or '\r') Flush();
                    else line.Append(ch);
                }
            }

            Flush();
        }
    }
}
