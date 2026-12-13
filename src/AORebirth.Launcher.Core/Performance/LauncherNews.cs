using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;

namespace AORebirth.Launcher.Core.Performance
{
    public sealed class BriefingNote
    {
        public BriefingNote(string title, string body)
            : this(title, body, "", "")
        {
        }

        public BriefingNote(string title, string body, string date, string url)
        {
            Title = title ?? "";
            Body = body ?? "";
            Date = date ?? "";
            Url = string.IsNullOrWhiteSpace(url) ? "https://ao-rebirth.com/" : url;
        }

        public string Title { get; }

        public string Body { get; }

        public string Date { get; }

        public string Url { get; }

        public string Excerpt
        {
            get
            {
                var text = HtmlText.ToPlain(Body);
                if (text.Length == 0)
                    return "";
                if (text.Length <= 140)
                    return text;
                return text.Substring(0, 137).TrimEnd() + "...";
            }
        }
    }

    public static class HtmlText
    {
        private static readonly Regex CompleteTag = new Regex("<[^>]*>", RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex OrphanTag = new Regex(
            "(?i)(?:^|[\\s>])\\/?(?:font|span|div|br|center|table|tbody|thead|tr|td|th|img|a|p|b|i|u|em|strong|h[1-6]|small|big|ul|ol|li|hr|meta|link|html|body|head)\\b[^<>]{0,40}>",
            RegexOptions.Compiled);

        public static string ToPlain(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";
            var text = WebUtility.HtmlDecode(value);
            text = CompleteTag.Replace(text, " ");
            text = OrphanTag.Replace(text, " ");
            text = text.Replace("<", " ").Replace(">", " ");
            return Regex.Replace(text, "\\s+", " ").Trim();
        }
    }

    public static class LauncherNewsParser
    {
        private static readonly Regex Header = new Regex(
            "left_header_text\"?>(?<t>.*?)</p>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex Heading = new Regex(
            "font\\s+color\\s*=\\s*lightblue[^>]*>(?<t>.*?)</",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex Tip = new Regex(
            "class=\"tip\"[^>]*>.*?<p>(?<t>.*?)</p>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex When = new Regex(
            @"\b(\d{4}-\d{2}-\d{2}|\d{1,2}[./]\d{1,2}[./]\d{2,4})\b",
            RegexOptions.Compiled);

        private static readonly Regex Link = new Regex(
            "href\\s*=\\s*['\"](?<u>https?://[^'\"]+)['\"]",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static IReadOnlyList<BriefingNote> Parse(string html)
        {
            var notes = new List<BriefingNote>();
            if (string.IsNullOrWhiteSpace(html))
                return notes;

            var header = Header.Match(html);
            if (header.Success)
            {
                var title = Clean(header.Groups["t"].Value);
                if (title.Length > 0)
                    notes.Add(Make(title, "", header.Value));
            }

            var headings = Heading.Matches(html);
            for (var i = 0; i < headings.Count; i++)
            {
                var title = Clean(headings[i].Groups["t"].Value);
                if (title.Length == 0)
                    continue;
                var start = headings[i].Index + headings[i].Length;
                var end = i + 1 < headings.Count ? headings[i + 1].Index : html.Length;
                var slice = html.Substring(start, end - start);
                notes.Add(Make(title, Clean(slice), headings[i].Value + slice));
            }

            var tip = Tip.Match(html);
            if (tip.Success)
            {
                var text = Clean(tip.Groups["t"].Value);
                if (text.Length > 0)
                    notes.Add(Make("Tip of the Day", text, tip.Value));
            }

            return notes;
        }

        private static BriefingNote Make(string title, string body, string raw)
        {
            var dated = When.Match(raw ?? "");
            var linked = Link.Match(raw ?? "");
            var date = dated.Success ? dated.Value : "";
            var url = linked.Success ? linked.Groups["u"].Value : "";
            return new BriefingNote(title, body, date, url);
        }

        private static string Clean(string value)
        {
            return HtmlText.ToPlain(value);
        }
    }

    public static class PrefsBackup
    {
        public static string Create(string clientDirectory, string funcomPrefsDirectory, DateTime timestamp)
        {
            if (string.IsNullOrWhiteSpace(clientDirectory))
                throw new ArgumentException("Client folder is not set.", "clientDirectory");

            var localPrefs = Path.Combine(clientDirectory, "Prefs");
            var source = Directory.Exists(localPrefs) ? localPrefs : funcomPrefsDirectory;
            if (string.IsNullOrWhiteSpace(source) || !Directory.Exists(source))
                throw new DirectoryNotFoundException("No Prefs folder was found.");

            var backups = Path.Combine(clientDirectory, "Backups");
            Directory.CreateDirectory(backups);
            var zipPath = Path.Combine(backups, "Prefs-" + timestamp.ToString("yyyyMMdd-HHmmss") + ".zip");
            if (File.Exists(zipPath))
                File.Delete(zipPath);
            ZipFile.CreateFromDirectory(source, zipPath);
            return zipPath;
        }
    }
}
