using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using AORebirth.Launcher.Core.Performance;
using AORebirth.Launcher.Core.Settings;
using Microsoft.Win32;

namespace AORebirth.Launcher.Desktop
{
    sealed class OptimizeRequest
    {
        public bool Fps;
        public bool Memory;
        public bool FullscreenOptimizations;
        public bool Gpu;
        public bool GameMode;
        public bool Power;
        public bool Defender;
        public bool Graphics;
        public string Preset;
        public bool FpsDefaultOn;
    }

    sealed class OptimizeOutcome
    {
        public List<string> Lines = new List<string>();
        public string FrameRateCap;
    }

    static class WindowsOptimize
    {
        private const string CompatKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        private const string GameBarKey = @"Software\Microsoft\GameBar";
        private const string GpuKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

        public static OptimizeRequest Suggest(string frameRateCap)
        {
            var refresh = RefreshRates.Choose(WindowsDisplaySettings.CurrentRefreshHertz());
            var manual = RefreshRates.KeepManualCap(frameRateCap, refresh);
            return new OptimizeRequest
            {
                Fps = !manual,
                Memory = true,
                FullscreenOptimizations = true,
                Gpu = true,
                GameMode = true,
                Power = true,
                Defender = false,
                Graphics = true,
                Preset = AoGraphicsPresets.Performance,
                FpsDefaultOn = !manual
            };
        }

        public static string PrimaryVendor()
        {
            var detected = DetectAdapters();
            return detected.Count == 0 ? "Unknown" : GpuVendorTips.Classify(detected[0]);
        }

        public static string GpuTip()
        {
            var detected = DetectAdapters();
            if (detected.Count == 0)
                return GpuVendorTips.Recommendation("Unknown");
            var vendors = new List<string>();
            for (var i = 0; i < detected.Count; i++)
            {
                var vendor = GpuVendorTips.Classify(detected[i]);
                if (!vendors.Contains(vendor))
                    vendors.Add(vendor);
            }

            var text = new StringBuilder();
            text.Append("Detected: ");
            text.Append(string.Join(", ", detected.ToArray()));
            for (var i = 0; i < vendors.Count; i++)
            {
                text.Append(" ");
                text.Append(GpuVendorTips.Recommendation(vendors[i]));
            }

            return text.ToString();
        }

        public static OptimizeOutcome Apply(string clientDirectory, string frameRateCap, OptimizeRequest request)
        {
            var outcome = new OptimizeOutcome();
            if (request == null)
            {
                outcome.Lines.Add("Optimize was cancelled.");
                return outcome;
            }

            var state = OptimizeState.Load();
            state.ClientDirectory = clientDirectory ?? "";
            var exe = Path.Combine(state.ClientDirectory, "AnarchyOnline.exe");
            var refresh = RefreshRates.Choose(WindowsDisplaySettings.CurrentRefreshHertz());
            var confPath = string.IsNullOrWhiteSpace(clientDirectory) ? "" : Path.Combine(clientDirectory, "dxvk.conf");
            var conf = confPath.Length > 0 && File.Exists(confPath) ? File.ReadAllText(confPath) : "";
            var confDirty = false;

            if (request.Fps)
            {
                if (!DxvkInstallation.IsActive(clientDirectory) && confPath.Length == 0)
                    outcome.Lines.Add("FPS cap: skipped. Install DXVK first.");
                else if (!DxvkInstallation.IsActive(clientDirectory))
                    outcome.Lines.Add("FPS cap: skipped. Install DXVK first.");
                else
                {
                    if (!state.FpsApplied)
                        state.PreviousFrameRate = DxvkConfEditor.Get(conf, DxvkConfEditor.FrameRateKey);
                    conf = DxvkConfEditor.Set(conf, DxvkConfEditor.FrameRateKey, refresh.ToString(CultureInfo.InvariantCulture));
                    confDirty = true;
                    state.FpsApplied = true;
                    outcome.FrameRateCap = refresh.ToString(CultureInfo.InvariantCulture);
                    outcome.Lines.Add("FPS cap: set d3d9.maxFrameRate to " + outcome.FrameRateCap + ".");
                }
            }
            else
            {
                outcome.Lines.Add(RefreshRates.KeepManualCap(frameRateCap, refresh)
                    ? "FPS cap: kept your manual choice of " + frameRateCap + "."
                    : "FPS cap: left unchanged.");
            }

            if (request.Memory)
            {
                if (confPath.Length == 0)
                    outcome.Lines.Add("DXVK memory: skipped. Choose the client folder.");
                else
                {
                    if (!state.MemoryApplied)
                        state.PreviousConf = File.Exists(confPath) ? File.ReadAllText(confPath) : "";
                    conf = DxvkConfEditor.ApplyMemoryLimits(conf);
                    confDirty = true;
                    state.MemoryApplied = true;
                    outcome.Lines.Add("DXVK memory: set textureMemory 64, trackPipelineLifetime True, maxAvailableMemory 2048.");
                }
            }

            if (confDirty)
                File.WriteAllText(confPath, conf);

            if (request.FullscreenOptimizations)
            {
                if (!File.Exists(exe))
                    outcome.Lines.Add("Fullscreen optimizations: skipped. AnarchyOnline.exe was not found.");
                else
                {
                    string previous;
                    var existed = TryReadString(CompatKey, exe, out previous);
                    if (!state.CompatApplied)
                    {
                        state.CompatExisted = existed;
                        state.CompatPrevious = previous ?? "";
                    }

                    var next = AppCompatLayers.MergeFullscreenOptimizationOff(previous);
                    WriteString(CompatKey, exe, next);
                    state.CompatApplied = true;
                    outcome.Lines.Add("Fullscreen optimizations: off for AnarchyOnline.exe.");
                }
            }

            if (request.Gpu)
            {
                if (!File.Exists(exe))
                    outcome.Lines.Add("GPU preference: skipped. AnarchyOnline.exe was not found.");
                else
                {
                    string previous;
                    var existed = TryReadString(GpuKey, exe, out previous);
                    if (!state.GpuApplied)
                    {
                        state.GpuExisted = existed;
                        state.GpuPrevious = previous ?? "";
                    }

                    WriteString(GpuKey, exe, DirectXGpuPreference.Enable(previous));
                    state.GpuApplied = true;
                    outcome.Lines.Add("GPU preference: high performance.");
                }
            }

            if (request.GameMode)
            {
                int previous;
                var existed = TryReadDword(GameBarKey, "AutoGameModeEnabled", out previous);
                if (!state.GameModeApplied)
                {
                    state.GameModeExisted = existed;
                    state.GameModePrevious = previous;
                }

                WriteDword(GameBarKey, "AutoGameModeEnabled", 1);
                state.GameModeApplied = true;
                outcome.Lines.Add("Game Mode: on.");
            }

            if (request.Power)
            {
                var activeText = Run("powercfg", "/getactivescheme");
                var listText = Run("powercfg", "/list");
                var active = FirstGuid(activeText);
                var target = PowerPlanChoice.ChooseTarget(PowerPlanChoice.ReadGuids(listText));
                if (!PowerPlanChoice.ShouldSwitch(active))
                    outcome.Lines.Add("Power plan: already high performance.");
                else if (target.Length == 0)
                    outcome.Lines.Add("Power plan: skipped. High performance is not installed.");
                else
                {
                    if (!state.PowerApplied)
                        state.PowerPrevious = active;
                    var code = RunExit("powercfg", "/setactive " + target);
                    if (code != 0)
                        outcome.Lines.Add("Power plan: skipped. powercfg could not switch plans.");
                    else
                    {
                        state.PowerApplied = true;
                        outcome.Lines.Add("Power plan: switched to " + (target == PowerPlanChoice.Ultimate ? "Ultimate" : "High performance") + ".");
                    }
                }
            }

            if (request.Defender)
            {
                if (string.IsNullOrWhiteSpace(clientDirectory) || !Directory.Exists(clientDirectory))
                    outcome.Lines.Add("Defender exclusion: skipped. Choose the client folder.");
                else if (RunElevated(DefenderExclusion.AddArgument(clientDirectory)))
                {
                    state.DefenderApplied = true;
                    state.DefenderPath = clientDirectory;
                    outcome.Lines.Add("Defender exclusion: added for the game folder.");
                }
                else
                {
                    outcome.Lines.Add("Defender exclusion: skipped.");
                }
            }

            if (request.Graphics)
            {
                var prefs = AoPrefsService.ResolvePrefsXmlPath(clientDirectory);
                if (string.IsNullOrEmpty(prefs) || !File.Exists(prefs))
                    outcome.Lines.Add("Graphics preset: skipped. Prefs.xml was not found.");
                else
                {
                    var xml = File.ReadAllText(prefs);
                    if (!state.GraphicsApplied)
                    {
                        state.PrefsPath = prefs;
                        string raw;
                        state.StripExisted = AoPrefsService.TryReadRootValue(xml, "DisplayStripMIPs", out raw);
                        state.StripPrevious = raw ?? "";
                        state.AfExisted = AoPrefsService.TryReadRootValue(xml, "DisplayAnisotropicQuality", out raw);
                        state.AfPrevious = raw ?? "";
                        state.FxaaExisted = AoPrefsService.TryReadRootValue(xml, "DisplayFXAAMode", out raw);
                        state.FxaaPrevious = raw ?? "";
                    }

                    BackupOnce(prefs);
                    File.WriteAllText(prefs, AoGraphicsPresets.Apply(xml, request.Preset));
                    state.GraphicsApplied = true;
                    outcome.Lines.Add("Graphics preset: " + AoGraphicsPresets.Normalize(request.Preset)
                        + " (DisplayStripMIPs, DisplayAnisotropicQuality, DisplayFXAAMode).");
                }
            }

            state.Save();
            return outcome;
        }

        public static OptimizeOutcome Restore()
        {
            var outcome = new OptimizeOutcome();
            var state = OptimizeState.Load();
            if (!state.Any)
            {
                outcome.Lines.Add("Nothing to restore.");
                return outcome;
            }

            var client = state.ClientDirectory ?? "";
            var exe = Path.Combine(client, "AnarchyOnline.exe");
            if (state.FpsApplied || state.MemoryApplied)
            {
                var path = Path.Combine(client, "dxvk.conf");
                if (client.Length == 0)
                    outcome.Lines.Add("DXVK settings: skipped. The client folder is unknown.");
                else
                {
                    var text = File.Exists(path) ? File.ReadAllText(path) : "";
                    if (state.MemoryApplied && state.PreviousConf != null)
                        text = state.PreviousConf;
                    if (state.FpsApplied)
                    {
                        text = string.IsNullOrEmpty(state.PreviousFrameRate)
                            ? DxvkConfEditor.Remove(text, DxvkConfEditor.FrameRateKey)
                            : DxvkConfEditor.Set(text, DxvkConfEditor.FrameRateKey, state.PreviousFrameRate);
                    }

                    File.WriteAllText(path, text);
                    if (state.FpsApplied)
                        outcome.FrameRateCap = string.IsNullOrEmpty(state.PreviousFrameRate) ? "Unlimited" : state.PreviousFrameRate;
                    outcome.Lines.Add("DXVK settings: restored.");
                }
            }

            if (state.CompatApplied)
                RestoreValue(CompatKey, exe, state.CompatExisted, state.CompatPrevious, outcome, "Fullscreen optimizations");
            if (state.GpuApplied)
                RestoreValue(GpuKey, exe, state.GpuExisted, state.GpuPrevious, outcome, "GPU preference");
            if (state.GameModeApplied)
            {
                if (state.GameModeExisted)
                    WriteDword(GameBarKey, "AutoGameModeEnabled", state.GameModePrevious);
                else
                    DeleteValue(GameBarKey, "AutoGameModeEnabled");
                outcome.Lines.Add("Game Mode: restored.");
            }

            if (state.PowerApplied && !string.IsNullOrEmpty(state.PowerPrevious))
            {
                var code = RunExit("powercfg", "/setactive " + state.PowerPrevious);
                outcome.Lines.Add(code == 0 ? "Power plan: restored." : "Power plan: skipped. powercfg could not restore it.");
            }

            if (state.DefenderApplied && !string.IsNullOrEmpty(state.DefenderPath))
            {
                outcome.Lines.Add(RunElevated(DefenderExclusion.RemoveArgument(state.DefenderPath))
                    ? "Defender exclusion: removed."
                    : "Defender exclusion: skipped.");
            }

            if (state.GraphicsApplied && !string.IsNullOrEmpty(state.PrefsPath) && File.Exists(state.PrefsPath))
            {
                var xml = File.ReadAllText(state.PrefsPath);
                xml = RestorePref(xml, "DisplayStripMIPs", state.StripExisted, state.StripPrevious);
                xml = RestorePref(xml, "DisplayAnisotropicQuality", state.AfExisted, state.AfPrevious);
                xml = RestorePref(xml, "DisplayFXAAMode", state.FxaaExisted, state.FxaaPrevious);
                File.WriteAllText(state.PrefsPath, xml);
                outcome.Lines.Add("Graphics preset: restored.");
            }

            OptimizeState.Clear();
            return outcome;
        }

        private static string RestorePref(string xml, string name, bool existed, string previous)
        {
            if (!existed)
                return AoPrefsService.RemoveRootValue(xml, name);
            return AoPrefsService.SetRootValues(xml, new[] { name }, new[] { previous ?? "" });
        }

        private static void RestoreValue(string keyPath, string valueName, bool existed, string previous, OptimizeOutcome outcome, string label)
        {
            if (!existed)
                DeleteValue(keyPath, valueName);
            else
                WriteString(keyPath, valueName, previous ?? "");
            outcome.Lines.Add(label + ": restored.");
        }

        private static List<string> DetectAdapters()
        {
            var names = new List<string>();
            try
            {
                var text = Run("powershell.exe", "-NoProfile -Command \"Get-CimInstance Win32_VideoController | Select-Object -ExpandProperty Name\"");
                var lines = (text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].Trim();
                    if (line.Length > 0)
                        names.Add(line);
                }
            }
            catch (Exception)
            {
            }

            if (names.Count > 0)
                return names;

            try
            {
                using (var parent = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e100-0298-08002be10318}"))
                {
                    if (parent == null)
                        return names;
                    var subs = parent.GetSubKeyNames();
                    for (var i = 0; i < subs.Length; i++)
                    {
                        using (var key = parent.OpenSubKey(subs[i]))
                        {
                            var desc = key == null ? null : key.GetValue("DriverDesc") as string;
                            if (!string.IsNullOrWhiteSpace(desc))
                                names.Add(desc);
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            return names;
        }

        private static bool TryReadString(string keyPath, string valueName, out string value)
        {
            value = "";
            using (var key = Registry.CurrentUser.OpenSubKey(keyPath, false))
            {
                if (key == null)
                    return false;
                var raw = key.GetValue(valueName) as string;
                if (raw == null)
                    return false;
                value = raw;
                return true;
            }
        }

        private static void WriteString(string keyPath, string valueName, string value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(keyPath))
                key.SetValue(valueName, value ?? "");
        }

        private static bool TryReadDword(string keyPath, string valueName, out int value)
        {
            value = 0;
            using (var key = Registry.CurrentUser.OpenSubKey(keyPath, false))
            {
                if (key == null)
                    return false;
                var raw = key.GetValue(valueName);
                if (raw == null)
                    return false;
                value = Convert.ToInt32(raw, CultureInfo.InvariantCulture);
                return true;
            }
        }

        private static void WriteDword(string keyPath, string valueName, int value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(keyPath))
                key.SetValue(valueName, value, RegistryValueKind.DWord);
        }

        private static void DeleteValue(string keyPath, string valueName)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(keyPath, true))
            {
                if (key != null)
                    key.DeleteValue(valueName, false);
            }
        }

        private static void BackupOnce(string path)
        {
            var backup = path + ".bak";
            if (!File.Exists(backup))
                File.Copy(path, backup, false);
        }

        private static string Run(string file, string arguments)
        {
            var info = new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };
            using (var process = Process.Start(info))
            {
                if (process == null)
                    return "";
                var text = process.StandardOutput.ReadToEnd();
                process.WaitForExit(8000);
                return text ?? "";
            }
        }

        private static int RunExit(string file, string arguments)
        {
            var info = new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var process = Process.Start(info))
            {
                if (process == null)
                    return 1;
                process.WaitForExit(8000);
                return process.ExitCode;
            }
        }

        private static bool RunElevated(string arguments)
        {
            try
            {
                var info = new ProcessStartInfo("powershell.exe", arguments)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var process = Process.Start(info))
                {
                    if (process == null)
                        return false;
                    if (!process.WaitForExit(30000))
                        return false;
                    return process.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string FirstGuid(string text)
        {
            var guids = PowerPlanChoice.ReadGuids(text);
            return guids.Count == 0 ? "" : guids[0];
        }
    }

    sealed class OptimizeState
    {
        public string ClientDirectory = "";
        public bool FpsApplied;
        public string PreviousFrameRate = "";
        public bool MemoryApplied;
        public string PreviousConf;
        public bool CompatApplied;
        public bool CompatExisted;
        public string CompatPrevious = "";
        public bool GpuApplied;
        public bool GpuExisted;
        public string GpuPrevious = "";
        public bool GameModeApplied;
        public bool GameModeExisted;
        public int GameModePrevious;
        public bool PowerApplied;
        public string PowerPrevious = "";
        public bool DefenderApplied;
        public string DefenderPath = "";
        public bool GraphicsApplied;
        public string PrefsPath = "";
        public bool StripExisted;
        public string StripPrevious = "";
        public bool AfExisted;
        public string AfPrevious = "";
        public bool FxaaExisted;
        public string FxaaPrevious = "";

        public bool Any
        {
            get
            {
                return FpsApplied || MemoryApplied || CompatApplied || GpuApplied || GameModeApplied || PowerApplied || DefenderApplied || GraphicsApplied;
            }
        }

        public static OptimizeState Load()
        {
            var state = new OptimizeState();
            var path = PathFor();
            if (!File.Exists(path))
                return state;
            var lines = File.ReadAllLines(path);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var split = line.IndexOf('=');
                if (split <= 0)
                    continue;
                var key = line.Substring(0, split);
                var value = Unescape(line.Substring(split + 1));
                if (key == "client")
                    state.ClientDirectory = value;
                else if (key == "fps")
                    state.FpsApplied = value == "1";
                else if (key == "fpsPrev")
                    state.PreviousFrameRate = value;
                else if (key == "mem")
                    state.MemoryApplied = value == "1";
                else if (key == "conf")
                    state.PreviousConf = value;
                else if (key == "compat")
                    state.CompatApplied = value == "1";
                else if (key == "compatExisted")
                    state.CompatExisted = value == "1";
                else if (key == "compatPrev")
                    state.CompatPrevious = value;
                else if (key == "gpu")
                    state.GpuApplied = value == "1";
                else if (key == "gpuExisted")
                    state.GpuExisted = value == "1";
                else if (key == "gpuPrev")
                    state.GpuPrevious = value;
                else if (key == "game")
                    state.GameModeApplied = value == "1";
                else if (key == "gameExisted")
                    state.GameModeExisted = value == "1";
                else if (key == "gamePrev")
                    int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out state.GameModePrevious);
                else if (key == "power")
                    state.PowerApplied = value == "1";
                else if (key == "powerPrev")
                    state.PowerPrevious = value;
                else if (key == "defender")
                    state.DefenderApplied = value == "1";
                else if (key == "defenderPath")
                    state.DefenderPath = value;
                else if (key == "graphics")
                    state.GraphicsApplied = value == "1";
                else if (key == "prefs")
                    state.PrefsPath = value;
                else if (key == "stripExisted")
                    state.StripExisted = value == "1";
                else if (key == "stripPrev")
                    state.StripPrevious = value;
                else if (key == "afExisted")
                    state.AfExisted = value == "1";
                else if (key == "afPrev")
                    state.AfPrevious = value;
                else if (key == "fxaaExisted")
                    state.FxaaExisted = value == "1";
                else if (key == "fxaaPrev")
                    state.FxaaPrevious = value;
            }

            return state;
        }

        public void Save()
        {
            var path = PathFor();
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var lines = new[]
            {
                "client=" + Escape(ClientDirectory),
                "fps=" + (FpsApplied ? "1" : "0"),
                "fpsPrev=" + Escape(PreviousFrameRate),
                "mem=" + (MemoryApplied ? "1" : "0"),
                "conf=" + Escape(PreviousConf),
                "compat=" + (CompatApplied ? "1" : "0"),
                "compatExisted=" + (CompatExisted ? "1" : "0"),
                "compatPrev=" + Escape(CompatPrevious),
                "gpu=" + (GpuApplied ? "1" : "0"),
                "gpuExisted=" + (GpuExisted ? "1" : "0"),
                "gpuPrev=" + Escape(GpuPrevious),
                "game=" + (GameModeApplied ? "1" : "0"),
                "gameExisted=" + (GameModeExisted ? "1" : "0"),
                "gamePrev=" + GameModePrevious.ToString(CultureInfo.InvariantCulture),
                "power=" + (PowerApplied ? "1" : "0"),
                "powerPrev=" + Escape(PowerPrevious),
                "defender=" + (DefenderApplied ? "1" : "0"),
                "defenderPath=" + Escape(DefenderPath),
                "graphics=" + (GraphicsApplied ? "1" : "0"),
                "prefs=" + Escape(PrefsPath),
                "stripExisted=" + (StripExisted ? "1" : "0"),
                "stripPrev=" + Escape(StripPrevious),
                "afExisted=" + (AfExisted ? "1" : "0"),
                "afPrev=" + Escape(AfPrevious),
                "fxaaExisted=" + (FxaaExisted ? "1" : "0"),
                "fxaaPrev=" + Escape(FxaaPrevious)
            };
            File.WriteAllLines(path, lines);
        }

        public static void Clear()
        {
            var path = PathFor();
            if (File.Exists(path))
                File.Delete(path);
        }

        private static string PathFor()
        {
            var settings = LauncherSettingsPaths.Resolve();
            var directory = Path.GetDirectoryName(settings);
            if (string.IsNullOrEmpty(directory))
                directory = ".";
            return Path.Combine(directory, "optimize-state.txt");
        }

        private static string Escape(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        private static string Unescape(string value)
        {
            return (value ?? "").Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\\", "\\");
        }
    }

    sealed class OptimizeDialog : Window
    {
        private readonly CheckBox _fps;
        private readonly CheckBox _memory;
        private readonly CheckBox _compat;
        private readonly CheckBox _gpu;
        private readonly CheckBox _game;
        private readonly CheckBox _power;
        private readonly CheckBox _defender;
        private readonly CheckBox _graphics;
        private readonly ComboBox _preset;
        public bool Accepted;

        public OptimizeDialog(OptimizeRequest suggestion, int refresh)
        {
            Title = "Optimize this PC";
            Width = 560;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0E, 0x13, 0x20));
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xCF, 0xD8, 0xE8));
            ResizeMode = ResizeMode.NoResize;
            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(new TextBlock
            {
                Text = "Untick anything you do not want. Each change is backed up and Restore defaults puts it back.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });
            _fps = Box("FPS cap: set DXVK d3d9.maxFrameRate to " + refresh + " (the active monitor). Unlimited FPS stutters on this engine.", suggestion.Fps);
            _memory = Box("32-bit DXVK memory: d3d9.textureMemory = 64, dxvk.trackPipelineLifetime = True, d3d9.maxAvailableMemory = 2048.", suggestion.Memory);
            _compat = Box("Turn off fullscreen optimizations for AnarchyOnline.exe. Existing compatibility flags are kept.", suggestion.FullscreenOptimizations);
            _gpu = Box("Prefer the high-performance GPU for AnarchyOnline.exe.", suggestion.Gpu);
            _game = Box("Turn Windows Game Mode on.", suggestion.GameMode);
            _power = Box("If the power plan is Balanced or Power saver, switch to Ultimate Performance when it exists, otherwise High performance.", suggestion.Power);
            _defender = Box("Add a Windows Defender exclusion for the game folder. This asks for administrator approval. Decline or a third-party antivirus is reported as skipped.", suggestion.Defender);
            _graphics = Box("Graphics preset in Prefs.xml. Changes DisplayStripMIPs, DisplayAnisotropicQuality, and DisplayFXAAMode only.", suggestion.Graphics);
            root.Children.Add(_fps);
            root.Children.Add(_memory);
            root.Children.Add(_compat);
            root.Children.Add(_gpu);
            root.Children.Add(_game);
            root.Children.Add(_power);
            root.Children.Add(_defender);
            root.Children.Add(_graphics);
            _preset = new ComboBox { Margin = new Thickness(24, 4, 0, 8), SelectedIndex = 0 };
            _preset.Items.Add("Performance");
            _preset.Items.Add("Balanced");
            _preset.Items.Add("Quality");
            root.Children.Add(_preset);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var apply = new Button { Content = "Apply", Width = 96, Height = 32, Margin = new Thickness(0, 8, 8, 0), IsDefault = true };
            var cancel = new Button { Content = "Cancel", Width = 96, Height = 32, Margin = new Thickness(0, 8, 0, 0), IsCancel = true };
            apply.Click += delegate { Accepted = true; DialogResult = true; };
            cancel.Click += delegate { DialogResult = false; };
            buttons.Children.Add(apply);
            buttons.Children.Add(cancel);
            root.Children.Add(buttons);
            Content = root;
        }

        public OptimizeRequest Read()
        {
            return new OptimizeRequest
            {
                Fps = _fps.IsChecked == true,
                Memory = _memory.IsChecked == true,
                FullscreenOptimizations = _compat.IsChecked == true,
                Gpu = _gpu.IsChecked == true,
                GameMode = _game.IsChecked == true,
                Power = _power.IsChecked == true,
                Defender = _defender.IsChecked == true,
                Graphics = _graphics.IsChecked == true,
                Preset = _preset.SelectedItem as string
            };
        }

        private static CheckBox Box(string text, bool ticked)
        {
            return new CheckBox
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 480 },
                IsChecked = ticked,
                Margin = new Thickness(0, 0, 0, 8),
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xCF, 0xD8, 0xE8))
            };
        }
    }
}
