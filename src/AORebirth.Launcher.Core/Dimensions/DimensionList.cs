using System;
using System.Collections.Generic;
using System.Globalization;
using AORebirth.Launcher.Core.Config;

namespace AORebirth.Launcher.Core.Dimensions
{
    public enum DimensionOperator
    {
        Unknown = 0,
        AORebirth = 1,
        Funcom = 2
    }

    public sealed class Dimension
    {
        public Dimension(
            string id,
            string displayName,
            string description,
            string host,
            int port,
            string url,
            string version,
            DimensionOperator op)
        {
            Id = id ?? "";
            DisplayName = displayName ?? "";
            Description = description ?? "";
            Host = host ?? "";
            Port = port;
            Url = url ?? "";
            Version = version ?? "";
            Operator = op;
        }

        public string Id { get; }

        public string DisplayName { get; }

        public string Description { get; }

        public string Host { get; }

        public int Port { get; }

        public string Url { get; }

        public string Version { get; }

        public DimensionOperator Operator { get; }

        public string Endpoint
        {
            get { return Host + ":" + Port.ToString(CultureInfo.InvariantCulture); }
        }
    }

    public sealed class DimensionList
    {
        public DimensionList(IReadOnlyList<Dimension> dimensions)
        {
            Dimensions = dimensions ?? Array.Empty<Dimension>();
        }

        public IReadOnlyList<Dimension> Dimensions { get; }

        public Dimension Find(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            for (var i = 0; i < Dimensions.Count; i++)
            {
                if (string.Equals(Dimensions[i].Id, id, StringComparison.Ordinal))
                    return Dimensions[i];
            }

            return null;
        }

        public Dimension SelectDefault()
        {
            return DimensionSelector.SelectDefault(Dimensions);
        }

        public int CountOperator(DimensionOperator op)
        {
            var count = 0;
            for (var i = 0; i < Dimensions.Count; i++)
            {
                if (Dimensions[i].Operator == op)
                    count++;
            }

            return count;
        }

        public static DimensionList Empty()
        {
            return new DimensionList(Array.Empty<Dimension>());
        }
    }

    public static class DimensionClassifier
    {
        public static DimensionOperator Classify(string displayName, string description, string host)
        {
            if (ContainsRebirth(displayName) || ContainsRebirth(description) || HostIsRebirth(host))
                return DimensionOperator.AORebirth;

            if (HostIsFuncom(host) || IsKnownFuncomName(displayName))
                return DimensionOperator.Funcom;

            return DimensionOperator.Unknown;
        }

        public static bool IsLoopback(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
                return false;

            var value = host.Trim();
            return string.Equals(value, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "::1", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsRebirth(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            return value.IndexOf("rebirth", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HostIsRebirth(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
                return false;

            var value = host.Trim();
            return value.IndexOf("ao-rebirth", StringComparison.OrdinalIgnoreCase) >= 0
                || value.IndexOf("aorebirth", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(value, "2.24.96.30", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HostIsFuncom(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
                return false;

            var value = host.Trim();
            if (value.EndsWith(".", StringComparison.Ordinal))
                value = value.TrimEnd('.');

            return string.Equals(value, "funcom.com", StringComparison.OrdinalIgnoreCase)
                || value.EndsWith(".funcom.com", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsKnownFuncomName(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
                return false;

            switch (displayName.Trim().ToLowerInvariant())
            {
                case "rubi-ka":
                case "rubi-ka 2019":
                case "rk5":
                case "rk19":
                case "atlantean":
                case "rimor":
                case "die neue welt":
                case "test server":
                    return true;
                default:
                    return false;
            }
        }
    }

    public static class DimensionSelector
    {
        public static Dimension SelectDefault(IReadOnlyList<Dimension> dimensions)
        {
            if (dimensions == null || dimensions.Count == 0)
                return null;

            Dimension firstPublic = null;
            Dimension firstLoopback = null;
            for (var i = 0; i < dimensions.Count; i++)
            {
                var dimension = dimensions[i];
                if (dimension.Operator != DimensionOperator.AORebirth)
                    continue;

                if (DimensionClassifier.IsLoopback(dimension.Host))
                {
                    if (firstLoopback == null)
                        firstLoopback = dimension;
                    continue;
                }

                if (string.Equals(dimension.DisplayName, "AORebirth", StringComparison.OrdinalIgnoreCase))
                    return dimension;

                if (firstPublic == null)
                    firstPublic = dimension;
            }

            if (firstPublic != null)
                return firstPublic;
            if (firstLoopback != null)
                return firstLoopback;
            return dimensions[0];
        }

        public static IReadOnlyList<Dimension> OrderForDisplay(IReadOnlyList<Dimension> dimensions)
        {
            var ranked = new List<Dimension>();
            if (dimensions != null)
            {
                for (var i = 0; i < dimensions.Count; i++)
                    ranked.Add(dimensions[i]);
            }

            ranked.Sort(Compare);
            return ranked;
        }

        private static int Compare(Dimension left, Dimension right)
        {
            var rank = Rank(left).CompareTo(Rank(right));
            if (rank != 0)
                return rank;
            return string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
        }

        private static int Rank(Dimension dimension)
        {
            if (dimension.Operator == DimensionOperator.AORebirth && !DimensionClassifier.IsLoopback(dimension.Host))
                return 0;
            if (dimension.Operator == DimensionOperator.AORebirth)
                return 1;
            if (dimension.Operator == DimensionOperator.Funcom)
                return 2;
            return 3;
        }
    }

    public static class DimensionIds
    {
        public static string Create(string displayName, string host, int port)
        {
            var source = (displayName ?? "").Trim().ToLowerInvariant();
            var slug = new System.Text.StringBuilder();
            var pendingDash = false;
            for (var i = 0; i < source.Length; i++)
            {
                var c = source[i];
                var alphanumeric = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
                if (alphanumeric)
                {
                    if (pendingDash && slug.Length > 0)
                        slug.Append('-');
                    pendingDash = false;
                    slug.Append(c);
                }
                else
                {
                    pendingDash = true;
                }
            }

            if (slug.Length == 0)
                slug.Append("dimension");

            return slug
                + "@"
                + (host ?? "").Trim().ToLowerInvariant()
                + ":"
                + port.ToString(CultureInfo.InvariantCulture);
        }
    }

    public static class DimensionListParser
    {
        public static DimensionList Parse(string text)
        {
            if (text == null)
                text = "";
            if (text.Length > 0 && text[0] == '\uFEFF')
                text = text.Substring(1);

            var trimmed = text.TrimStart();
            if (trimmed.StartsWith("<", StringComparison.Ordinal)
                || trimmed.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new FormatException("Dimension list response was HTML, not dimensions_v3 text.");

            var lines = TextLines.Split(text);
            var dimensions = new List<Dimension>();
            Dictionary<string, string> block = null;
            var sawContent = false;
            var sawBlock = false;

            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                    continue;

                sawContent = true;
                if (string.Equals(line, "STARTINFO", StringComparison.OrdinalIgnoreCase))
                {
                    if (block != null)
                        throw new FormatException("Dimension list has a STARTINFO block before the previous block ended.");
                    block = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    sawBlock = true;
                    continue;
                }

                if (string.Equals(line, "ENDINFO", StringComparison.OrdinalIgnoreCase))
                {
                    if (block == null)
                        throw new FormatException("Dimension list has ENDINFO without STARTINFO.");
                    dimensions.Add(Build(block));
                    block = null;
                    continue;
                }

                if (block == null)
                    throw new FormatException("Dimension list has text outside a STARTINFO block.");

                var separator = line.IndexOf('=');
                if (separator <= 0)
                    throw new FormatException("Dimension list has a line without a key.");

                var key = line.Substring(0, separator).Trim();
                block[key] = line.Substring(separator + 1).Trim();
            }

            if (block != null)
                throw new FormatException("Dimension list has a STARTINFO block without ENDINFO.");
            if (!sawBlock && sawContent)
                throw new FormatException("Dimension list did not contain any STARTINFO blocks.");

            DisambiguateIds(dimensions);
            return new DimensionList(dimensions);
        }

        private static Dimension Build(Dictionary<string, string> block)
        {
            string display;
            string connect;
            if (!block.TryGetValue("displayname", out display) || string.IsNullOrWhiteSpace(display))
                throw new FormatException("A dimension block is missing displayname.");
            if (!block.TryGetValue("connect", out connect) || string.IsNullOrWhiteSpace(connect))
                throw new FormatException("A dimension block is missing connect.");

            string description;
            string url;
            string version;
            string ports;
            block.TryGetValue("description", out description);
            block.TryGetValue("url", out url);
            block.TryGetValue("version", out version);
            block.TryGetValue("ports", out ports);

            display = display.Trim();
            connect = connect.Trim();
            var port = ParsePort(display, ports);
            var op = DimensionClassifier.Classify(display, description, connect);
            var id = DimensionIds.Create(display, connect, port);
            var desc = string.IsNullOrWhiteSpace(description) ? display : description.Trim();
            return new Dimension(id, display, desc, connect, port, url ?? "", (version ?? "").Trim(), op);
        }

        private static int ParsePort(string displayName, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return 0;

            var token = raw.Trim();
            var cut = token.IndexOfAny(new[] { ',', ' ', '\t', ';' });
            if (cut >= 0)
                token = token.Substring(0, cut).Trim();

            int port;
            if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port < 1 || port > 65535)
                throw new FormatException("Dimension " + displayName + " has a port that is not valid.");

            return port;
        }

        private static void DisambiguateIds(List<Dimension> dimensions)
        {
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < dimensions.Count; i++)
            {
                var id = dimensions[i].Id;
                int count;
                if (!seen.TryGetValue(id, out count))
                {
                    seen[id] = 1;
                    continue;
                }

                count++;
                seen[id] = count;
                var dimension = dimensions[i];
                dimensions[i] = new Dimension(
                    id + "~" + count.ToString(CultureInfo.InvariantCulture),
                    dimension.DisplayName,
                    dimension.Description,
                    dimension.Host,
                    dimension.Port,
                    dimension.Url,
                    dimension.Version,
                    dimension.Operator);
            }
        }
    }
}
