using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("WinUtil Türkçe")]
[assembly: AssemblyDescription("Windows Optimizasyon ve Uygulama Kurulum Aracı (ChrisTitusTech esinlenmesi)")]
[assembly: AssemblyCompany("Erol Dizdar")]
[assembly: AssemblyProduct("WinUtil Türkçe")]

namespace WinUtilTR
{
    internal static class Program
    {
        private const string ResourceName = "winutil.ps1.gz";

        [STAThread]
        private static int Main(string[] args)
        {
            string tempScriptPath = null;
            string tempConfigPath = null;
            try
            {
                bool showConsole = false;
                var forwardedArgs = new List<string>();

                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i];
                    if (string.Equals(arg, "-Console", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "--console", StringComparison.OrdinalIgnoreCase))
                    {
                        showConsole = true;
                        continue;
                    }

                    if (string.Equals(arg, "-Preset", StringComparison.OrdinalIgnoreCase))
                    {
                        showConsole = true;
                        forwardedArgs.Add(arg);
                        continue;
                    }

                    if (string.Equals(arg, "-Config", StringComparison.OrdinalIgnoreCase))
                    {
                        showConsole = true;
                        forwardedArgs.Add(arg);
                        if (i + 1 < args.Length)
                        {
                            string cfgArg = args[++i];
                            // If config sits on a mapped network/VM drive (e.g. Z:\), stage a local copy in %TEMP%
                            // so the elevated PowerShell process can always read it.
                            if (!string.IsNullOrEmpty(cfgArg) && File.Exists(cfgArg) && !IsLocalFixedPath(cfgArg))
                            {
                                tempConfigPath = Path.Combine(
                                    Path.GetTempPath(),
                                    "winutil-cfg-" + Guid.NewGuid().ToString("N") + ".json"
                                );
                                File.Copy(cfgArg, tempConfigPath, true);
                                forwardedArgs.Add(tempConfigPath);
                            }
                            else
                            {
                                forwardedArgs.Add(cfgArg);
                            }
                        }
                        continue;
                    }

                    forwardedArgs.Add(arg);
                }

                // Always extract the embedded script to local %TEMP% BEFORE UAC elevation so running
                // WinUtil-TR.exe from mapped network drives or VirtualBox/VMware shared folders (e.g. Z:\)
                // never fails with "Belirtilen yol yok" when Windows splits the elevated UAC token.
                tempScriptPath = ExtractEmbeddedScript();

                string powershellExe = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    @"WindowsPowerShell\v1.0\powershell.exe"
                );
                if (!File.Exists(powershellExe))
                {
                    powershellExe = "powershell.exe";
                }

                var argBuilder = new StringBuilder();
                argBuilder.Append("-NoProfile -ExecutionPolicy Bypass -File ");
                argBuilder.Append(QuoteArgument(tempScriptPath));

                foreach (string a in forwardedArgs)
                {
                    argBuilder.Append(' ');
                    argBuilder.Append(QuoteArgument(a));
                }

                var psi = new ProcessStartInfo
                {
                    FileName = powershellExe,
                    Arguments = argBuilder.ToString(),
                    UseShellExecute = true,
                    WindowStyle = showConsole ? ProcessWindowStyle.Normal : ProcessWindowStyle.Hidden,
                    WorkingDirectory = GetSafeWorkingDirectory()
                };

                if (!IsAdministrator())
                {
                    psi.Verb = "runas";
                }

                using (Process proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        MessageBox.Show(
                            "PowerShell başlatılamadı.",
                            "WinUtil Türkçe",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error
                        );
                        return 1;
                    }

                    proc.WaitForExit();
                    try
                    {
                        return proc.ExitCode;
                    }
                    catch
                    {
                        return 0;
                    }
                }
            }
            catch (Win32Exception wex)
            {
                // 1223 = ERROR_CANCELLED (user declined the UAC elevation prompt)
                if (wex.NativeErrorCode == 1223)
                {
                    return 1223;
                }

                MessageBox.Show(
                    "WinUtil Türkçe başlatılırken bir hata oluştu:\n\n" + wex.Message,
                    "WinUtil Türkçe - Hata",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return 1;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "WinUtil Türkçe başlatılırken bir hata oluştu:\n\n" + ex.Message,
                    "WinUtil Türkçe - Hata",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return 1;
            }
            finally
            {
                TryDeleteTempFile(tempScriptPath);
                TryDeleteTempFile(tempConfigPath);
            }
        }

        private static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool IsLocalFixedPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || path.StartsWith(@"\\", StringComparison.Ordinal))
                {
                    return false;
                }
                string full = Path.GetFullPath(path);
                string root = Path.GetPathRoot(full);
                if (string.IsNullOrEmpty(root))
                {
                    return false;
                }
                var di = new DriveInfo(root);
                return di.DriveType == DriveType.Fixed || di.DriveType == DriveType.Removable;
            }
            catch
            {
                return false;
            }
        }

        private static string GetSafeWorkingDirectory()
        {
            try
            {
                string cwd = Environment.CurrentDirectory;
                if (IsLocalFixedPath(cwd) && Directory.Exists(cwd))
                {
                    return cwd;
                }
            }
            catch { }
            return Path.GetTempPath();
        }

        private static void TryDeleteTempFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // WinUtil's Remove-WinUtilTempScript also cleans winutil-*.ps1 in %TEMP%
            }
        }

        private static string ExtractEmbeddedScript()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resourceStream = asm.GetManifestResourceStream(ResourceName))
            {
                if (resourceStream == null)
                {
                    throw new InvalidOperationException("Gömülü WinUtil betiği (" + ResourceName + ") bulunamadı.");
                }

                string tempFile = Path.Combine(
                    Path.GetTempPath(),
                    "winutil-" + Guid.NewGuid().ToString("N") + ".ps1"
                );

                using (var gzip = new GZipStream(resourceStream, CompressionMode.Decompress))
                using (var output = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    // Prepend UTF-8 BOM so Windows PowerShell 5.1 reads Turkish characters accurately with -File
                    byte[] utf8Bom = new byte[] { 0xEF, 0xBB, 0xBF };
                    output.Write(utf8Bom, 0, utf8Bom.Length);
                    gzip.CopyTo(output);
                }

                return tempFile;
            }
        }

        private static string QuoteArgument(string arg)
        {
            if (string.IsNullOrEmpty(arg))
            {
                return "\"\"";
            }

            bool needsQuotes = false;
            for (int i = 0; i < arg.Length; i++)
            {
                if (char.IsWhiteSpace(arg[i]) || arg[i] == '"')
                {
                    needsQuotes = true;
                    break;
                }
            }

            if (!needsQuotes)
            {
                return arg;
            }

            var sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\')
                {
                    backslashes++;
                }
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0)
                    {
                        sb.Append('\\', backslashes);
                        backslashes = 0;
                    }
                    sb.Append(c);
                }
            }
            if (backslashes > 0)
            {
                sb.Append('\\', backslashes * 2);
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
