using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AORebirth.Launcher.Core.Launch;
using AORebirth.Launcher.Core.Performance;

namespace AORebirth.Launcher.Desktop
{
    sealed class DesktopGameProcess : IGameProcess
    {
        public string PriorityName { get; set; }

        public bool Borderless { get; set; }

        public Action<int, int> Exited { get; set; }

        public void Start(ProcessLaunchRequest request)
        {
            if (request == null)
                throw new ArgumentNullException("request");
            request.EnsureAllowed();
            var process = Process.Start(SystemGameProcess.CreateStartInfo(request));
            if (process == null)
                return;

            try
            {
                process.PriorityClass = ToPriority(PriorityName);
            }
            catch (SystemException)
            {
            }

            var borderless = Borderless;
            var exited = Exited;
            process.EnableRaisingEvents = true;
            process.Exited += delegate
            {
                var code = 0;
                var pid = 0;
                try
                {
                    pid = process.Id;
                    code = process.ExitCode;
                }
                catch (SystemException)
                {
                    code = -1;
                }

                try
                {
                    process.Dispose();
                }
                catch (SystemException)
                {
                }

                if (exited != null)
                    exited(pid, code);
            };
            if (borderless)
                Task.Run(() => ApplyBorderless(process));
        }

        private static ProcessPriorityClass ToPriority(string name)
        {
            var normalized = CpuPriorityNames.Normalize(name);
            if (normalized == CpuPriorityNames.High)
                return ProcessPriorityClass.High;
            if (normalized == CpuPriorityNames.Normal)
                return ProcessPriorityClass.Normal;
            return ProcessPriorityClass.AboveNormal;
        }

        private static void ApplyBorderless(Process process)
        {
            try
            {
                for (var i = 0; i < 40; i++)
                {
                    process.Refresh();
                    var hwnd = process.MainWindowHandle;
                    if (hwnd != IntPtr.Zero)
                    {
                        var style = GetWindowLongPtr(hwnd, -16).ToInt32();
                        SetWindowLongPtr(hwnd, -16, new IntPtr(WindowChromeStyle.WithoutCaptionAndFrame(style)));
                        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0004 | 0x0020);
                        break;
                    }

                    System.Threading.Thread.Sleep(250);
                }
            }
            catch (SystemException)
            {
            }
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    }
}
