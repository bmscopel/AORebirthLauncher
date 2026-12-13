using System;
using System.Collections.Generic;
using System.Text;
using AORebirth.Launcher.Core;

namespace AORebirth.Launcher.Core.Tests.Support
{
    internal sealed class MemoryFiles : IClientFileSystem
    {
        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public void AddText(string path, string text)
        {
            AddBytes(path, Encoding.UTF8.GetBytes(text ?? ""));
        }

        public void AddBytes(string path, byte[] data)
        {
            var key = Normalize(path);
            _files[key] = data ?? Array.Empty<byte>();
            AddParents(key);
        }

        public void AddDirectory(string path)
        {
            var key = Normalize(path);
            if (key.Length == 0)
                return;
            _directories.Add(key);
            AddParents(key);
        }

        public bool DirectoryExists(string path)
        {
            var key = Normalize(path);
            if (key.Length == 0)
                return false;
            if (_directories.Contains(key))
                return true;

            var prefix = key + "/";
            foreach (var file in _files.Keys)
            {
                if (file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public bool FileExists(string path)
        {
            return _files.ContainsKey(Normalize(path));
        }

        public string ReadAllText(string path)
        {
            return Encoding.UTF8.GetString(ReadAllBytes(path));
        }

        public byte[] ReadAllBytes(string path)
        {
            byte[] data;
            if (!_files.TryGetValue(Normalize(path), out data))
                throw new System.IO.FileNotFoundException(path);
            return data;
        }

        private void AddParents(string key)
        {
            var cursor = key;
            while (true)
            {
                var slash = cursor.LastIndexOf('/');
                if (slash <= 0)
                    break;
                cursor = cursor.Substring(0, slash);
                _directories.Add(cursor);
            }
        }

        private static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return "";
            return path.Replace('\\', '/').TrimEnd('/');
        }
    }
}
