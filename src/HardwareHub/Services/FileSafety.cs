using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace HardwareHub.Services
{
    /// <summary>Verificações compartilhadas pelas funções que apagam arquivos.</summary>
    internal static class FileSafety
    {
        /// <summary>
        /// Verdadeiro se o caminho, ou qualquer pasta acima dele, for um atalho de pasta
        /// (junção ou link simbólico). Na dúvida (sem acesso aos atributos), também é verdadeiro.
        /// </summary>
        public static bool CrossesReparsePoint(string path)
        {
            try
            {
                string? current = Path.GetFullPath(path).TrimEnd('\\');
                string root = (Path.GetPathRoot(current) ?? "").TrimEnd('\\');

                while (!string.IsNullOrEmpty(current) && !current.TrimEnd('\\').Equals(root, StringComparison.OrdinalIgnoreCase))
                {
                    if ((Directory.Exists(current) || File.Exists(current)) &&
                        File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                    {
                        return true;
                    }
                    current = Path.GetDirectoryName(current);
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ByHandleFileInformation
        {
            public uint FileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
            public uint VolumeSerialNumber;
            public uint FileSizeHigh;
            public uint FileSizeLow;
            public uint NumberOfLinks;
            public uint FileIndexHigh;
            public uint FileIndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation info);

        /// <summary>Verdadeiro se os dois caminhos levam ao mesmo arquivo no disco.</summary>
        public static bool IsSameFile(string first, string second)
        {
            if (Path.GetFullPath(first).Equals(Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase))
                return true;

            var a = ReadIdentity(first);
            var b = ReadIdentity(second);
            return a != null && b != null && a == b;
        }

        private static (uint Volume, ulong Index)? ReadIdentity(string path)
        {
            try
            {
                using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (!GetFileInformationByHandle(handle, out var info)) return null;
                ulong index = ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow;
                return index == 0 ? null : (info.VolumeSerialNumber, index);
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>Envio para a Lixeira.</summary>
    internal static class RecycleBin
    {
        private const uint FoDelete = 3;
        private const ushort FofSilent = 0x0004;
        private const ushort FofNoConfirmation = 0x0010;
        private const ushort FofAllowUndo = 0x0040;
        private const ushort FofNoErrorUi = 0x0400;
        private const ushort FofWantNukeWarning = 0x4000;

        // Se o item não couber ou a unidade não tiver Lixeira, o Windows pergunta antes de apagar de vez.
        internal const ushort Flags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi | FofWantNukeWarning;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShFileOpStruct
        {
            public nint hwnd;
            public uint wFunc;
            public string pFrom;
            public string? pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fAnyOperationsAborted;
            public nint hNameMappings;
            public string? lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperationW(ref ShFileOpStruct operation);

        /// <summary>O chamador confere depois se o item ainda existe.</summary>
        public static void Delete(string path)
        {
            var operation = new ShFileOpStruct
            {
                wFunc = FoDelete,
                pFrom = path + "\0\0",
                fFlags = Flags
            };
            SHFileOperationW(ref operation);
        }
    }
}
