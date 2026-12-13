using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AORebirth.Launcher.Core.Performance;

namespace AORebirth.Launcher.Desktop
{
    static class WindowsDisplaySettings
    {
        public static int CurrentRefreshHertz()
        {
            try
            {
                var mode = NewMode();
                if (!EnumDisplaySettings(null, -1, ref mode))
                    return 0;
                return mode.dmDisplayFrequency;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        public static IReadOnlyList<DisplayResolution> List(int prefsWidth, int prefsHeight)
        {
            var detected = new List<DisplayResolution>();
            var nativeWidth = 0;
            var nativeHeight = 0;
            try
            {
                Enumerate(detected, out nativeWidth, out nativeHeight);
            }
            catch (Exception)
            {
            }

            return DisplayResolutions.Merge(detected, nativeWidth, nativeHeight, prefsWidth, prefsHeight);
        }

        private static void Enumerate(List<DisplayResolution> detected, out int nativeWidth, out int nativeHeight)
        {
            nativeWidth = 0;
            nativeHeight = 0;
            for (var i = 0; ; i++)
            {
                var mode = NewMode();
                if (!EnumDisplaySettings(null, i, ref mode))
                    break;
                if (mode.dmPelsWidth > 0 && mode.dmPelsHeight > 0)
                    detected.Add(new DisplayResolution { Width = mode.dmPelsWidth, Height = mode.dmPelsHeight });
            }

            var current = NewMode();
            if (EnumDisplaySettings(null, -1, ref current))
            {
                nativeWidth = current.dmPelsWidth;
                nativeHeight = current.dmPelsHeight;
            }
        }

        private static DevMode NewMode()
        {
            var mode = new DevMode();
            mode.dmSize = (short)Marshal.SizeOf(typeof(DevMode));
            return mode;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DevMode devMode);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct DevMode
        {
            private const int DeviceNameChars = 32;
            private const int FormNameChars = 32;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = DeviceNameChars)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = FormNameChars)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }
    }
}
