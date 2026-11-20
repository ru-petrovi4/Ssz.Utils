using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Runtime.InteropServices;
using System.Text;

namespace Ssz.Packaging.Targets.Astra
{
    /// <summary>
    /// Signs executable files (ELF, PE, .NET assemblies) for Astra Linux SE (closed software environment, digsig).
    /// Signing tools (bsign, bsign-integrator) exist only on Astra Linux, so the files are signed on a remote
    /// Astra Linux machine via ssh/scp: <see cref="SourceDir"/> is packed into a .tar.gz, signed on the remote machine
    /// and extracted into <see cref="DestinationDir"/>. <see cref="SourceDir"/> is not modified.
    /// The secret key and its password never leave the signing machine.
    /// Requirements: ssh and scp in PATH, key-based (non-interactive) ssh access to <see cref="SshHost"/>,
    /// bsign-integrator installed on <see cref="SshHost"/>.
    /// </summary>
    public class AstraSignTask : Task
    {
        private const string ScriptResourceName = "Ssz.Packaging.Targets.Astra.astra_sign.sh";

        public AstraSignTask()
        {
        }

        public AstraSignTask(ResourceManager taskResources)
            : base(taskResources)
        {
        }

        /// <summary>
        /// Gets or sets the local directory with files to sign. Is not modified.
        /// </summary>
        [Required]
        public string SourceDir { get; set; }

        /// <summary>
        /// Gets or sets the local directory for signed files. Is deleted and recreated.
        /// </summary>
        [Required]
        public string DestinationDir { get; set; }

        /// <summary>
        /// Gets or sets the ssh host (or alias from ~/.ssh/config) of the Astra Linux signing machine, e.g. "user@astra".
        /// </summary>
        [Required]
        public string SshHost { get; set; }

        /// <summary>
        /// Gets or sets the path to the exported GPG secret key file on the signing machine.
        /// </summary>
        [Required]
        public string SecretKeyFile { get; set; }

        /// <summary>
        /// Gets or sets the path to the file with the secret key password on the signing machine.
        /// </summary>
        [Required]
        public string PasswordFile { get; set; }

        /// <summary>
        /// Gets or sets space-separated paths (on the signing machine) to public keys which are imported
        /// before the secret key, e.g. "/etc/digsig/primary_key_2018.gpg /etc/digsig/partners_rbt_root_key_2018.gpg".
        /// </summary>
        public string RootKeyFiles { get; set; }

        public override bool Execute()
        {
            this.Log.LogMessage(
                MessageImportance.High,
                "Signing files for Astra Linux in '{0}' on '{1}'",
                this.SourceDir,
                this.SshHost);

            if (!Directory.Exists(this.SourceDir))
            {
                this.Log.LogError("Directory not found: '{0}'", this.SourceDir);
                return false;
            }

            if (Directory.Exists(this.DestinationDir))
            {
                Directory.Delete(this.DestinationDir, true);
            }

            Directory.CreateDirectory(this.DestinationDir);

            if (!Directory.EnumerateFiles(this.SourceDir, "*", SearchOption.AllDirectories).Any())
            {
                this.Log.LogMessage(MessageImportance.High, "No files in '{0}', nothing to sign.", this.SourceDir);
                return true;
            }

            string localTempDir = Path.Combine(Path.GetTempPath(), "AstraSign_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(localTempDir);
            string remoteDir = null;

            try
            {
                string localInArchive = Path.Combine(localTempDir, "in.tar.gz");
                string localOutArchive = Path.Combine(localTempDir, "out.tar.gz");
                string localScript = Path.Combine(localTempDir, "astra_sign.sh");

                File.WriteAllText(localScript, GetScript(), new UTF8Encoding(false));

                if (!this.Run(GetTarPath(), new[] { "-czf", localInArchive, "-C", this.SourceDir, "." }))
                {
                    return false;
                }

                remoteDir = this.RunSshAndGetOutput("mktemp -d -t astra-sign-XXXXXX");
                if (string.IsNullOrEmpty(remoteDir))
                {
                    this.Log.LogError("Cannot create temporary directory on '{0}'.", this.SshHost);
                    return false;
                }

                if (!this.Run("scp", new[] { "-q", "-o", "BatchMode=yes", localInArchive, localScript, this.SshHost + ":" + remoteDir + "/" }))
                {
                    return false;
                }

                string command = "bash " + string.Join(" ", new[]
                {
                    remoteDir + "/astra_sign.sh",
                    remoteDir + "/in.tar.gz",
                    remoteDir + "/out.tar.gz",
                    this.SecretKeyFile,
                    this.PasswordFile,
                    this.RootKeyFiles ?? string.Empty,
                }.Select(BashQuote));

                if (!this.Run("ssh", new[] { "-o", "BatchMode=yes", this.SshHost, command }))
                {
                    this.Log.LogError("Signing on '{0}' failed, see messages above.", this.SshHost);
                    return false;
                }

                if (!this.Run("scp", new[] { "-q", "-o", "BatchMode=yes", this.SshHost + ":" + remoteDir + "/out.tar.gz", localOutArchive }))
                {
                    return false;
                }

                if (!this.Run(GetTarPath(), new[] { "-xzf", localOutArchive, "-C", this.DestinationDir }))
                {
                    return false;
                }
            }
            finally
            {
                if (!string.IsNullOrEmpty(remoteDir) && remoteDir.StartsWith("/tmp/", StringComparison.Ordinal))
                {
                    this.Run("ssh", new[] { "-o", "BatchMode=yes", this.SshHost, "rm -rf " + BashQuote(remoteDir) });
                }

                try
                {
                    Directory.Delete(localTempDir, true);
                }
                catch
                {
                }
            }

            this.Log.LogMessage(
                MessageImportance.High,
                "Signed files for Astra Linux are in '{0}'",
                this.DestinationDir);

            return true;
        }

        private static string GetScript()
        {
            using (var stream = typeof(AstraSignTask).GetTypeInfo().Assembly.GetManifestResourceStream(ScriptResourceName))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                // The script is executed by bash, Windows line endings (e.g. after git checkout) break it.
                return reader.ReadToEnd().Replace("\r\n", "\n");
            }
        }

        /// <summary>
        /// On Windows 'tar' from PATH may be GNU tar from Git, which treats 'C:\...' as a remote host,
        /// so bsdtar from System32 is used.
        /// </summary>
        private static string GetTarPath()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                string systemTar = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tar.exe");
                if (File.Exists(systemTar))
                {
                    return systemTar;
                }
            }

            return "tar";
        }

        private static string BashQuote(string value)
        {
            return "'" + value.Replace("'", "'\\''") + "'";
        }

        /// <summary>
        /// Quotes an argument for CreateProcess command line (ProcessStartInfo.ArgumentList is not available in netstandard2.0).
        /// </summary>
        private static string QuoteArgument(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
            {
                return arg;
            }

            var sb = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }

                if (c == '"')
                {
                    sb.Append('\\', (backslashes * 2) + 1);
                }
                else
                {
                    sb.Append('\\', backslashes);
                }

                backslashes = 0;
                sb.Append(c);
            }

            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private string RunSshAndGetOutput(string command)
        {
            var output = new List<string>();
            if (!this.Run("ssh", new[] { "-o", "BatchMode=yes", this.SshHost, command }, output))
            {
                return null;
            }

            return output.LastOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim();
        }

        private bool Run(string fileName, IEnumerable<string> arguments, List<string> stdout = null)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = string.Join(" ", arguments.Select(QuoteArgument)),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            using (var process = new Process { StartInfo = startInfo })
            {
                process.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null)
                    {
                        return;
                    }

                    if (stdout != null)
                    {
                        lock (stdout)
                        {
                            stdout.Add(e.Data);
                        }
                    }
                    else
                    {
                        this.Log.LogMessage(MessageImportance.Normal, "{0}", e.Data);
                    }
                };
                process.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        this.Log.LogMessage(MessageImportance.Normal, "{0}", e.Data);
                    }
                };

                try
                {
                    process.Start();
                }
                catch (Exception ex)
                {
                    this.Log.LogError("Cannot start '{0}': {1}", fileName, ex.Message);
                    return false;
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    this.Log.LogError("'{0}' exited with code {1}.", fileName, process.ExitCode);
                    return false;
                }

                return true;
            }
        }
    }
}
