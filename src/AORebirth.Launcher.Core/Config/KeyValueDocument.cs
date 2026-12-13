using System;
using System.Collections.Generic;

namespace AORebirth.Launcher.Core.Config
{
    /// <summary>
    /// Case-insensitive key=value file. Blank lines, # and ; comments, and
    /// [section] headers are ignored. The last value wins when a key repeats.
    /// </summary>
    public sealed class KeyValueDocument
    {
        private readonly Dictionary<string, string> _values;

        public KeyValueDocument(Dictionary<string, string> values)
        {
            _values = values ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public IReadOnlyDictionary<string, string> Entries
        {
            get { return _values; }
        }

        public string Get(string key)
        {
            if (key == null)
                return null;

            string value;
            return _values.TryGetValue(key, out value) ? value : null;
        }

        public static KeyValueDocument Parse(string text)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var lines = TextLines.Split(text);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0)
                    continue;
                if (line[0] == '#' || line[0] == ';')
                    continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                    continue;

                var separator = line.IndexOf('=');
                if (separator <= 0)
                    continue;

                var key = line.Substring(0, separator).Trim();
                if (key.Length == 0)
                    continue;

                values[key] = Unquote(line.Substring(separator + 1).Trim());
            }

            return new KeyValueDocument(values);
        }

        public static string Unquote(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length < 2)
                return value ?? "";

            var first = value[0];
            var last = value[value.Length - 1];
            if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
                return value.Substring(1, value.Length - 2);

            return value;
        }
    }

    public static class TextLines
    {
        public static string[] Split(string text)
        {
            if (string.IsNullOrEmpty(text))
                return Array.Empty<string>();

            if (text[0] == '\uFEFF')
                text = text.Substring(1);

            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        public static string FirstContentLine(string text)
        {
            var lines = Split(text);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0)
                    continue;
                if (line[0] == '#' || line[0] == ';')
                    continue;
                return line;
            }

            return "";
        }
    }
}
