using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using AORebirth.Launcher.Core.Config;

namespace AORebirth.Launcher.Core.Performance
{
    public sealed class ManifestEntry
    {
        public string Path { get; set; }
        public long Size { get; set; }
        public string Sha256 { get; set; }
    }

    public sealed class ClientManifest
    {
        public string Version { get; set; }
        public string BaseUrl { get; set; }
        public List<ManifestEntry> Files { get; set; }

        public static ClientManifest Parse(string json)
        {
            var manifest = new ClientManifest();
            manifest.Version = ReadString(json, "version");
            manifest.BaseUrl = ReadString(json, "baseUrl");
            manifest.Files = new List<ManifestEntry>();
            if (string.IsNullOrEmpty(json))
                return manifest;
            var index = 0;
            while (index < json.Length)
            {
                var pathKey = json.IndexOf("\"path\"", index, StringComparison.Ordinal);
                if (pathKey < 0)
                    break;
                var path = ReadStringAt(json, pathKey);
                var sizeKey = json.IndexOf("\"size\"", pathKey, StringComparison.Ordinal);
                var hashKey = json.IndexOf("\"sha256\"", pathKey, StringComparison.Ordinal);
                if (sizeKey < 0 || hashKey < 0)
                    break;
                long size;
                long.TryParse(ReadRawAt(json, sizeKey), NumberStyles.Integer, CultureInfo.InvariantCulture, out size);
                manifest.Files.Add(new ManifestEntry
                {
                    Path = NormalizeRelative(path),
                    Size = size,
                    Sha256 = (ReadStringAt(json, hashKey) ?? "").ToLowerInvariant()
                });
                index = Math.Max(sizeKey, hashKey) + 6;
            }

            return manifest;
        }

        public string ToJson()
        {
            var builder = new StringBuilder();
            builder.Append("{\n  \"version\": \"");
            builder.Append(Escape(Version));
            builder.Append("\",\n  \"baseUrl\": \"");
            builder.Append(Escape(BaseUrl));
            builder.Append("\",\n  \"files\": [\n");
            var files = Files ?? new List<ManifestEntry>();
            for (var i = 0; i < files.Count; i++)
            {
                var file = files[i];
                builder.Append("    {\"path\": \"");
                builder.Append(Escape(file.Path));
                builder.Append("\", \"size\": ");
                builder.Append(file.Size.ToString(CultureInfo.InvariantCulture));
                builder.Append(", \"sha256\": \"");
                builder.Append(Escape(file.Sha256));
                builder.Append("\"}");
                if (i + 1 < files.Count)
                    builder.Append(',');
                builder.Append('\n');
            }

            builder.Append("  ]\n}\n");
            return builder.ToString();
        }

        private static string ReadString(string json, string key)
        {
            if (string.IsNullOrEmpty(json))
                return "";
            var at = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            return at < 0 ? "" : ReadStringAt(json, at);
        }

        private static string ReadStringAt(string json, int keyAt)
        {
            var colon = json.IndexOf(':', keyAt);
            if (colon < 0)
                return "";
            var quote = json.IndexOf('"', colon + 1);
            if (quote < 0)
                return "";
            var end = json.IndexOf('"', quote + 1);
            if (end < 0)
                return "";
            return json.Substring(quote + 1, end - quote - 1);
        }

        private static string ReadRawAt(string json, int keyAt)
        {
            var colon = json.IndexOf(':', keyAt);
            if (colon < 0)
                return "";
            var start = colon + 1;
            while (start < json.Length && char.IsWhiteSpace(json[start]))
                start++;
            var end = start;
            while (end < json.Length && "0123456789".IndexOf(json[end]) >= 0)
                end++;
            return json.Substring(start, end - start);
        }

        private static string Escape(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        public static string NormalizeRelative(string path)
        {
            return (path ?? "").Replace('\\', '/').Trim().TrimStart('/');
        }
    }

    public static class ClientFileFilter
    {
        public static bool IsExcluded(string relativePath)
        {
            var path = ClientManifest.NormalizeRelative(relativePath);
            var name = path;
            var slash = path.LastIndexOf('/');
            if (slash >= 0)
                name = path.Substring(slash + 1);
            if (path.StartsWith("Prefs/", StringComparison.OrdinalIgnoreCase) || string.Equals(path, "Prefs", StringComparison.OrdinalIgnoreCase))
                return true;
            if (path.StartsWith("logs/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("Screenshots/", StringComparison.OrdinalIgnoreCase))
                return true;
            if (path.StartsWith("reshade-shaders/", StringComparison.OrdinalIgnoreCase))
                return true;
            if (name.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(name, "d3d9.dll", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(name, "dxvk.conf", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(name, "dxgi.dll", StringComparison.OrdinalIgnoreCase))
                return true;
            if (name.StartsWith("ReShade", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(name, "AORebirthLauncher.exe", StringComparison.OrdinalIgnoreCase))
                return true;
            if (name.StartsWith("AnarchyPatcher", StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }
    }

    public sealed class ManifestDiff
    {
        public List<string> Missing = new List<string>();
        public List<string> Modified = new List<string>();
        public List<string> Extra = new List<string>();

        public static ManifestDiff Compare(ClientManifest manifest, IDictionary<string, ManifestEntry> actual)
        {
            var diff = new ManifestDiff();
            var expected = new Dictionary<string, ManifestEntry>(StringComparer.OrdinalIgnoreCase);
            var files = manifest == null || manifest.Files == null ? new List<ManifestEntry>() : manifest.Files;
            for (var i = 0; i < files.Count; i++)
            {
                var file = files[i];
                if (file == null || ClientFileFilter.IsExcluded(file.Path))
                    continue;
                expected[ClientManifest.NormalizeRelative(file.Path)] = file;
            }

            foreach (var pair in expected)
            {
                ManifestEntry have;
                if (actual == null || !TryGet(actual, pair.Key, out have))
                {
                    diff.Missing.Add(pair.Key);
                    continue;
                }

                if (have.Size != pair.Value.Size
                    || !string.Equals(have.Sha256 ?? "", pair.Value.Sha256 ?? "", StringComparison.OrdinalIgnoreCase))
                    diff.Modified.Add(pair.Key);
            }

            if (actual != null)
            {
                foreach (var pair in actual)
                {
                    var key = ClientManifest.NormalizeRelative(pair.Key);
                    if (ClientFileFilter.IsExcluded(key) || expected.ContainsKey(key))
                        continue;
                    diff.Extra.Add(key);
                }
            }

            diff.Missing.Sort(StringComparer.OrdinalIgnoreCase);
            diff.Modified.Sort(StringComparer.OrdinalIgnoreCase);
            diff.Extra.Sort(StringComparer.OrdinalIgnoreCase);
            return diff;
        }

        private static bool TryGet(IDictionary<string, ManifestEntry> actual, string key, out ManifestEntry entry)
        {
            if (actual.TryGetValue(key, out entry))
                return true;
            foreach (var pair in actual)
            {
                if (string.Equals(ClientManifest.NormalizeRelative(pair.Key), key, StringComparison.OrdinalIgnoreCase))
                {
                    entry = pair.Value;
                    return true;
                }
            }

            entry = null;
            return false;
        }
    }

    public static class AtomicRepair
    {
        public static void Commit(string destination, byte[] bytes, string expectedSha256, string backupDirectory)
        {
            if (string.IsNullOrWhiteSpace(destination))
                throw new ArgumentException("Destination is required.", "destination");
            if (bytes == null)
                throw new ArgumentNullException("bytes");
            var hash = Sha256Hex.Compute(bytes);
            if (!string.Equals(hash, (expectedSha256 ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Downloaded file hash does not match the manifest.");

            var directory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var temp = destination + ".download";
            File.WriteAllBytes(temp, bytes);
            var written = Sha256Hex.Compute(File.ReadAllBytes(temp));
            if (!string.Equals(written, hash, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(temp);
                throw new InvalidDataException("Temporary file hash does not match.");
            }

            if (File.Exists(destination))
            {
                if (!string.IsNullOrWhiteSpace(backupDirectory))
                {
                    Directory.CreateDirectory(backupDirectory);
                    var backup = Path.Combine(backupDirectory, Path.GetFileName(destination) + ".replaced");
                    File.Copy(destination, backup, true);
                }

                File.Replace(temp, destination, null);
                return;
            }

            File.Move(temp, destination);
        }
    }

    public static class SettingsArchive
    {
        public static string Create(string clientPrefs, string accountPrefs, string backupsDirectory, DateTime timestamp)
        {
            if (string.IsNullOrWhiteSpace(backupsDirectory))
                throw new ArgumentException("Backup folder is required.", "backupsDirectory");
            Directory.CreateDirectory(backupsDirectory);
            var zipPath = Path.Combine(backupsDirectory, "Prefs-" + timestamp.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".zip");
            if (File.Exists(zipPath))
                File.Delete(zipPath);
            using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                AddTree(archive, clientPrefs, "ClientPrefs");
                AddTree(archive, accountPrefs, "AccountPrefs");
            }

            return zipPath;
        }

        public static List<string> List(string backupsDirectory)
        {
            var found = new List<string>();
            if (string.IsNullOrWhiteSpace(backupsDirectory) || !Directory.Exists(backupsDirectory))
                return found;
            var files = Directory.GetFiles(backupsDirectory, "Prefs-*.zip");
            for (var i = 0; i < files.Length; i++)
                found.Add(files[i]);
            found.Sort(StringComparer.OrdinalIgnoreCase);
            found.Reverse();
            return found;
        }

        public static void Prune(string backupsDirectory, int keep)
        {
            if (keep < 1)
                keep = 1;
            var files = List(backupsDirectory);
            for (var i = keep; i < files.Count; i++)
                File.Delete(files[i]);
        }

        public static void Restore(string zipPath, string clientPrefs, string accountPrefs)
        {
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
                throw new FileNotFoundException("Backup was not found.", zipPath);
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                for (var i = 0; i < archive.Entries.Count; i++)
                {
                    var entry = archive.Entries[i];
                    if (string.IsNullOrEmpty(entry.Name))
                        continue;
                    string root;
                    string rest;
                    if (!SplitRoot(entry.FullName, out root, out rest))
                        continue;
                    var baseDir = string.Equals(root, "AccountPrefs", StringComparison.OrdinalIgnoreCase) ? accountPrefs : clientPrefs;
                    if (string.IsNullOrWhiteSpace(baseDir))
                        continue;
                    var target = Path.Combine(baseDir, rest.Replace('/', Path.DirectorySeparatorChar));
                    var folder = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(folder))
                        Directory.CreateDirectory(folder);
                    entry.ExtractToFile(target, true);
                }
            }
        }

        private static void AddTree(ZipArchive archive, string source, string root)
        {
            if (string.IsNullOrWhiteSpace(source) || !Directory.Exists(source))
                return;
            var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
            for (var i = 0; i < files.Length; i++)
            {
                var relative = files[i].Substring(source.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                archive.CreateEntryFromFile(files[i], root + "/" + relative.Replace('\\', '/'));
            }
        }

        private static bool SplitRoot(string fullName, out string root, out string rest)
        {
            root = "";
            rest = "";
            var name = (fullName ?? "").Replace('\\', '/');
            var slash = name.IndexOf('/');
            if (slash <= 0)
                return false;
            root = name.Substring(0, slash);
            rest = name.Substring(slash + 1);
            return rest.Length > 0;
        }
    }

    public static class CrashExit
    {
        public static bool IsAbnormal(int exitCode)
        {
            return exitCode != 0;
        }

        public static int FromUnsigned(uint code)
        {
            return unchecked((int)code);
        }
    }

    public static class CrashReportText
    {
        public static string RedactPrefs(string xml)
        {
            if (string.IsNullOrEmpty(xml))
                return "";
            var lines = xml.Replace("\r\n", "\n").Split('\n');
            var builder = new StringBuilder();
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                if (builder.Length > 0)
                    builder.Append('\n');
                builder.Append(lines[i]);
            }

            return builder.ToString();
        }
    }

    public static class DiscordPresence
    {
        public const string PlaceholderAppId = "";

        public static bool ShouldConnect(bool enabled, string appId)
        {
            return enabled && !string.IsNullOrWhiteSpace(appId) && appId.Trim() != PlaceholderAppId;
        }

        public static string HandshakeJson(string appId)
        {
            return "{\"v\":1,\"client_id\":\"" + (appId ?? "").Trim() + "\"}";
        }

        public static string ActivityJson(string dimension, long startedUnix, int pid)
        {
            var state = string.IsNullOrWhiteSpace(dimension) ? "Rubi-Ka" : dimension.Trim();
            return "{\"cmd\":\"SET_ACTIVITY\",\"nonce\":\"1\",\"args\":{\"pid\":"
                + pid.ToString(CultureInfo.InvariantCulture)
                + ",\"activity\":{\"details\":\"Playing AO Rebirth\",\"state\":\""
                + Escape(state)
                + "\",\"timestamps\":{\"start\":"
                + startedUnix.ToString(CultureInfo.InvariantCulture)
                + "}}}}";
        }

        public static byte[] Frame(int opcode, string json)
        {
            var payload = Encoding.UTF8.GetBytes(json ?? "");
            var frame = new byte[8 + payload.Length];
            var op = BitConverter.GetBytes(opcode);
            var length = BitConverter.GetBytes(payload.Length);
            Buffer.BlockCopy(op, 0, frame, 0, 4);
            Buffer.BlockCopy(length, 0, frame, 4, 4);
            Buffer.BlockCopy(payload, 0, frame, 8, payload.Length);
            return frame;
        }

        private static string Escape(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }

    public static class ReShadePolicy
    {
        public static bool AllowInstall(bool dxvkActive)
        {
            return !dxvkActive;
        }

        public static string BlockedReason()
        {
            return "ReShade is off while DXVK is active. Its d3d9.dll would replace DXVK's d3d9.dll, and that chain is not reliable. Remove DXVK first, or install ReShade's Vulkan layer yourself.";
        }

        public static string PresetText()
        {
            return "Techniques=CAS@CAS.fx\r\nTechniqueSorting=CAS@CAS.fx\r\n\r\n[CAS.fx]\r\nContrast=0.000\r\nSharpening=0.450\r\n";
        }
    }

    public static class RenderScale
    {
        public static void Choose(int nativeWidth, int nativeHeight, out int width, out int height)
        {
            if (nativeWidth == 3440 && nativeHeight == 1440)
            {
                width = 2580;
                height = 1080;
                return;
            }

            width = Even(nativeWidth * 3 / 4);
            height = Even(nativeHeight * 3 / 4);
            if (width < 2)
                width = 2;
            if (height < 2)
                height = 2;
        }

        public static string Instructions(string vendor)
        {
            if (vendor == "AMD")
                return "AMD: enable Radeon Super Resolution in AMD Software. The game is set to a lower resolution of the same shape so the driver can upscale it.";
            if (vendor == "NVIDIA")
                return "NVIDIA: enable Image Scaling (NIS) in the NVIDIA control panel. The game is set to a lower resolution of the same shape so the driver can upscale it.";
            if (vendor == "Intel")
                return "Intel: use the driver's display scaling. The game is set to a lower resolution of the same shape.";
            return "The game is set to a lower resolution of the same shape. Enable your driver's upscaling if it has one.";
        }

        private static int Even(int value)
        {
            if (value < 2)
                return 2;
            return value - (value % 2);
        }
    }
}
