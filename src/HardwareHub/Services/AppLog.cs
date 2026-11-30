using System.Collections.Concurrent;
using System.IO;
using System.Runtime.CompilerServices;

namespace HardwareHub.Services
{
    /// <summary>
    /// Log persistente do aplicativo em %LocalAppData%\HardwareHub\Logs, um arquivo por dia.
    /// </summary>
    public static class AppLog
    {
        private const int RetentionDays = 30;
        private static readonly object Gate = new();
        private static readonly ConcurrentDictionary<string, byte> ReportedSites = new();

        public static string DirectoryPath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HardwareHub",
            "Logs");

        public static string CurrentFilePath => Path.Combine(DirectoryPath, $"app-{DateTime.Now:yyyy-MM-dd}.log");

        public static void Info(string message) => Write("INFO", message);

        public static void Error(string context, Exception? exception) =>
            Write("ERRO", $"{context}: {exception}");

        /// <summary>
        /// Registra uma exceção tolerada. Cada combinação de local e tipo é gravada uma única vez
        /// por execução, para que leituras periódicas não encham o disco.
        /// </summary>
        public static void Swallowed(
            Exception exception,
            [CallerFilePath] string file = "",
            [CallerLineNumber] int line = 0)
        {
            string site = $"{Path.GetFileName(file)}:{line}";
            if (ReportedSites.TryAdd($"{site}|{exception.GetType().FullName}", 0))
            {
                Write("AVISO", $"{site} {exception.GetType().Name}: {exception.Message}");
            }
        }

        /// <summary>
        /// Apaga os arquivos de log do aplicativo com mais de 30 dias.
        /// </summary>
        public static void PruneOldFiles()
        {
            try
            {
                if (!Directory.Exists(DirectoryPath)) return;
                DateTime limit = DateTime.Now.AddDays(-RetentionDays);
                foreach (string file in Directory.EnumerateFiles(DirectoryPath, "app-*.log"))
                {
                    if (File.GetLastWriteTime(file) < limit) File.Delete(file);
                }
            }
            catch (Exception ex)
            {
                Swallowed(ex);
            }
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(DirectoryPath);
                    File.AppendAllText(CurrentFilePath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}");
                }
            }
            catch
            {
                // O próprio log não tem onde registrar a falha e não pode derrubar o aplicativo.
            }
        }
    }
}
