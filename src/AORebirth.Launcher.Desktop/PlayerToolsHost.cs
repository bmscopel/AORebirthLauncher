using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using AORebirth.Launcher.Core.Config;
using AORebirth.Launcher.Core.Performance;

namespace AORebirth.Launcher.Desktop
{
    static class PlayerToolsHost
    {
        public static string ManifestBesideExe()
        {
            var exe = Environment.ProcessPath;
            var directory = string.IsNullOrEmpty(exe) ? AppContext.BaseDirectory : Path.GetDirectoryName(exe);
            if (string.IsNullOrEmpty(directory))
                directory = ".";
            return Path.Combine(directory, "aor-manifest.json");
        }

        public static async Task<string> LoadManifestTextAsync(string url)
        {
            if (!string.IsNullOrWhiteSpace(url))
            {
                using (var http = new HttpClient())
                {
                    http.Timeout = TimeSpan.FromSeconds(30);
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("AORebirthLauncher/1.0");
                    return await http.GetStringAsync(url.Trim());
                }
            }

            var local = ManifestBesideExe();
            if (!File.Exists(local))
                throw new FileNotFoundException("No manifest URL is set and aor-manifest.json was not found next to the launcher.");
            return File.ReadAllText(local);
        }

        public static ManifestDiff Verify(string clientDirectory, ClientManifest manifest, Action<string> progress)
        {
            var actual = new Dictionary<string, ManifestEntry>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(clientDirectory) && Directory.Exists(clientDirectory))
            {
                var files = Directory.GetFiles(clientDirectory, "*", SearchOption.AllDirectories);
                for (var i = 0; i < files.Length; i++)
                {
                    var relative = files[i].Substring(clientDirectory.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    relative = ClientManifest.NormalizeRelative(relative);
                    if (ClientFileFilter.IsExcluded(relative))
                        continue;
                    if (progress != null && i % 25 == 0)
                        progress("Checking " + relative);
                    var bytes = File.ReadAllBytes(files[i]);
                    actual[relative] = new ManifestEntry
                    {
                        Path = relative,
                        Size = bytes.LongLength,
                        Sha256 = Sha256Hex.Compute(bytes)
                    };
                }
            }

            return ManifestDiff.Compare(manifest, actual);
        }

        public static async Task<string> RepairAsync(string clientDirectory, ClientManifest manifest, ManifestDiff diff)
        {
            if (manifest == null || string.IsNullOrWhiteSpace(manifest.BaseUrl))
                return "Repair skipped. The manifest has no base URL.";
            var bad = new List<string>();
            if (diff != null)
            {
                bad.AddRange(diff.Missing);
                bad.AddRange(diff.Modified);
            }

            var repaired = 0;
            var backup = Path.Combine(clientDirectory, "Backups", "Repair");
            using (var http = new HttpClient())
            {
                http.Timeout = TimeSpan.FromMinutes(10);
                http.DefaultRequestHeaders.UserAgent.ParseAdd("AORebirthLauncher/1.0");
                for (var i = 0; i < bad.Count; i++)
                {
                    ManifestEntry entry = null;
                    for (var j = 0; j < manifest.Files.Count; j++)
                    {
                        if (string.Equals(ClientManifest.NormalizeRelative(manifest.Files[j].Path), bad[i], StringComparison.OrdinalIgnoreCase))
                        {
                            entry = manifest.Files[j];
                            break;
                        }
                    }

                    if (entry == null)
                        continue;
                    var url = manifest.BaseUrl.TrimEnd('/') + "/" + entry.Path.Replace('\\', '/');
                    var bytes = await DownloadAsync(http, url, Path.Combine(clientDirectory, entry.Path) + ".partial");
                    AtomicRepair.Commit(Path.Combine(clientDirectory, entry.Path.Replace('/', Path.DirectorySeparatorChar)), bytes, entry.Sha256, backup);
                    repaired++;
                }
            }

            return "Repaired " + repaired + " file" + (repaired == 1 ? "" : "s") + ".";
        }

        public static string Generate(string clientDirectory)
        {
            var manifest = new ClientManifest();
            manifest.Version = "local";
            manifest.BaseUrl = "";
            manifest.Files = new List<ManifestEntry>();
            var files = Directory.GetFiles(clientDirectory, "*", SearchOption.AllDirectories);
            for (var i = 0; i < files.Length; i++)
            {
                var relative = ClientManifest.NormalizeRelative(files[i].Substring(clientDirectory.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (ClientFileFilter.IsExcluded(relative))
                    continue;
                var bytes = File.ReadAllBytes(files[i]);
                manifest.Files.Add(new ManifestEntry
                {
                    Path = relative,
                    Size = bytes.LongLength,
                    Sha256 = Sha256Hex.Compute(bytes)
                });
            }

            manifest.Files.Sort(delegate (ManifestEntry left, ManifestEntry right)
            {
                return string.Compare(left.Path, right.Path, StringComparison.OrdinalIgnoreCase);
            });
            var path = ManifestBesideExe();
            File.WriteAllText(path, manifest.ToJson());
            return path;
        }

        public static string BackupTree(string clientDirectory, string accountDirectory, int keep)
        {
            var backups = Path.Combine(clientDirectory, "Backups");
            var clientPrefs = Path.Combine(clientDirectory, "Prefs");
            var zip = SettingsArchive.Create(
                Directory.Exists(clientPrefs) ? clientPrefs : "",
                Directory.Exists(accountDirectory) ? accountDirectory : "",
                backups,
                DateTime.Now);
            SettingsArchive.Prune(backups, keep < 1 ? 10 : keep);
            return zip;
        }

        public static string CreateCrashReport(string clientDirectory, string prefsXml, string launcherLog, int exitCode)
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(desktop))
                desktop = Path.GetTempPath();
            var folder = Path.Combine(desktop, "AORebirthCrash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "launcher-log.txt"), launcherLog ?? "");
            File.WriteAllText(Path.Combine(folder, "exit-code.txt"), "0x" + unchecked((uint)exitCode).ToString("X8"));
            CopyIfExists(Path.Combine(clientDirectory ?? "", "AnarchyOnline_d3d9.log"), Path.Combine(folder, "AnarchyOnline_d3d9.log"));
            CopyIfExists(Path.Combine(clientDirectory ?? "", "dxvk.conf"), Path.Combine(folder, "dxvk.conf"));
            File.WriteAllText(Path.Combine(folder, "Prefs.xml"), CrashReportText.RedactPrefs(prefsXml ?? ""));
            File.WriteAllText(Path.Combine(folder, "system.txt"), SystemSummary());
            File.WriteAllText(Path.Combine(folder, "events.txt"), RecentEvents());
            var zip = folder + ".zip";
            if (File.Exists(zip))
                File.Delete(zip);
            ZipFile.CreateFromDirectory(folder, zip);
            Process.Start(new ProcessStartInfo(desktop) { UseShellExecute = true });
            return zip;
        }

        public static void TryPresence(bool enabled, string appId, string dimension)
        {
            if (!DiscordPresence.ShouldConnect(enabled, appId))
                return;
            var started = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Task.Run(delegate
            {
                try
                {
                    ConnectPresence(appId.Trim(), dimension, started);
                }
                catch (Exception)
                {
                }
            });
        }

        private static void ConnectPresence(string appId, string dimension, long started)
        {
            for (var i = 0; i < 10; i++)
            {
                try
                {
                    using (var pipe = new NamedPipeClientStream(".", "discord-ipc-" + i.ToString(), PipeDirection.InOut))
                    {
                        pipe.Connect(800);
                        WriteFrame(pipe, 0, DiscordPresence.HandshakeJson(appId));
                        WriteFrame(pipe, 1, DiscordPresence.ActivityJson(dimension, started, Process.GetCurrentProcess().Id));
                        return;
                    }
                }
                catch (TimeoutException)
                {
                }
                catch (IOException)
                {
                }
            }
        }

        private static void WriteFrame(Stream stream, int opcode, string json)
        {
            var frame = DiscordPresence.Frame(opcode, json);
            stream.Write(frame, 0, frame.Length);
            stream.Flush();
        }

        private static async Task<byte[]> DownloadAsync(HttpClient http, string url, string partialPath)
        {
            long have = 0;
            if (File.Exists(partialPath))
                have = new FileInfo(partialPath).Length;
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (have > 0)
                request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(have, null);
            using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                var mode = response.StatusCode == System.Net.HttpStatusCode.PartialContent ? FileMode.Append : FileMode.Create;
                if (mode == FileMode.Create)
                    have = 0;
                using (var network = await response.Content.ReadAsStreamAsync())
                using (var file = new FileStream(partialPath, mode, FileAccess.Write, FileShare.None))
                {
                    if (mode == FileMode.Append)
                        file.Seek(0, SeekOrigin.End);
                    await network.CopyToAsync(file);
                }
            }

            var bytes = File.ReadAllBytes(partialPath);
            File.Delete(partialPath);
            return bytes;
        }

        private static void CopyIfExists(string source, string destination)
        {
            if (File.Exists(source))
                File.Copy(source, destination, true);
        }

        private static string SystemSummary()
        {
            var builder = new StringBuilder();
            builder.Append("OS: ").Append(Environment.OSVersion).Append('\n');
            builder.Append("64-bit OS: ").Append(Environment.Is64BitOperatingSystem).Append('\n');
            builder.Append("Processors: ").Append(Environment.ProcessorCount).Append('\n');
            try
            {
                builder.Append("GPU: ").Append(WindowsOptimize.GpuTip()).Append('\n');
            }
            catch (Exception)
            {
                builder.Append("GPU: unavailable\n");
            }

            return builder.ToString();
        }

        private static string RecentEvents()
        {
            try
            {
                var log = new EventLog("Application");
                var builder = new StringBuilder();
                var count = 0;
                for (var i = log.Entries.Count - 1; i >= 0 && count < 30; i--)
                {
                    var entry = log.Entries[i];
                    if (entry.TimeGenerated < DateTime.Now.AddHours(-1))
                        break;
                    var text = entry.Message ?? "";
                    if (text.IndexOf("AnarchyOnline", StringComparison.OrdinalIgnoreCase) < 0
                        && (entry.Source ?? "").IndexOf("Application Error", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    builder.Append(entry.TimeGenerated.ToString("u")).Append(" ").Append(entry.Source).Append('\n');
                    builder.Append(text).Append("\n\n");
                    count++;
                }

                return builder.Length == 0 ? "No matching Application log entries in the last hour." : builder.ToString();
            }
            catch (Exception ex)
            {
                return "Event log unavailable. " + ex.Message;
            }
        }
    }
}
