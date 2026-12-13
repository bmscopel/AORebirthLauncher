using System;

namespace AORebirth.Launcher.Core
{
    /// <summary>
    /// Read-only view of a client directory. Production code uses the real
    /// disk; tests supply an in-memory stand-in.
    /// </summary>
    public interface IClientFileSystem
    {
        bool DirectoryExists(string path);

        bool FileExists(string path);

        string ReadAllText(string path);

        byte[] ReadAllBytes(string path);
    }

    public sealed class SystemClientFileSystem : IClientFileSystem
    {
        public bool DirectoryExists(string path)
        {
            try
            {
                return !string.IsNullOrWhiteSpace(path) && System.IO.Directory.Exists(path);
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (System.IO.IOException)
            {
                return false;
            }
        }

        public bool FileExists(string path)
        {
            try
            {
                return !string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path);
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (System.IO.IOException)
            {
                return false;
            }
        }

        public string ReadAllText(string path)
        {
            return System.IO.File.ReadAllText(path);
        }

        public byte[] ReadAllBytes(string path)
        {
            return System.IO.File.ReadAllBytes(path);
        }
    }
}
