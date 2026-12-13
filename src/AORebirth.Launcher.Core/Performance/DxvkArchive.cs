using System;
using System.IO;
using System.IO.Compression;
using System.Formats.Tar;

namespace AORebirth.Launcher.Core.Performance
{
    public static class DxvkArchive
    {
        public static byte[] ExtractX32D3d9(Stream tarGz)
        {
            if (tarGz == null)
                throw new ArgumentNullException("tarGz");

            using (var gzip = new GZipStream(tarGz, CompressionMode.Decompress, true))
            using (var reader = new TarReader(gzip))
            {
                TarEntry entry;
                while ((entry = reader.GetNextEntry()) != null)
                {
                    var name = (entry.Name ?? "").Replace('\\', '/');
                    if (!name.EndsWith("x32/d3d9.dll", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (entry.DataStream == null)
                        break;
                    using (var copy = new MemoryStream())
                    {
                        entry.DataStream.CopyTo(copy);
                        return copy.ToArray();
                    }
                }
            }

            throw new InvalidDataException("DXVK archive does not contain x32/d3d9.dll.");
        }
    }

    public static class DxvkInstallation
    {
        public static bool IsActive(string clientDirectory)
        {
            if (string.IsNullOrWhiteSpace(clientDirectory))
                return false;
            return File.Exists(Path.Combine(clientDirectory, "d3d9.dll"))
                && File.Exists(Path.Combine(clientDirectory, "dxvk.conf"));
        }

        public static void Install(string clientDirectory, byte[] x32D3d9, string configuration)
        {
            if (string.IsNullOrWhiteSpace(clientDirectory))
                throw new ArgumentException("Client folder is not set.", "clientDirectory");
            if (x32D3d9 == null || x32D3d9.Length == 0)
                throw new ArgumentException("DXVK d3d9.dll is empty.", "x32D3d9");

            Directory.CreateDirectory(clientDirectory);
            var dll = Path.Combine(clientDirectory, "d3d9.dll");
            var backup = Path.Combine(clientDirectory, "d3d9.dll.bak");
            var conf = Path.Combine(clientDirectory, "dxvk.conf");
            if (File.Exists(dll) && !File.Exists(conf) && !File.Exists(backup))
                File.Copy(dll, backup, false);

            File.WriteAllBytes(dll, x32D3d9);
            File.WriteAllText(conf, configuration ?? "");
        }

        public static void Remove(string clientDirectory)
        {
            if (string.IsNullOrWhiteSpace(clientDirectory))
                return;

            var dll = Path.Combine(clientDirectory, "d3d9.dll");
            var backup = Path.Combine(clientDirectory, "d3d9.dll.bak");
            var conf = Path.Combine(clientDirectory, "dxvk.conf");
            if (File.Exists(dll))
                File.Delete(dll);
            if (File.Exists(conf))
                File.Delete(conf);
            if (File.Exists(backup))
                File.Move(backup, dll);
        }

        public static void WriteConfiguration(string clientDirectory, string configuration)
        {
            if (string.IsNullOrWhiteSpace(clientDirectory))
                return;
            var path = Path.Combine(clientDirectory, "dxvk.conf");
            var existing = File.Exists(path) ? File.ReadAllText(path) : "";
            File.WriteAllText(path, DxvkConfEditor.Merge(existing, configuration ?? ""));
        }
    }
}
