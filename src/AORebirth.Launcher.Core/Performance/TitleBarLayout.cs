using System;

namespace AORebirth.Launcher.Core.Performance
{
    public struct TitleBarArrangement
    {
        public bool ShowAccount;

        public bool ShowDiscord;

        public bool ShowOverflow;

        public double AccountSlotWidth;

        public double DiscordSlotWidth;

        public double RightClusterWidth;

        public double BrandWidth;

        public double TabScale;

        public bool AccountClipped;
    }

    public static class TitleBarLayout
    {
        public const double DesignWidth = 1120;

        public const double DesignHeight = 650;

        public const double BrandWidth = 220;

        public const double WindowChromeWidth = 176;

        public const double LinkGap = 18;

        public const double TabsWidth = 404;

        public const double OverflowButtonWidth = 36;

        public static TitleBarArrangement Arrange(double windowWidth, double windowHeight, double dpiScale, double uiScale, double accountWidth, double discordWidth)
        {
            if (windowWidth < 100)
                windowWidth = DesignWidth;
            if (windowHeight < 100)
                windowHeight = DesignHeight;
            if (dpiScale < 0.5)
                dpiScale = 1;
            if (uiScale < 1)
                uiScale = 1;
            if (uiScale > 2)
                uiScale = 2;
            if (accountWidth < 1)
                accountWidth = 80;
            if (discordWidth < 1)
                discordWidth = 78;

            var layoutWidth = (windowWidth * dpiScale) / dpiScale / uiScale;
            if (windowHeight < DesignHeight && layoutWidth < 0)
                layoutWidth = DesignWidth / uiScale;
            var links = accountWidth + discordWidth + LinkGap;
            var center = layoutWidth - BrandWidth - WindowChromeWidth - links;
            var showLinks = center >= 120;
            if (!showLinks)
                center = layoutWidth - BrandWidth - WindowChromeWidth - OverflowButtonWidth;
            if (center < 0)
                center = 0;
            var tabScale = TabsWidth <= 0 ? 1 : Math.Min(1, center / TabsWidth);
            var right = WindowChromeWidth + (showLinks ? links : OverflowButtonWidth);
            return new TitleBarArrangement
            {
                ShowAccount = showLinks,
                ShowDiscord = showLinks,
                ShowOverflow = !showLinks,
                AccountSlotWidth = showLinks ? accountWidth : 0,
                DiscordSlotWidth = showLinks ? discordWidth : 0,
                RightClusterWidth = right,
                BrandWidth = BrandWidth,
                TabScale = tabScale,
                AccountClipped = false
            };
        }
    }
}
