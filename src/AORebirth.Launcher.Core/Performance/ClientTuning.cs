using System;
using System.IO;

namespace AORebirth.Launcher.Core.Performance
{
    public static class LargeAddressAware
    {
        public const ushort Flag = 0x0020;

        public static bool TryRead(byte[] image, out ushort characteristics, out int offset)
        {
            characteristics = 0;
            offset = -1;
            if (image == null || image.Length < 0x40 || image[0] != (byte)'M' || image[1] != (byte)'Z')
                return false;

            var pe = BitConverter.ToInt32(image, 0x3C);
            if (pe < 0 || pe + 24 > image.Length)
                return false;
            if (image[pe] != (byte)'P' || image[pe + 1] != (byte)'E' || image[pe + 2] != 0 || image[pe + 3] != 0)
                return false;

            offset = pe + 22;
            characteristics = BitConverter.ToUInt16(image, offset);
            return true;
        }

        public static bool IsEnabled(byte[] image)
        {
            ushort flags;
            int offset;
            return TryRead(image, out flags, out offset) && (flags & Flag) == Flag;
        }

        public static byte[] WithFlag(byte[] image)
        {
            var copy = (byte[])image.Clone();
            ushort flags;
            int offset;
            if (!TryRead(copy, out flags, out offset))
                throw new InvalidDataException("AnarchyOnline.exe is not a PE image.");
            flags = (ushort)(flags | Flag);
            copy[offset] = (byte)(flags & 0xFF);
            copy[offset + 1] = (byte)((flags >> 8) & 0xFF);
            return copy;
        }

        public static string EnableOnDisk(string executablePath)
        {
            if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
                return "AnarchyOnline.exe was not found.";

            var image = File.ReadAllBytes(executablePath);
            if (IsEnabled(image))
                return "Enabled (4 GB)";

            var backup = executablePath + ".bak";
            if (!File.Exists(backup))
                File.Copy(executablePath, backup, false);
            File.WriteAllBytes(executablePath, WithFlag(image));
            return "Enabled (4 GB)";
        }
    }

    public static class DirectXGpuPreference
    {
        public const string DedicatedValue = "GpuPreference=2;";

        public static bool IsDedicated(string registryValue)
        {
            return !string.IsNullOrEmpty(registryValue)
                && registryValue.IndexOf("GpuPreference=2", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string Enable(string existing)
        {
            if (IsDedicated(existing))
                return existing;
            if (string.IsNullOrEmpty(existing))
                return DedicatedValue;
            var text = existing.Trim();
            if (!text.EndsWith(";", StringComparison.Ordinal))
                text += ";";
            return text + DedicatedValue;
        }

        public static string Disable(string existing)
        {
            if (string.IsNullOrEmpty(existing))
                return "";
            var text = existing.Replace(DedicatedValue, "");
            text = text.Replace("GpuPreference=2", "");
            while (text.IndexOf(";;", StringComparison.Ordinal) >= 0)
                text = text.Replace(";;", ";");
            return text.Trim().Trim(';');
        }
    }

    public static class WindowChromeStyle
    {
        public const int Caption = 0x00C00000;
        public const int ThickFrame = 0x00040000;

        public static int WithoutCaptionAndFrame(int style)
        {
            return style & ~(Caption | ThickFrame);
        }
    }

    public static class CpuPriorityNames
    {
        public const string Normal = "Normal";
        public const string AboveNormal = "AboveNormal";
        public const string High = "High";

        public static string Normalize(string value)
        {
            if (string.Equals(value, High, StringComparison.OrdinalIgnoreCase))
                return High;
            if (string.Equals(value, Normal, StringComparison.OrdinalIgnoreCase))
                return Normal;
            return AboveNormal;
        }
    }
}
