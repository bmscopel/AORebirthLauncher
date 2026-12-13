using System;

namespace AORebirth.Launcher.Core.Performance
{
    public struct ScreenRect
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;

        public bool Contains(int px, int py)
        {
            return px >= X && py >= Y && px < X + Width && py < Y + Height;
        }
    }

    public static class LauncherChrome
    {
        public const double DesignWidth = 1120;
        public const double DesignHeight = 650;

        public static double Scale(string mode, double windowWidth, double windowHeight)
        {
            double value;
            if (string.Equals(mode, "100", StringComparison.OrdinalIgnoreCase))
                value = 1;
            else if (string.Equals(mode, "125", StringComparison.OrdinalIgnoreCase))
                value = 1.25;
            else if (string.Equals(mode, "150", StringComparison.OrdinalIgnoreCase))
                value = 1.5;
            else if (string.Equals(mode, "175", StringComparison.OrdinalIgnoreCase))
                value = 1.75;
            else if (string.Equals(mode, "200", StringComparison.OrdinalIgnoreCase))
                value = 2;
            else if (windowWidth <= 0 || windowHeight <= 0)
                value = 1;
            else
                value = Math.Min(windowWidth / DesignWidth, windowHeight / DesignHeight);

            if (value < 1)
                return 1;
            if (value > 2)
                return 2;
            return value;
        }

        public static string NormalizeScale(string mode)
        {
            if (string.Equals(mode, "100", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mode, "125", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mode, "150", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mode, "175", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mode, "200", StringComparison.OrdinalIgnoreCase))
                return mode;
            return "Auto";
        }

        public static bool IsOnScreen(int left, int top, int width, int height, ScreenRect[] monitors)
        {
            if (monitors == null || monitors.Length == 0 || width < 320 || height < 200)
                return false;
            var anchorX = left + Math.Min(width / 2, 200);
            var anchorY = top + 28;
            for (var i = 0; i < monitors.Length; i++)
            {
                if (monitors[i].Contains(anchorX, anchorY))
                    return true;
            }

            return false;
        }
    }
}
