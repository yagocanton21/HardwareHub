using System.IO;

namespace HardwareHub.Services
{
    /// <summary>
    /// Pastas temporárias para arquivos que serão executados com privilégio de administrador.
    /// Ficam em Program Files, onde processos sem elevação não conseguem trocar o conteúdo
    /// entre o download e a execução (o que seria possível em %TEMP%).
    /// </summary>
    internal static class SecureStaging
    {
        private static string DefaultRoot => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HardwareHub", "Staging");

        /// <summary>
        /// Cria uma pasta nova e exclusiva. Lança exceção se o processo não tiver elevação:
        /// não existe alternativa em pasta gravável pelo usuário.
        /// </summary>
        public static string CreateDirectory()
        {
            string root = DefaultRoot;
            Directory.CreateDirectory(root);
            RemoveStaleDirectories(root);

            string path = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        public static void TryDelete(string? path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try { Directory.Delete(path, recursive: true); } catch (Exception swallowed) { AppLog.Swallowed(swallowed); }
        }

        private static void RemoveStaleDirectories(string root)
        {
            try
            {
                foreach (string dir in Directory.GetDirectories(root))
                {
                    if (Directory.GetCreationTimeUtc(dir) < DateTime.UtcNow.AddDays(-1))
                        TryDelete(dir);
                }
            }
            catch (Exception swallowed) { AppLog.Swallowed(swallowed); }
        }
    }
}
