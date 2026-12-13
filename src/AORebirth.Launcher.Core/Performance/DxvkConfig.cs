using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AORebirth.Launcher.Core.Performance
{
    public sealed class DxvkSettings
    {
        public string FrameRateCap { get; set; }

        public bool VSync { get; set; }

        public bool LowLatency { get; set; }

        public string Hud { get; set; }

        public static DxvkSettings CreateDefault()
        {
            return new DxvkSettings
            {
                FrameRateCap = "Unlimited",
                VSync = false,
                LowLatency = true,
                Hud = "Off"
            };
        }
    }

    public static class DxvkConfig
    {
        public static string Render(DxvkSettings settings)
        {
            if (settings == null)
                settings = DxvkSettings.CreateDefault();

            var lines = new List<string>();
            lines.Add("d3d9.maxFrameRate = " + FrameRateValue(settings.FrameRateCap).ToString(CultureInfo.InvariantCulture));
            lines.Add("d3d9.presentInterval = " + (settings.VSync ? "1" : "0"));
            if (settings.LowLatency)
                lines.Add("d3d9.maxFrameLatency = 1");

            var hud = HudValue(settings.Hud);
            if (hud.Length > 0)
                lines.Add("dxvk.hud = " + hud);

            return string.Join("\n", lines.ToArray()) + "\n";
        }

        public static int FrameRateValue(string cap)
        {
            if (string.IsNullOrWhiteSpace(cap) || string.Equals(cap.Trim(), "Unlimited", StringComparison.OrdinalIgnoreCase))
                return 0;
            int parsed;
            if (int.TryParse(cap.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) && parsed >= 0)
                return parsed;
            return 0;
        }

        public static string HudValue(string hud)
        {
            if (string.IsNullOrWhiteSpace(hud) || string.Equals(hud.Trim(), "Off", StringComparison.OrdinalIgnoreCase))
                return "";
            if (string.Equals(hud.Trim(), "FPS", StringComparison.OrdinalIgnoreCase))
                return "fps";
            if (string.Equals(hud.Trim(), "GPU + FPS", StringComparison.OrdinalIgnoreCase))
                return "devinfo,fps,frametimes,gpuload";
            return "";
        }
    }

    public static class DxvkReleaseJson
    {
        public static string FindTarGzUrl(string json)
        {
            if (string.IsNullOrEmpty(json))
                return "";

            var marker = "\"browser_download_url\"";
            var index = 0;
            while (index < json.Length)
            {
                var found = json.IndexOf(marker, index, StringComparison.Ordinal);
                if (found < 0)
                    return "";
                var colon = json.IndexOf(':', found + marker.Length);
                if (colon < 0)
                    return "";
                var quote = json.IndexOf('"', colon + 1);
                if (quote < 0)
                    return "";
                var end = json.IndexOf('"', quote + 1);
                if (end < 0)
                    return "";
                var url = json.Substring(quote + 1, end - quote - 1);
                if (url.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase)
                    && url.IndexOf(".tar.gz.", StringComparison.OrdinalIgnoreCase) < 0)
                    return url;
                index = end + 1;
            }

            return "";
        }
    }
}
