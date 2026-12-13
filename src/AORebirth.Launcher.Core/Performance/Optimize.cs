using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AORebirth.Launcher.Core.Performance
{
    public static class DxvkConfEditor
    {
        public const string FrameRateKey = "d3d9.maxFrameRate";
        public const string TextureMemoryKey = "d3d9.textureMemory";
        public const string PipelineLifetimeKey = "dxvk.trackPipelineLifetime";
        public const string AvailableMemoryKey = "d3d9.maxAvailableMemory";

        public static string Get(string text, string key)
        {
            string value;
            return TryGet(text, key, out value) ? value : "";
        }

        public static bool TryGet(string text, string key, out string value)
        {
            value = "";
            int start;
            int length;
            int lineStart;
            int lineEnd;
            if (!TryFind(text, key, out start, out length, out lineStart, out lineEnd))
                return false;
            value = text.Substring(start, length).Trim();
            return true;
        }

        public static string Set(string text, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key))
                return text ?? "";
            text = text ?? "";
            var assignment = key.Trim() + " = " + (value ?? "").Trim();
            int start;
            int length;
            int lineStart;
            int lineEnd;
            if (TryFind(text, key, out start, out length, out lineStart, out lineEnd))
                return text.Substring(0, lineStart) + assignment + text.Substring(lineEnd);

            if (text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal))
                text += "\n";
            return text + assignment + "\n";
        }

        public static string Remove(string text, string key)
        {
            text = text ?? "";
            int start;
            int length;
            int lineStart;
            int lineEnd;
            if (!TryFind(text, key, out start, out length, out lineStart, out lineEnd))
                return text;
            var end = lineEnd;
            if (end < text.Length && text[end] == '\r')
                end++;
            if (end < text.Length && text[end] == '\n')
                end++;
            return text.Substring(0, lineStart) + text.Substring(end);
        }

        public static string Merge(string existing, string rendered)
        {
            var text = existing ?? "";
            if (string.IsNullOrEmpty(rendered))
                return text;
            var lines = rendered.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;
                var equals = line.IndexOf('=');
                if (equals <= 0)
                    continue;
                var key = line.Substring(0, equals).Trim();
                var value = line.Substring(equals + 1).Trim();
                text = Set(text, key, value);
            }

            return text;
        }

        public static string ApplyMemoryLimits(string text)
        {
            text = Set(text, TextureMemoryKey, "64");
            text = Set(text, PipelineLifetimeKey, "True");
            return Set(text, AvailableMemoryKey, "2048");
        }

        private static bool TryFind(string text, string key, out int valueStart, out int valueLength, out int lineStart, out int lineEnd)
        {
            valueStart = 0;
            valueLength = 0;
            lineStart = 0;
            lineEnd = 0;
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key))
                return false;
            var index = 0;
            while (index < text.Length)
            {
                var end = text.IndexOf('\n', index);
                if (end < 0)
                    end = text.Length;
                var line = text.Substring(index, end - index).TrimEnd('\r');
                var trimmed = line.Trim();
                if (trimmed.Length > 0 && trimmed[0] != '#')
                {
                    var equals = trimmed.IndexOf('=');
                    if (equals > 0 && string.Equals(trimmed.Substring(0, equals).Trim(), key, StringComparison.OrdinalIgnoreCase))
                    {
                        var lead = line.IndexOf(trimmed, StringComparison.Ordinal);
                        if (lead < 0)
                            lead = 0;
                        var valueOffset = trimmed.IndexOf('=');
                        var rawValue = trimmed.Substring(valueOffset + 1);
                        var pad = rawValue.Length - rawValue.TrimStart().Length;
                        valueStart = index + lead + valueOffset + 1 + pad;
                        valueLength = rawValue.Trim().Length;
                        lineStart = index;
                        lineEnd = index + line.Length;
                        return true;
                    }
                }

                index = end < text.Length ? end + 1 : text.Length;
            }

            return false;
        }
    }

    public static class AppCompatLayers
    {
        public const string DisableFullscreenOptimizations = "DISABLEDXMAXIMIZEDWINDOWEDMODE";

        public static string MergeFullscreenOptimizationOff(string existing)
        {
            var tokens = Split(existing);
            var hasTilde = false;
            var hasFlag = false;
            for (var i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] == "~")
                    hasTilde = true;
                if (string.Equals(tokens[i], DisableFullscreenOptimizations, StringComparison.OrdinalIgnoreCase))
                    hasFlag = true;
            }

            if (!hasTilde)
                tokens.Insert(0, "~");
            if (!hasFlag)
                tokens.Add(DisableFullscreenOptimizations);
            return string.Join(" ", tokens.ToArray());
        }

        public static string RemoveFullscreenOptimizationOff(string existing)
        {
            var tokens = Split(existing);
            var kept = new List<string>();
            for (var i = 0; i < tokens.Count; i++)
            {
                if (string.Equals(tokens[i], DisableFullscreenOptimizations, StringComparison.OrdinalIgnoreCase))
                    continue;
                kept.Add(tokens[i]);
            }

            if (kept.Count == 0 || (kept.Count == 1 && kept[0] == "~"))
                return "";
            return string.Join(" ", kept.ToArray());
        }

        private static List<string> Split(string existing)
        {
            var tokens = new List<string>();
            if (string.IsNullOrWhiteSpace(existing))
                return tokens;
            var parts = existing.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
                tokens.Add(parts[i]);
            return tokens;
        }
    }

    public static class RefreshRates
    {
        public static int Choose(int detectedHertz)
        {
            if (detectedHertz >= 30 && detectedHertz <= 360)
                return detectedHertz;
            return 60;
        }

        public static bool KeepManualCap(string currentCap, int refreshHertz)
        {
            if (string.IsNullOrWhiteSpace(currentCap))
                return false;
            if (string.Equals(currentCap.Trim(), "Unlimited", StringComparison.OrdinalIgnoreCase))
                return false;
            int parsed;
            if (!int.TryParse(currentCap.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return false;
            return parsed > 0 && parsed != refreshHertz;
        }
    }

    public static class AoGraphicsPresets
    {
        public const string Performance = "Performance";
        public const string Balanced = "Balanced";
        public const string Quality = "Quality";

        public static readonly string[] Keys = new string[]
        {
            "DisplayStripMIPs",
            "DisplayAnisotropicQuality",
            "DisplayFXAAMode"
        };

        public static string Normalize(string preset)
        {
            if (string.Equals(preset, Quality, StringComparison.OrdinalIgnoreCase))
                return Quality;
            if (string.Equals(preset, Balanced, StringComparison.OrdinalIgnoreCase))
                return Balanced;
            return Performance;
        }

        public static string[] ValuesFor(string preset)
        {
            var name = Normalize(preset);
            if (name == Quality)
                return new[] { "0", "16", "2" };
            if (name == Balanced)
                return new[] { "1", "8", "1" };
            return new[] { "2", "0", "0" };
        }

        public static string Apply(string xml, string preset)
        {
            return AoPrefsService.SetRootValues(xml, Keys, ValuesFor(preset));
        }
    }

    public static class PowerPlanChoice
    {
        public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public const string PowerSaver = "a1841308-3541-4fab-bc81-f71556f20b4a";
        public const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        public const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";

        public static bool ShouldSwitch(string activeGuid)
        {
            var guid = NormalizeGuid(activeGuid);
            return guid == Balanced || guid == PowerSaver;
        }

        public static string ChooseTarget(IEnumerable<string> availableGuids)
        {
            var hasUltimate = false;
            var hasHigh = false;
            if (availableGuids != null)
            {
                foreach (var guid in availableGuids)
                {
                    var normalized = NormalizeGuid(guid);
                    if (normalized == Ultimate)
                        hasUltimate = true;
                    if (normalized == HighPerformance)
                        hasHigh = true;
                }
            }

            if (hasUltimate)
                return Ultimate;
            if (hasHigh)
                return HighPerformance;
            return "";
        }

        public static string NormalizeGuid(string guid)
        {
            if (string.IsNullOrWhiteSpace(guid))
                return "";
            var text = guid.Trim().Trim('{', '}').ToLowerInvariant();
            return text;
        }

        public static List<string> ReadGuids(string output)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(output))
                return list;
            var matches = Regex.Matches(output, "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            for (var i = 0; i < matches.Count; i++)
                list.Add(NormalizeGuid(matches[i].Value));
            return list;
        }
    }

    public static class GpuVendorTips
    {
        public static string Classify(string adapterName)
        {
            var name = adapterName ?? "";
            if (name.IndexOf("nvidia", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("geforce", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("quadro", StringComparison.OrdinalIgnoreCase) >= 0)
                return "NVIDIA";
            if (name.IndexOf("amd", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("radeon", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("ati ", StringComparison.OrdinalIgnoreCase) >= 0)
                return "AMD";
            if (name.IndexOf("intel", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Intel";
            return "Unknown";
        }

        public static string Recommendation(string vendor)
        {
            if (vendor == "AMD")
                return "AMD: turn Radeon Anti-Lag on. Turn Radeon Chill off. Turn Enhanced Sync off.";
            if (vendor == "NVIDIA")
                return "NVIDIA: set Low Latency Mode to On. Set Power management mode to Prefer maximum performance.";
            if (vendor == "Intel")
                return "Intel: leave the graphics control panel on its defaults.";
            return "GPU vendor was not detected. Leave the graphics control panel on its defaults.";
        }
    }

    public static class DefenderExclusion
    {
        public static string AddArgument(string directory)
        {
            return "-NoProfile -Command \"Add-MpPreference -ExclusionPath '" + Escape(directory) + "'\"";
        }

        public static string RemoveArgument(string directory)
        {
            return "-NoProfile -Command \"Remove-MpPreference -ExclusionPath '" + Escape(directory) + "'\"";
        }

        private static string Escape(string directory)
        {
            return (directory ?? "").Replace("'", "''");
        }
    }
}
