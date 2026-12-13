using System;
using System.Globalization;
using System.IO;
using System.Text;
using AORebirth.Launcher.Core;
using AORebirth.Launcher.Core.Performance;

namespace AORebirth.Launcher.Core.Settings
{
    public sealed class LauncherSettings
    {
        public string ClientDirectory { get; set; }

        public string SelectedDimensionId { get; set; }

        public string LaunchExecutable { get; set; }

        public string AdditionalLaunchArguments { get; set; }

        public bool IsolateFromOfficialUpdater { get; set; }

        public bool DryRun { get; set; }

        public bool MinimizeAfterLaunch { get; set; }

        public string CpuPriority { get; set; }

        public bool BorderlessWindow { get; set; }

        public string UiScale { get; set; }

        public int WindowLeft { get; set; }

        public int WindowTop { get; set; }

        public int WindowWidth { get; set; }

        public int WindowHeight { get; set; }

        public bool WindowMaximized { get; set; }

        public string DxvkFrameRateCap { get; set; }

        public bool DxvkVSync { get; set; }

        public bool DxvkLowLatency { get; set; }

        public string DxvkHud { get; set; }

        public string ManifestUrl { get; set; }

        public string DiscordAppId { get; set; }

        public bool DiscordPresence { get; set; }

        public bool BackupOnLaunch { get; set; }

        public int BackupKeep { get; set; }

        public int NativeWidth { get; set; }

        public int NativeHeight { get; set; }

        public string CachedDimensionList { get; set; }

        public string CachedDimensionListUrl { get; set; }

        public static LauncherSettings CreateDefault()
        {
            return new LauncherSettings
            {
                ClientDirectory = "",
                SelectedDimensionId = "",
                LaunchExecutable = ClientFileNames.GameExecutable,
                AdditionalLaunchArguments = "",
                IsolateFromOfficialUpdater = true,
                DryRun = false,
                MinimizeAfterLaunch = true,
                CpuPriority = "AboveNormal",
                BorderlessWindow = false,
                UiScale = "Auto",
                WindowLeft = 0,
                WindowTop = 0,
                WindowWidth = 0,
                WindowHeight = 0,
                WindowMaximized = false,
                DxvkFrameRateCap = "Unlimited",
                DxvkVSync = false,
                DxvkLowLatency = true,
                DxvkHud = "Off",
                ManifestUrl = "",
                DiscordAppId = "",
                DiscordPresence = true,
                BackupOnLaunch = false,
                BackupKeep = 10,
                NativeWidth = 0,
                NativeHeight = 0,
                CachedDimensionList = "",
                CachedDimensionListUrl = ""
            };
        }

        public LauncherSettings Clone()
        {
            return new LauncherSettings
            {
                ClientDirectory = ClientDirectory ?? "",
                SelectedDimensionId = SelectedDimensionId ?? "",
                LaunchExecutable = LaunchExecutable ?? "",
                AdditionalLaunchArguments = AdditionalLaunchArguments ?? "",
                IsolateFromOfficialUpdater = IsolateFromOfficialUpdater,
                DryRun = DryRun,
                MinimizeAfterLaunch = MinimizeAfterLaunch,
                CpuPriority = string.IsNullOrWhiteSpace(CpuPriority) ? "AboveNormal" : CpuPriority,
                BorderlessWindow = BorderlessWindow,
                UiScale = LauncherSettingsJson.NormalizeUiScale(UiScale),
                WindowLeft = WindowLeft,
                WindowTop = WindowTop,
                WindowWidth = WindowWidth,
                WindowHeight = WindowHeight,
                WindowMaximized = WindowMaximized,
                DxvkFrameRateCap = string.IsNullOrWhiteSpace(DxvkFrameRateCap) ? "Unlimited" : DxvkFrameRateCap,
                DxvkVSync = DxvkVSync,
                DxvkLowLatency = DxvkLowLatency,
                DxvkHud = string.IsNullOrWhiteSpace(DxvkHud) ? "Off" : DxvkHud,
                ManifestUrl = ManifestUrl ?? "",
                DiscordAppId = DiscordAppId ?? "",
                DiscordPresence = DiscordPresence,
                BackupOnLaunch = BackupOnLaunch,
                BackupKeep = BackupKeep < 1 ? 10 : BackupKeep,
                NativeWidth = NativeWidth,
                NativeHeight = NativeHeight,
                CachedDimensionList = CachedDimensionList ?? "",
                CachedDimensionListUrl = CachedDimensionListUrl ?? ""
            };
        }
    }

    public sealed class StoredSettings
    {
        public StoredSettings(LauncherSettings settings, bool createdNew, bool isolationClamped, string parseError)
        {
            Settings = settings ?? LauncherSettings.CreateDefault();
            CreatedNew = createdNew;
            IsolationClamped = isolationClamped;
            ParseError = parseError;
        }

        public LauncherSettings Settings { get; }

        public bool CreatedNew { get; }

        public bool IsolationClamped { get; }

        public string ParseError { get; }

        public static StoredSettings Missing()
        {
            return new StoredSettings(LauncherSettings.CreateDefault(), true, false, null);
        }

        public static StoredSettings Failed(string error)
        {
            return new StoredSettings(LauncherSettings.CreateDefault(), false, false, error);
        }
    }

    public interface ISettingsStore
    {
        StoredSettings Load();

        void Save(LauncherSettings settings);
    }

    public static class LauncherSettingsPaths
    {
        public const string FileName = "settings.json";
        public const string FolderName = "AORebirthLauncher";
        public const string EnvironmentVariable = "AOREBIRTH_LAUNCHER_SETTINGS";

        public static string Resolve()
        {
            return Resolve(
                Environment.GetEnvironmentVariable(EnvironmentVariable),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }

        public static string Resolve(string environmentOverride, string applicationData, string userProfile)
        {
            if (!string.IsNullOrWhiteSpace(environmentOverride))
                return environmentOverride.Trim();

            var root = applicationData;
            if (string.IsNullOrEmpty(root))
                root = string.IsNullOrEmpty(userProfile) ? "." : Path.Combine(userProfile, ".config");

            return Path.Combine(root, FolderName, FileName);
        }
    }

    public static class ClientDirectoryDefaults
    {
        public const string WindowsDefault = @"G:\AO Rebirth";

        public static string Resolve(IClientFileSystem files, string configured)
        {
            if (!string.IsNullOrWhiteSpace(configured))
                return configured.Trim();

            if (files != null && files.DirectoryExists(WindowsDefault))
                return WindowsDefault;

            return "";
        }
    }

    public static class LauncherSettingsJson
    {
        public static string Serialize(LauncherSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");

            var builder = new StringBuilder();
            builder.Append("{\n");
            AppendString(builder, "clientDirectory", settings.ClientDirectory, true);
            AppendString(builder, "selectedDimensionId", settings.SelectedDimensionId, true);
            AppendString(builder, "launchExecutable", settings.LaunchExecutable, true);
            AppendString(builder, "additionalLaunchArguments", settings.AdditionalLaunchArguments, true);
            AppendBool(builder, "isolateFromOfficialUpdater", settings.IsolateFromOfficialUpdater, true);
            AppendBool(builder, "dryRun", settings.DryRun, true);
            AppendBool(builder, "minimizeAfterLaunch", settings.MinimizeAfterLaunch, true);
            AppendString(builder, "cpuPriority", settings.CpuPriority, true);
            AppendBool(builder, "borderlessWindow", settings.BorderlessWindow, true);
            AppendString(builder, "uiScale", NormalizeUiScale(settings.UiScale), true);
            AppendString(builder, "windowLeft", settings.WindowLeft.ToString(System.Globalization.CultureInfo.InvariantCulture), true);
            AppendString(builder, "windowTop", settings.WindowTop.ToString(System.Globalization.CultureInfo.InvariantCulture), true);
            AppendString(builder, "windowWidth", settings.WindowWidth.ToString(System.Globalization.CultureInfo.InvariantCulture), true);
            AppendString(builder, "windowHeight", settings.WindowHeight.ToString(System.Globalization.CultureInfo.InvariantCulture), true);
            AppendBool(builder, "windowMaximized", settings.WindowMaximized, true);
            AppendString(builder, "dxvkFrameRateCap", settings.DxvkFrameRateCap, true);
            AppendBool(builder, "dxvkVSync", settings.DxvkVSync, true);
            AppendBool(builder, "dxvkLowLatency", settings.DxvkLowLatency, true);
            AppendString(builder, "dxvkHud", settings.DxvkHud, true);
            AppendString(builder, "manifestUrl", settings.ManifestUrl, true);
            AppendString(builder, "discordAppId", settings.DiscordAppId, true);
            AppendBool(builder, "discordPresence", settings.DiscordPresence, true);
            AppendBool(builder, "backupOnLaunch", settings.BackupOnLaunch, true);
            AppendString(builder, "backupKeep", (settings.BackupKeep < 1 ? 10 : settings.BackupKeep).ToString(System.Globalization.CultureInfo.InvariantCulture), true);
            AppendString(builder, "nativeWidth", settings.NativeWidth.ToString(System.Globalization.CultureInfo.InvariantCulture), true);
            AppendString(builder, "nativeHeight", settings.NativeHeight.ToString(System.Globalization.CultureInfo.InvariantCulture), true);
            AppendString(builder, "cachedDimensionList", settings.CachedDimensionList, true);
            AppendString(builder, "cachedDimensionListUrl", settings.CachedDimensionListUrl, false);
            builder.Append("}\n");
            return builder.ToString();
        }

        public static string NormalizeUiScale(string mode)
        {
            return LauncherChrome.NormalizeScale(mode);
        }

        public static StoredSettings Parse(string text)
        {
            try
            {
                return ParseObject(text);
            }
            catch (FormatException ex)
            {
                return StoredSettings.Failed(ex.Message);
            }
        }

        private static StoredSettings ParseObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new FormatException("Settings file is empty.");

            var parser = new JsonObjectParser(text);
            parser.SkipSpace();
            if (!parser.Try('{'))
                throw new FormatException("Settings file is not a JSON object.");

            var settings = LauncherSettings.CreateDefault();
            var sawIsolation = false;
            var isolationValue = true;
            parser.SkipSpace();
            if (!parser.Try('}'))
            {
                while (true)
                {
                    parser.SkipSpace();
                    var key = parser.ReadString();
                    parser.SkipSpace();
                    if (!parser.Try(':'))
                        throw new FormatException("Settings file is missing a colon.");
                    parser.SkipSpace();
                    if (parser.Peek == '"')
                    {
                        var value = parser.ReadString();
                        Assign(settings, key, value);
                    }
                    else if (parser.StartsWith("true"))
                    {
                        parser.Advance(4);
                        AssignBool(settings, key, true, ref sawIsolation, ref isolationValue);
                    }
                    else if (parser.StartsWith("false"))
                    {
                        parser.Advance(5);
                        AssignBool(settings, key, false, ref sawIsolation, ref isolationValue);
                    }
                    else if (parser.StartsWith("null"))
                    {
                        parser.Advance(4);
                    }
                    else
                    {
                        parser.SkipNumber();
                    }

                    parser.SkipSpace();
                    if (parser.Try('}'))
                        break;
                    if (!parser.Try(','))
                        throw new FormatException("Settings file is not valid JSON.");
                    parser.SkipSpace();
                    if (parser.Try('}'))
                        break;
                }
            }

            var clamped = sawIsolation && !isolationValue;
            if (clamped)
                settings.IsolateFromOfficialUpdater = true;

            return new StoredSettings(settings, false, clamped, null);
        }

        private static void Assign(LauncherSettings settings, string key, string value)
        {
            switch ((key ?? "").Trim())
            {
                case "clientDirectory":
                    settings.ClientDirectory = value ?? "";
                    break;
                case "selectedDimensionId":
                    settings.SelectedDimensionId = value ?? "";
                    break;
                case "launchExecutable":
                    settings.LaunchExecutable = value ?? "";
                    break;
                case "additionalLaunchArguments":
                    settings.AdditionalLaunchArguments = value ?? "";
                    break;
                case "cachedDimensionList":
                    settings.CachedDimensionList = value ?? "";
                    break;
                case "cachedDimensionListUrl":
                    settings.CachedDimensionListUrl = value ?? "";
                    break;
                case "cpuPriority":
                    settings.CpuPriority = value ?? "";
                    break;
                case "dxvkFrameRateCap":
                    settings.DxvkFrameRateCap = value ?? "";
                    break;
                case "dxvkHud":
                    settings.DxvkHud = value ?? "";
                    break;
                case "uiScale":
                    settings.UiScale = NormalizeUiScale(value);
                    break;
                case "windowLeft":
                    settings.WindowLeft = ParseSigned(value, 0);
                    break;
                case "windowTop":
                    settings.WindowTop = ParseSigned(value, 0);
                    break;
                case "windowWidth":
                    settings.WindowWidth = ParseCount(value, 0);
                    break;
                case "windowHeight":
                    settings.WindowHeight = ParseCount(value, 0);
                    break;
                case "manifestUrl":
                    settings.ManifestUrl = value ?? "";
                    break;
                case "discordAppId":
                    settings.DiscordAppId = value ?? "";
                    break;
                case "backupKeep":
                    settings.BackupKeep = ParseCount(value, 10);
                    break;
                case "nativeWidth":
                    settings.NativeWidth = ParseCount(value, 0);
                    break;
                case "nativeHeight":
                    settings.NativeHeight = ParseCount(value, 0);
                    break;
            }
        }

        private static void AssignBool(
            LauncherSettings settings,
            string key,
            bool value,
            ref bool sawIsolation,
            ref bool isolationValue)
        {
            if (string.Equals(key, "isolateFromOfficialUpdater", StringComparison.Ordinal))
            {
                sawIsolation = true;
                isolationValue = value;
                settings.IsolateFromOfficialUpdater = value;
                return;
            }

            if (string.Equals(key, "dryRun", StringComparison.Ordinal))
                settings.DryRun = value;
            else if (string.Equals(key, "minimizeAfterLaunch", StringComparison.Ordinal))
                settings.MinimizeAfterLaunch = value;
            else if (string.Equals(key, "borderlessWindow", StringComparison.Ordinal))
                settings.BorderlessWindow = value;
            else if (string.Equals(key, "windowMaximized", StringComparison.Ordinal))
                settings.WindowMaximized = value;
            else if (string.Equals(key, "dxvkVSync", StringComparison.Ordinal))
                settings.DxvkVSync = value;
            else if (string.Equals(key, "dxvkLowLatency", StringComparison.Ordinal))
                settings.DxvkLowLatency = value;
            else if (string.Equals(key, "discordPresence", StringComparison.Ordinal))
                settings.DiscordPresence = value;
            else if (string.Equals(key, "backupOnLaunch", StringComparison.Ordinal))
                settings.BackupOnLaunch = value;
        }

        private static int ParseCount(string value, int fallback)
        {
            int parsed;
            if (int.TryParse((value ?? "").Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsed) && parsed >= 0)
                return parsed;
            return fallback;
        }

        private static int ParseSigned(string value, int fallback)
        {
            int parsed;
            if (int.TryParse((value ?? "").Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        private static void AppendString(StringBuilder builder, string key, string value, bool comma)
        {
            builder.Append("  \"");
            builder.Append(key);
            builder.Append("\": \"");
            builder.Append(Escape(value));
            builder.Append('"');
            if (comma)
                builder.Append(',');
            builder.Append('\n');
        }

        private static void AppendBool(StringBuilder builder, string key, bool value, bool comma)
        {
            builder.Append("  \"");
            builder.Append(key);
            builder.Append("\": ");
            builder.Append(value ? "true" : "false");
            if (comma)
                builder.Append(',');
            builder.Append('\n');
        }

        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            var builder = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                switch (c)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (c < 0x20)
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(c);
                        break;
                }
            }

            return builder.ToString();
        }

        private sealed class JsonObjectParser
        {
            private readonly string _text;
            private int _index;

            public JsonObjectParser(string text)
            {
                _text = text ?? "";
                if (_text.Length > 0 && _text[0] == '\uFEFF')
                    _index = 1;
            }

            public char Peek
            {
                get { return _index < _text.Length ? _text[_index] : '\0'; }
            }

            public void SkipSpace()
            {
                while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
                    _index++;
            }

            public bool Try(char expected)
            {
                if (Peek != expected)
                    return false;
                _index++;
                return true;
            }

            public bool StartsWith(string token)
            {
                if (_index + token.Length > _text.Length)
                    return false;
                return string.CompareOrdinal(_text, _index, token, 0, token.Length) == 0;
            }

            public void Advance(int count)
            {
                _index += count;
            }

            public void SkipNumber()
            {
                if (Peek == '-')
                    _index++;
                var start = _index;
                while (_index < _text.Length && ("0123456789.+-eE".IndexOf(_text[_index]) >= 0))
                    _index++;
                if (_index == start)
                    throw new FormatException("Settings file has a value that is not supported.");
            }

            public string ReadString()
            {
                if (!Try('"'))
                    throw new FormatException("Settings file has a value that is not a string.");

                var builder = new StringBuilder();
                while (_index < _text.Length)
                {
                    var c = _text[_index++];
                    if (c == '"')
                        return builder.ToString();
                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    if (_index >= _text.Length)
                        break;

                    var escaped = _text[_index++];
                    switch (escaped)
                    {
                        case '"':
                        case '\\':
                        case '/':
                            builder.Append(escaped);
                            break;
                        case 'b':
                            builder.Append('\b');
                            break;
                        case 'f':
                            builder.Append('\f');
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        case 'u':
                            if (_index + 4 > _text.Length)
                                throw new FormatException("Settings file has a broken escape.");
                            var hex = _text.Substring(_index, 4);
                            _index += 4;
                            int code;
                            if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                throw new FormatException("Settings file has a broken escape.");
                            builder.Append((char)code);
                            break;
                        default:
                            throw new FormatException("Settings file has a broken escape.");
                    }
                }

                throw new FormatException("Settings file has an unterminated string.");
            }
        }
    }

    public sealed class JsonSettingsStore : ISettingsStore
    {
        private readonly string _path;

        public JsonSettingsStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Settings path is required.", "path");
            _path = path;
        }

        public string Path
        {
            get { return _path; }
        }

        public StoredSettings Load()
        {
            if (!File.Exists(_path))
                return StoredSettings.Missing();

            try
            {
                return LauncherSettingsJson.Parse(File.ReadAllText(_path));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return StoredSettings.Failed("Could not read settings: " + ex.Message);
            }
        }

        public void Save(LauncherSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");

            settings.IsolateFromOfficialUpdater = true;
            if (string.IsNullOrWhiteSpace(settings.LaunchExecutable))
                settings.LaunchExecutable = ClientFileNames.GameExecutable;

            var directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var json = LauncherSettingsJson.Serialize(settings);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(_path))
                File.Replace(temp, _path, null);
            else
                File.Move(temp, _path);
        }
    }
}
