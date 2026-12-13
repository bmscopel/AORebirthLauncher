using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AORebirth.Launcher.Core.Performance
{
    public sealed class AoDisplaySettings
    {
        public const string ModeBorderless = "Borderless Windowed";
        public const string ModeFullscreen = "Fullscreen";
        public const string ModeWindowed = "Windowed";

        public int DisplayWidth { get; set; }

        public int DisplayHeight { get; set; }

        public bool DisplayFullscreen { get; set; }

        public bool DisplayBorderless { get; set; }

        public int DisplayFXAAMode { get; set; }

        public int DisplayAnisotropicQuality { get; set; }

        public int PlayIntro { get; set; }

        public string GuiName { get; set; }

        public static AoDisplaySettings CreateDefault()
        {
            return new AoDisplaySettings
            {
                DisplayWidth = 1024,
                DisplayHeight = 768,
                DisplayFullscreen = true,
                DisplayBorderless = false,
                DisplayFXAAMode = 2,
                DisplayAnisotropicQuality = 16,
                PlayIntro = 1,
                GuiName = "Default"
            };
        }

        public string Mode
        {
            get
            {
                if (DisplayBorderless && !DisplayFullscreen)
                    return ModeBorderless;
                if (DisplayFullscreen)
                    return ModeFullscreen;
                return ModeWindowed;
            }
        }

        public void SetMode(string mode)
        {
            if (string.Equals(mode, ModeFullscreen, StringComparison.OrdinalIgnoreCase))
            {
                DisplayFullscreen = true;
                DisplayBorderless = false;
                return;
            }

            if (string.Equals(mode, ModeWindowed, StringComparison.OrdinalIgnoreCase))
            {
                DisplayFullscreen = false;
                DisplayBorderless = false;
                return;
            }

            DisplayFullscreen = false;
            DisplayBorderless = true;
        }

        public string BadgeText()
        {
            var mode = Mode == ModeBorderless ? "Borderless" : Mode;
            return DisplayWidth.ToString(CultureInfo.InvariantCulture)
                + "×"
                + DisplayHeight.ToString(CultureInfo.InvariantCulture)
                + " · "
                + mode;
        }

        public AoDisplaySettings Clone()
        {
            return new AoDisplaySettings
            {
                DisplayWidth = DisplayWidth,
                DisplayHeight = DisplayHeight,
                DisplayFullscreen = DisplayFullscreen,
                DisplayBorderless = DisplayBorderless,
                DisplayFXAAMode = DisplayFXAAMode,
                DisplayAnisotropicQuality = DisplayAnisotropicQuality,
                PlayIntro = PlayIntro,
                GuiName = GuiName ?? ""
            };
        }
    }

    public sealed class DisplayResolution
    {
        public int Width { get; set; }

        public int Height { get; set; }

        public bool Native { get; set; }

        public string Label
        {
            get
            {
                var text = Width.ToString(CultureInfo.InvariantCulture)
                    + " × "
                    + Height.ToString(CultureInfo.InvariantCulture);
                return Native ? text + " (Native)" : text;
            }
        }

        public override string ToString()
        {
            return Label;
        }
    }

    public static class DisplayResolutions
    {
        public static IReadOnlyList<DisplayResolution> Common()
        {
            return new DisplayResolution[]
            {
                Pair(3440, 1440),
                Pair(2560, 1440),
                Pair(2560, 1080),
                Pair(1920, 1080),
                Pair(1600, 900),
                Pair(1280, 720)
            };
        }

        public static IReadOnlyList<DisplayResolution> Merge(
            IEnumerable<DisplayResolution> detected,
            int nativeWidth,
            int nativeHeight,
            int prefsWidth,
            int prefsHeight)
        {
            var unique = new List<DisplayResolution>();
            Add(unique, detected);
            Add(unique, Common());
            if (prefsWidth > 0 && prefsHeight > 0)
                AddOne(unique, prefsWidth, prefsHeight);

            var nativeIndex = -1;
            for (var i = 0; i < unique.Count; i++)
            {
                if (unique[i].Width == nativeWidth && unique[i].Height == nativeHeight && nativeWidth > 0)
                {
                    unique[i].Native = true;
                    nativeIndex = i;
                    break;
                }
            }

            unique.Sort(CompareDescending);
            if (nativeIndex >= 0)
            {
                DisplayResolution native = null;
                for (var i = 0; i < unique.Count; i++)
                {
                    if (unique[i].Native)
                    {
                        native = unique[i];
                        unique.RemoveAt(i);
                        break;
                    }
                }

                if (native != null)
                    unique.Insert(0, native);
            }

            return unique;
        }

        private static int CompareDescending(DisplayResolution left, DisplayResolution right)
        {
            var width = right.Width.CompareTo(left.Width);
            return width != 0 ? width : right.Height.CompareTo(left.Height);
        }

        private static DisplayResolution Pair(int width, int height)
        {
            return new DisplayResolution { Width = width, Height = height };
        }

        private static void Add(List<DisplayResolution> unique, IEnumerable<DisplayResolution> source)
        {
            if (source == null)
                return;
            foreach (var item in source)
            {
                if (item == null)
                    continue;
                AddOne(unique, item.Width, item.Height);
            }
        }

        private static void AddOne(List<DisplayResolution> unique, int width, int height)
        {
            if (width <= 0 || height <= 0)
                return;
            for (var i = 0; i < unique.Count; i++)
            {
                if (unique[i].Width == width && unique[i].Height == height)
                    return;
            }

            unique.Add(new DisplayResolution { Width = width, Height = height });
        }
    }

    public static class AoPrefsService
    {
        public static string FindPrefsXmlPath(string clientDirectory)
        {
            return FindPrefsXmlPath(clientDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        }

        public static string FindPrefsXmlPath(string clientDirectory, string localAppData)
        {
            var portable = PortablePrefsPath(clientDirectory);
            if (portable.Length > 0 && File.Exists(portable))
                return portable;

            var matches = FindAccountPrefs(clientDirectory, localAppData);
            return matches.Count == 0 ? "" : matches[0];
        }

        public static string ResolvePrefsXmlPath(string clientDirectory)
        {
            return ResolvePrefsXmlPath(clientDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        }

        public static string ResolvePrefsXmlPath(string clientDirectory, string localAppData)
        {
            var found = FindPrefsXmlPath(clientDirectory, localAppData);
            if (found.Length > 0)
                return found;
            if (string.IsNullOrWhiteSpace(clientDirectory))
                return "";

            var folderName = ClientFolderName(clientDirectory);
            var accountRoot = AccountRoot(localAppData);
            if (folderName.Length > 0 && Directory.Exists(accountRoot))
            {
                var hashes = Directory.GetDirectories(accountRoot);
                if (hashes.Length > 0)
                {
                    Array.Sort(hashes, delegate (string left, string right)
                    {
                        return Directory.GetLastWriteTimeUtc(right).CompareTo(Directory.GetLastWriteTimeUtc(left));
                    });
                    return Path.Combine(hashes[0], folderName, "Prefs", "Prefs.xml");
                }
            }

            return PortablePrefsPath(clientDirectory);
        }

        public static AoDisplaySettings ReadDisplaySettings(string prefsXmlPath)
        {
            var settings = AoDisplaySettings.CreateDefault();
            if (string.IsNullOrWhiteSpace(prefsXmlPath) || !File.Exists(prefsXmlPath))
                return settings;

            string xml = ReadText(prefsXmlPath);
            string raw;
            if (PrefsXmlEditor.TryGetRootValue(xml, "DisplayWidth", out raw))
                settings.DisplayWidth = ParseInt(raw, settings.DisplayWidth);
            if (PrefsXmlEditor.TryGetRootValue(xml, "DisplayHeight", out raw))
                settings.DisplayHeight = ParseInt(raw, settings.DisplayHeight);
            if (PrefsXmlEditor.TryGetRootValue(xml, "DisplayFullscreen", out raw))
                settings.DisplayFullscreen = ParseBool(raw, settings.DisplayFullscreen);
            if (PrefsXmlEditor.TryGetRootValue(xml, "DisplayBorderless", out raw))
                settings.DisplayBorderless = ParseBool(raw, settings.DisplayBorderless);
            if (PrefsXmlEditor.TryGetRootValue(xml, "DisplayFXAAMode", out raw))
                settings.DisplayFXAAMode = ParseInt(raw, settings.DisplayFXAAMode);
            if (PrefsXmlEditor.TryGetRootValue(xml, "DisplayAnisotropicQuality", out raw))
                settings.DisplayAnisotropicQuality = ParseInt(raw, settings.DisplayAnisotropicQuality);
            if (PrefsXmlEditor.TryGetRootValue(xml, "PlayIntro", out raw))
                settings.PlayIntro = ParseInt(raw, settings.PlayIntro);
            if (PrefsXmlEditor.TryGetRootValue(xml, "GUIName", out raw))
                settings.GuiName = DecodeGuiName(raw);
            return settings;
        }

        public static string SetRootValues(string xml, string[] names, string[] values)
        {
            return PrefsXmlEditor.SetRootValues(xml, names, values);
        }

        public static string RemoveRootValue(string xml, string name)
        {
            return PrefsXmlEditor.RemoveRootValue(xml, name);
        }

        public static bool TryReadRootValue(string xml, string name, out string raw)
        {
            return PrefsXmlEditor.TryGetRootValue(xml, name, out raw);
        }

        public static void WriteDisplaySettings(string prefsXmlPath, AoDisplaySettings settings)
        {
            WriteDisplaySettings(prefsXmlPath, settings, null, null);
        }

        public static void WriteDisplaySettings(string prefsXmlPath, AoDisplaySettings settings, string clientDirectory, string localAppData)
        {
            if (string.IsNullOrWhiteSpace(prefsXmlPath))
                throw new ArgumentException("Prefs.xml path is required.", "prefsXmlPath");
            if (settings == null)
                settings = AoDisplaySettings.CreateDefault();

            var directory = Path.GetDirectoryName(prefsXmlPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            if (!File.Exists(prefsXmlPath))
            {
                File.WriteAllText(prefsXmlPath, PrefsXmlEditor.CreateDocument(settings), new UTF8Encoding(false));
                return;
            }

            var current = ReadDisplaySettings(prefsXmlPath);
            settings.GuiName = ResolveGuiName(current.GuiName, settings.GuiName, ListAvailableGuiSkins(clientDirectory, localAppData));

            var backup = prefsXmlPath + ".bak";
            if (!File.Exists(backup))
                File.Copy(prefsXmlPath, backup, false);

            var encoding = DetectEncoding(prefsXmlPath);
            var xml = ReadText(prefsXmlPath);
            xml = PrefsXmlEditor.Apply(xml, settings);
            File.WriteAllText(prefsXmlPath, xml, encoding);
        }

        public static string ResolveGuiName(string current, string proposed, IReadOnlyList<string> available)
        {
            var next = string.IsNullOrWhiteSpace(proposed) ? "Default" : proposed.Trim();
            var existing = DecodeGuiName(current);
            if (!string.Equals(next, "Default", StringComparison.OrdinalIgnoreCase))
                return next;
            if (string.Equals(existing, "Default", StringComparison.OrdinalIgnoreCase))
                return "Default";
            if (ContainsSkin(available, existing))
                return "Default";
            return existing;
        }

        public static IReadOnlyList<string> ListAvailableGuiSkins(string clientDirectory)
        {
            return ListAvailableGuiSkins(clientDirectory, null);
        }

        public static IReadOnlyList<string> ListAvailableGuiSkins(string clientDirectory, string localAppData)
        {
            var names = new List<string>();
            names.Add("Default");
            var found = new List<string>();
            if (!string.IsNullOrWhiteSpace(clientDirectory))
            {
                AddGuiFolders(found, Path.Combine(clientDirectory, "cd_image", "gui"));
                AddGuiFolders(found, Path.Combine(clientDirectory, "cd_image", "Gui"));
            }

            var folderName = ClientFolderName(clientDirectory);
            var accountRoot = AccountRoot(localAppData);
            if (folderName.Length > 0 && Directory.Exists(accountRoot))
            {
                var hashes = Directory.GetDirectories(accountRoot);
                for (var i = 0; i < hashes.Length; i++)
                {
                    var install = Path.Combine(hashes[i], folderName);
                    AddGuiFolders(found, Path.Combine(install, "Gui"));
                    AddGuiFolders(found, Path.Combine(install, "gui"));
                }
            }

            found.Sort(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < found.Count; i++)
            {
                if (!ContainsSkin(names, found[i]))
                    names.Add(found[i]);
            }

            return names;
        }

        private static void AddGuiFolders(List<string> found, string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return;
            string[] directories;
            try
            {
                directories = Directory.GetDirectories(directory);
            }
            catch (IOException)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }

            for (var i = 0; i < directories.Length; i++)
            {
                var name = Path.GetFileName(directories[i]);
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                if (string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!ContainsSkin(found, name))
                    found.Add(name);
            }
        }

        private static bool ContainsSkin(IReadOnlyList<string> names, string name)
        {
            if (names == null || string.IsNullOrWhiteSpace(name))
                return false;
            for (var i = 0; i < names.Count; i++)
            {
                if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static List<string> FindAccountPrefs(string clientDirectory, string localAppData)
        {
            var matches = new List<string>();
            var folderName = ClientFolderName(clientDirectory);
            var accountRoot = AccountRoot(localAppData);
            if (folderName.Length == 0 || !Directory.Exists(accountRoot))
                return matches;

            var hashes = Directory.GetDirectories(accountRoot);
            for (var i = 0; i < hashes.Length; i++)
            {
                var clientFolders = Directory.GetDirectories(hashes[i]);
                for (var j = 0; j < clientFolders.Length; j++)
                {
                    if (!string.Equals(Path.GetFileName(clientFolders[j]), folderName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var candidate = Path.Combine(clientFolders[j], "Prefs", "Prefs.xml");
                    if (File.Exists(candidate))
                        matches.Add(candidate);
                }
            }

            matches.Sort(delegate (string left, string right)
            {
                var time = File.GetLastWriteTimeUtc(right).CompareTo(File.GetLastWriteTimeUtc(left));
                return time != 0 ? time : string.Compare(right, left, StringComparison.OrdinalIgnoreCase);
            });
            return matches;
        }

        private static string PortablePrefsPath(string clientDirectory)
        {
            if (string.IsNullOrWhiteSpace(clientDirectory))
                return "";
            return Path.Combine(clientDirectory.Trim(), "Prefs", "Prefs.xml");
        }

        private static string AccountRoot(string localAppData)
        {
            if (string.IsNullOrWhiteSpace(localAppData))
                return "";
            return Path.Combine(localAppData, "Funcom", "Anarchy Online");
        }

        private static string ClientFolderName(string clientDirectory)
        {
            if (string.IsNullOrWhiteSpace(clientDirectory))
                return "";
            var trimmed = clientDirectory.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var name = Path.GetFileName(trimmed);
            return name ?? "";
        }

        private static int ParseInt(string raw, int fallback)
        {
            int parsed;
            if (int.TryParse((raw ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        private static bool ParseBool(string raw, bool fallback)
        {
            if (string.Equals((raw ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals((raw ?? "").Trim(), "false", StringComparison.OrdinalIgnoreCase))
                return false;
            return fallback;
        }

        internal static string DecodeGuiName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "Default";
            var text = raw.Replace("&quot;", "\"").Replace("&amp;", "&").Replace("&apos;", "'").Trim();
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
                text = text.Substring(1, text.Length - 2).Trim();
            return text.Length == 0 ? "Default" : text;
        }

        internal static string EncodeGuiName(string name)
        {
            var clean = string.IsNullOrWhiteSpace(name) ? "Default" : name.Trim();
            if (clean.Length >= 2 && clean[0] == '"' && clean[clean.Length - 1] == '"')
                clean = clean.Substring(1, clean.Length - 2).Trim();
            clean = clean.Replace("&", "&amp;").Replace("\"", "").Replace("'", "");
            if (clean.Length == 0)
                clean = "Default";
            return "&quot;" + clean + "&quot;";
        }

        private static string ReadText(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                return reader.ReadToEnd();
        }

        private static Encoding DetectEncoding(string path)
        {
            var bom = new byte[3];
            using (var stream = File.OpenRead(path))
            {
                var read = stream.Read(bom, 0, bom.Length);
                if (read >= 2 && bom[0] == 0xFF && bom[1] == 0xFE)
                    return Encoding.Unicode;
                if (read >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
                    return new UTF8Encoding(true);
            }

            return new UTF8Encoding(false);
        }
    }

    static class PrefsXmlEditor
    {
        private static readonly string[] Keys = new string[]
        {
            "DisplayWidth",
            "DisplayHeight",
            "DisplayFullscreen",
            "DisplayBorderless",
            "DisplayFXAAMode",
            "DisplayAnisotropicQuality",
            "PlayIntro",
            "GUIName"
        };

        public static bool TryGetRootValue(string xml, string name, out string raw)
        {
            raw = "";
            ValueSpan span;
            if (!TryFindRootValue(xml ?? "", name, out span))
                return false;
            raw = xml.Substring(span.ValueStart, span.ValueLength);
            return true;
        }

        public static string Apply(string xml, AoDisplaySettings settings)
        {
            if (xml == null)
                xml = "";
            var edits = new List<ValueEdit>();
            var missing = new List<string>();
            for (var i = 0; i < Keys.Length; i++)
            {
                ValueSpan span;
                var formatted = Format(Keys[i], settings);
                if (!TryFindRootValue(xml, Keys[i], out span))
                {
                    missing.Add(Keys[i]);
                    continue;
                }

                var current = xml.Substring(span.ValueStart, span.ValueLength);
                if (string.Equals(current, formatted, StringComparison.Ordinal))
                    continue;
                edits.Add(new ValueEdit(span.ValueStart, span.ValueLength, formatted));
            }

            edits.Sort(delegate (ValueEdit left, ValueEdit right)
            {
                return right.Start.CompareTo(left.Start);
            });
            for (var i = 0; i < edits.Count; i++)
            {
                var edit = edits[i];
                xml = xml.Substring(0, edit.Start) + edit.Text + xml.Substring(edit.Start + edit.Length);
            }

            if (missing.Count == 0)
                return xml;

            var close = FindRootClose(xml);
            if (close < 0)
                throw new InvalidDataException("Prefs.xml has no </Root> element.");

            var newline = xml.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            var indent = DetectIndent(xml);
            var inserted = new StringBuilder();
            if (close > 0 && xml[close - 1] != '\n')
                inserted.Append(newline);
            for (var i = 0; i < missing.Count; i++)
            {
                inserted.Append(indent);
                inserted.Append(RenderLine(missing[i], Format(missing[i], settings)));
                inserted.Append(newline);
            }

            return xml.Substring(0, close) + inserted.ToString() + xml.Substring(close);
        }

        internal static string SetRootValues(string xml, string[] names, string[] values)
        {
            if (names == null || values == null || names.Length != values.Length)
                throw new ArgumentException("Names and values must match.");
            if (xml == null)
                xml = "";
            var edits = new List<ValueEdit>();
            var missingNames = new List<string>();
            var missingValues = new List<string>();
            for (var i = 0; i < names.Length; i++)
            {
                ValueSpan span;
                if (!TryFindRootValue(xml, names[i], out span))
                {
                    missingNames.Add(names[i]);
                    missingValues.Add(values[i] ?? "");
                    continue;
                }

                var current = xml.Substring(span.ValueStart, span.ValueLength);
                if (string.Equals(current, values[i] ?? "", StringComparison.Ordinal))
                    continue;
                edits.Add(new ValueEdit(span.ValueStart, span.ValueLength, values[i] ?? ""));
            }

            edits.Sort(delegate (ValueEdit left, ValueEdit right)
            {
                return right.Start.CompareTo(left.Start);
            });
            for (var i = 0; i < edits.Count; i++)
            {
                var edit = edits[i];
                xml = xml.Substring(0, edit.Start) + edit.Text + xml.Substring(edit.Start + edit.Length);
            }

            if (missingNames.Count == 0)
                return xml;

            var close = FindRootClose(xml);
            if (close < 0)
                throw new InvalidDataException("Prefs.xml has no </Root> element.");
            var newline = xml.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            var indent = DetectIndent(xml);
            var inserted = new StringBuilder();
            if (close > 0 && xml[close - 1] != '\n')
                inserted.Append(newline);
            for (var i = 0; i < missingNames.Count; i++)
            {
                inserted.Append(indent);
                inserted.Append(RenderLine(missingNames[i], missingValues[i]));
                inserted.Append(newline);
            }

            return xml.Substring(0, close) + inserted.ToString() + xml.Substring(close);
        }

        internal static string RemoveRootValue(string xml, string name)
        {
            ValueSpan span;
            if (xml == null || !TryFindRootValue(xml, name, out span))
                return xml ?? "";
            var end = xml.IndexOf('>', span.TagStart);
            if (end < 0)
                return xml;
            end++;
            if (end < xml.Length && xml[end] == '\r')
                end++;
            if (end < xml.Length && xml[end] == '\n')
                end++;
            return xml.Substring(0, span.TagStart) + xml.Substring(end);
        }

        public static string CreateDocument(AoDisplaySettings settings)
        {
            var builder = new StringBuilder();
            builder.Append("<Root>\n");
            for (var i = 0; i < Keys.Length; i++)
            {
                builder.Append("    ");
                builder.Append(RenderLine(Keys[i], Format(Keys[i], settings)));
                builder.Append('\n');
            }

            builder.Append("</Root>\n");
            return builder.ToString();
        }

        private static string Format(string key, AoDisplaySettings settings)
        {
            if (settings == null)
                settings = AoDisplaySettings.CreateDefault();
            switch (key)
            {
                case "DisplayWidth":
                    return settings.DisplayWidth.ToString(CultureInfo.InvariantCulture);
                case "DisplayHeight":
                    return settings.DisplayHeight.ToString(CultureInfo.InvariantCulture);
                case "DisplayFullscreen":
                    return settings.DisplayFullscreen ? "true" : "false";
                case "DisplayBorderless":
                    return settings.DisplayBorderless ? "true" : "false";
                case "DisplayFXAAMode":
                    return settings.DisplayFXAAMode.ToString(CultureInfo.InvariantCulture);
                case "DisplayAnisotropicQuality":
                    return settings.DisplayAnisotropicQuality.ToString(CultureInfo.InvariantCulture);
                case "PlayIntro":
                    return settings.PlayIntro != 0 ? "1" : "0";
                case "GUIName":
                    return AoPrefsService.EncodeGuiName(settings.GuiName);
                default:
                    return "";
            }
        }

        private static string RenderLine(string key, string formatted)
        {
            if (string.Equals(key, "GUIName", StringComparison.Ordinal))
                return "<Value name=\"GUIName\" value='" + formatted + "' />";
            return "<Value name=\"" + key + "\" value=\"" + formatted + "\" />";
        }

        private static string DetectIndent(string xml)
        {
            ValueSpan span;
            if (TryFindRootValue(xml, "DisplayWidth", out span) || TryFindFirstRootValue(xml, out span))
            {
                var line = xml.LastIndexOf('\n', span.TagStart);
                if (line >= 0 && line + 1 < span.TagStart)
                    return xml.Substring(line + 1, span.TagStart - line - 1);
            }

            return "    ";
        }

        private static bool TryFindRootValue(string xml, string name, out ValueSpan span)
        {
            var tags = EnumerateRootValues(xml);
            for (var i = 0; i < tags.Count; i++)
            {
                if (string.Equals(tags[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    span = tags[i];
                    return true;
                }
            }

            span = new ValueSpan();
            return false;
        }

        private static bool TryFindFirstRootValue(string xml, out ValueSpan span)
        {
            var tags = EnumerateRootValues(xml);
            if (tags.Count == 0)
            {
                span = new ValueSpan();
                return false;
            }

            span = tags[0];
            return true;
        }

        private static int FindRootClose(string xml)
        {
            var depth = 0;
            var i = 0;
            while (i < xml.Length)
            {
                if (xml[i] != '<')
                {
                    i++;
                    continue;
                }

                if (IsSpecial(xml, i))
                {
                    i = SkipSpecial(xml, i);
                    continue;
                }

                var closing = i + 1 < xml.Length && xml[i + 1] == '/';
                int tagEnd;
                string tagName;
                bool selfClosing;
                if (!TryReadTag(xml, i, out tagEnd, out tagName, out selfClosing))
                    return -1;
                if (closing)
                {
                    if (depth == 1 && string.Equals(tagName, "Root", StringComparison.OrdinalIgnoreCase))
                        return i;
                    if (depth > 0)
                        depth--;
                }
                else if (!selfClosing)
                {
                    depth++;
                }

                i = tagEnd + 1;
            }

            return -1;
        }

        private static List<ValueSpan> EnumerateRootValues(string xml)
        {
            var tags = new List<ValueSpan>();
            var depth = 0;
            var i = 0;
            while (i < xml.Length)
            {
                if (xml[i] != '<')
                {
                    i++;
                    continue;
                }

                if (IsSpecial(xml, i))
                {
                    i = SkipSpecial(xml, i);
                    continue;
                }

                var closing = i + 1 < xml.Length && xml[i + 1] == '/';
                int tagEnd;
                string tagName;
                bool selfClosing;
                if (!TryReadTag(xml, i, out tagEnd, out tagName, out selfClosing))
                    break;

                if (!closing
                    && string.Equals(tagName, "Value", StringComparison.OrdinalIgnoreCase)
                    && depth == 1)
                {
                    ValueSpan span;
                    if (TryReadValueSpan(xml, i, tagEnd, out span))
                        tags.Add(span);
                }

                if (closing)
                {
                    if (depth > 0)
                        depth--;
                }
                else if (!selfClosing)
                {
                    depth++;
                }

                i = tagEnd + 1;
            }

            return tags;
        }

        private static bool TryReadValueSpan(string xml, int tagStart, int tagEnd, out ValueSpan span)
        {
            span = new ValueSpan();
            int nameStart;
            int nameLength;
            int valueStart;
            int valueLength;
            if (!TryReadAttribute(xml, tagStart, tagEnd, "name", out nameStart, out nameLength))
                return false;
            if (!TryReadAttribute(xml, tagStart, tagEnd, "value", out valueStart, out valueLength))
                return false;
            span.TagStart = tagStart;
            span.Name = xml.Substring(nameStart, nameLength);
            span.ValueStart = valueStart;
            span.ValueLength = valueLength;
            return true;
        }

        private static bool TryReadAttribute(string xml, int tagStart, int tagEnd, string attribute, out int valueStart, out int valueLength)
        {
            valueStart = 0;
            valueLength = 0;
            var i = tagStart + 1;
            while (i < tagEnd && !char.IsWhiteSpace(xml[i]) && xml[i] != '/')
                i++;
            while (i < tagEnd)
            {
                while (i < tagEnd && (char.IsWhiteSpace(xml[i]) || xml[i] == '/'))
                    i++;
                if (i >= tagEnd)
                    break;
                var nameStart = i;
                while (i < tagEnd && xml[i] != '=' && !char.IsWhiteSpace(xml[i]))
                    i++;
                var attrName = xml.Substring(nameStart, i - nameStart);
                while (i < tagEnd && char.IsWhiteSpace(xml[i]))
                    i++;
                if (i >= tagEnd || xml[i] != '=')
                    continue;
                i++;
                while (i < tagEnd && char.IsWhiteSpace(xml[i]))
                    i++;
                if (i >= tagEnd)
                    break;
                var quote = xml[i];
                if (quote != '"' && quote != '\'')
                    break;
                i++;
                var content = i;
                while (i < tagEnd && xml[i] != quote)
                    i++;
                if (string.Equals(attrName, attribute, StringComparison.OrdinalIgnoreCase))
                {
                    valueStart = content;
                    valueLength = i - content;
                    return true;
                }

                if (i < tagEnd)
                    i++;
            }

            return false;
        }

        private static bool TryReadTag(string xml, int start, out int tagEnd, out string tagName, out bool selfClosing)
        {
            tagEnd = -1;
            tagName = "";
            selfClosing = false;
            var end = FindTagEnd(xml, start);
            if (end < 0)
                return false;
            tagEnd = end;
            var nameStart = start + 1;
            if (nameStart < xml.Length && xml[nameStart] == '/')
                nameStart++;
            var nameEnd = nameStart;
            while (nameEnd < end && !char.IsWhiteSpace(xml[nameEnd]) && xml[nameEnd] != '/' && xml[nameEnd] != '>')
                nameEnd++;
            tagName = xml.Substring(nameStart, nameEnd - nameStart);
            selfClosing = end > start && xml[end - 1] == '/';
            return tagName.Length > 0;
        }

        private static int FindTagEnd(string xml, int start)
        {
            var inQuote = false;
            var quote = '\0';
            for (var i = start; i < xml.Length; i++)
            {
                var c = xml[i];
                if (inQuote)
                {
                    if (c == quote)
                        inQuote = false;
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    inQuote = true;
                    quote = c;
                    continue;
                }

                if (c == '>')
                    return i;
            }

            return -1;
        }

        private static bool IsSpecial(string xml, int index)
        {
            return index + 1 < xml.Length && (xml[index + 1] == '!' || xml[index + 1] == '?');
        }

        private static int SkipSpecial(string xml, int index)
        {
            if (xml.Length >= index + 4 && xml[index + 1] == '!' && xml[index + 2] == '-' && xml[index + 3] == '-')
            {
                var close = xml.IndexOf("-->", index + 4, StringComparison.Ordinal);
                return close < 0 ? xml.Length : close + 3;
            }

            var end = xml.IndexOf('>', index);
            return end < 0 ? xml.Length : end + 1;
        }

        private struct ValueSpan
        {
            public int TagStart;
            public string Name;
            public int ValueStart;
            public int ValueLength;
        }

        private struct ValueEdit
        {
            public ValueEdit(int start, int length, string text)
            {
                Start = start;
                Length = length;
                Text = text ?? "";
            }

            public int Start;
            public int Length;
            public string Text;
        }
    }
}
