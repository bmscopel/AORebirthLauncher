using System;
using Microsoft.Win32;
using AORebirth.Launcher.Core.Performance;

namespace AORebirth.Launcher.Desktop
{
    static class WindowsGpuPreferences
    {
        private const string KeyPath = @"Software\Microsoft\DirectX\UserGpuPreferences";

        public static bool IsDedicated(string executablePath)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
            {
                var value = key == null ? null : key.GetValue(executablePath) as string;
                return DirectXGpuPreference.IsDedicated(value);
            }
        }

        public static void SetDedicated(string executablePath, bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                var current = key.GetValue(executablePath) as string;
                if (enabled)
                {
                    key.SetValue(executablePath, DirectXGpuPreference.Enable(current));
                    return;
                }

                var next = DirectXGpuPreference.Disable(current);
                if (string.IsNullOrEmpty(next))
                    key.DeleteValue(executablePath, false);
                else
                    key.SetValue(executablePath, next);
            }
        }
    }
}
