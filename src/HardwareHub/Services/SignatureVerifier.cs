using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace HardwareHub.Services
{
    /// <summary>
    /// Confere a assinatura Authenticode de um instalador antes de executá-lo.
    /// </summary>
    internal static class SignatureVerifier
    {
        /// <summary>
        /// Verdadeiro somente se a assinatura for válida e a organização do certificado
        /// for exatamente a esperada. Qualquer falha na verificação retorna falso.
        /// </summary>
        public static async Task<bool> IsSignedByAsync(string filePath, string organization)
        {
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                };
                psi.ArgumentList.Add("-NoProfile");
                psi.ArgumentList.Add("-NonInteractive");
                psi.ArgumentList.Add("-Command");
                psi.ArgumentList.Add("$s = Get-AuthenticodeSignature -LiteralPath $env:HH_SIGNED_FILE; if ($s.Status -ne 'Valid') { exit 2 }; $s.SignerCertificate.Subject");
                // O caminho vai por variável de ambiente para não ser interpretado como código.
                psi.Environment["HH_SIGNED_FILE"] = filePath;
                // Um PSModulePath herdado do PowerShell 7 impede o 5.1 de carregar seus módulos.
                psi.Environment.Remove("PSModulePath");

                using var proc = Process.Start(psi);
                if (proc == null) return false;

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                try
                {
                    string subject = await proc.StandardOutput.ReadToEndAsync(cts.Token);
                    await proc.WaitForExitAsync(cts.Token);
                    return proc.ExitCode == 0 && SubjectHasOrganization(subject, organization);
                }
                catch (OperationCanceledException)
                {
                    try { proc.Kill(entireProcessTree: true); } catch (Exception swallowed) { AppLog.Swallowed(swallowed); }
                    return false;
                }
            }
            catch
            {
                return false;
            }
        }

        internal static bool SubjectHasOrganization(string subject, string organization)
        {
            return Regex.IsMatch(
                subject.Trim(),
                $@"(^|, )O=""?{Regex.Escape(organization)}""?(,|$)",
                RegexOptions.IgnoreCase);
        }
    }
}
