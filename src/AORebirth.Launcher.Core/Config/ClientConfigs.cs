using System;
using System.Globalization;

namespace AORebirth.Launcher.Core.Config
{
    public static class WebUrls
    {
        public static bool IsHttp(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
                return false;

            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
        }
    }

    public sealed class DimensionServerConfig
    {
        public DimensionServerConfig(Uri url, string error, string raw)
        {
            Url = url;
            Error = error ?? "";
            Raw = raw ?? "";
        }

        public Uri Url { get; }

        public string Error { get; }

        public string Raw { get; }

        public static DimensionServerConfig Parse(string text)
        {
            var raw = ExtractRaw(text);
            if (string.IsNullOrWhiteSpace(raw))
                return new DimensionServerConfig(null, "DimensionServer.url did not contain a URL.", "");

            Uri uri;
            string error;
            if (!TryCreateUri(raw, out uri, out error))
                return new DimensionServerConfig(null, error, raw);

            return new DimensionServerConfig(uri, "", raw);
        }

        public static bool TryCreateUri(string raw, out Uri uri, out string error)
        {
            uri = null;
            error = null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                error = "DimensionServer.url did not contain a URL.";
                return false;
            }

            var text = KeyValueDocument.Unquote(raw.Trim());
            if (text.StartsWith("//", StringComparison.Ordinal))
                text = "http:" + text;
            else if (text.IndexOf("://", StringComparison.Ordinal) < 0)
                text = "http://" + text;

            if (!Uri.TryCreate(text, UriKind.Absolute, out uri))
            {
                uri = null;
                error = "Dimension list URL is not valid.";
                return false;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                uri = null;
                error = "Dimension list URL must be http or https.";
                return false;
            }

            if (string.IsNullOrEmpty(uri.Host))
            {
                uri = null;
                error = "Dimension list URL is not valid.";
                return false;
            }

            return true;
        }

        private static string ExtractRaw(string text)
        {
            var lines = TextLines.Split(text);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';')
                    continue;

                var scheme = line.IndexOf("://", StringComparison.Ordinal);
                if (scheme >= 0)
                {
                    var separator = line.IndexOf('=');
                    if (separator > 0 && separator < scheme)
                        return line.Substring(separator + 1).Trim();
                    return line;
                }
            }

            var document = KeyValueDocument.Parse(text);
            var keyed = First(document, "URL", "DIMENSIONURL", "SERVERURL", "ADDRESS", "SERVER");
            if (keyed.Length > 0)
                return keyed;

            return TextLines.FirstContentLine(text);
        }

        private static string First(KeyValueDocument document, params string[] keys)
        {
            for (var i = 0; i < keys.Length; i++)
            {
                var value = document.Get(keys[i]);
                if (!string.IsNullOrWhiteSpace(value))
                    return value.Trim();
            }

            return "";
        }
    }

    public sealed class AnarchyLauncherUrls
    {
        public AnarchyLauncherUrls(string showUrl, string accountUrl, string loginUrl, string errorUrl)
        {
            ShowUrl = showUrl ?? "";
            AccountUrl = accountUrl ?? "";
            LoginUrl = loginUrl ?? "";
            ErrorUrl = errorUrl ?? "";
        }

        public string ShowUrl { get; }

        public string AccountUrl { get; }

        public string LoginUrl { get; }

        public string ErrorUrl { get; }

        public string NewsUrl
        {
            get { return ShowUrl; }
        }

        public static AnarchyLauncherUrls Parse(string text)
        {
            var document = KeyValueDocument.Parse(text);
            return new AnarchyLauncherUrls(
                document.Get("SHOWURL") ?? "",
                document.Get("ACCOUNTURL") ?? "",
                document.Get("LOGINURL") ?? "",
                document.Get("ERRORURL") ?? "");
        }

        public static AnarchyLauncherUrls Empty()
        {
            return new AnarchyLauncherUrls("", "", "", "");
        }
    }

    public sealed class AnarchyCfg
    {
        public AnarchyCfg(string cdPath, string setupPath, KeyValueDocument document)
        {
            CdPath = cdPath ?? "";
            SetupPath = setupPath ?? "";
            Document = document ?? KeyValueDocument.Parse("");
        }

        public string CdPath { get; }

        public string SetupPath { get; }

        public KeyValueDocument Document { get; }

        public static AnarchyCfg Parse(string text)
        {
            var document = KeyValueDocument.Parse(text);
            return new AnarchyCfg(
                document.Get("ANARCHY_CD") ?? "",
                document.Get("ANARCHY_SETUP") ?? "",
                document);
        }

        public static AnarchyCfg Empty()
        {
            return Parse("");
        }
    }

    public sealed class VersionIdInfo
    {
        public VersionIdInfo(string raw, string version, string episode)
        {
            Raw = raw ?? "";
            Version = version ?? "";
            Episode = episode ?? "";
        }

        public string Raw { get; }

        public string Version { get; }

        public string Episode { get; }

        public static VersionIdInfo Parse(string text)
        {
            var raw = TextLines.FirstContentLine(text);
            if (raw.Length == 0)
                return new VersionIdInfo("", "", "");

            var separator = raw.IndexOf('_');
            if (separator <= 0 || separator == raw.Length - 1)
                return new VersionIdInfo(raw, raw, "");

            var version = raw.Substring(0, separator);
            var episode = raw.Substring(separator + 1);
            if (!LooksNumeric(version))
                return new VersionIdInfo(raw, raw, "");

            return new VersionIdInfo(raw, version, episode);
        }

        public static VersionIdInfo Empty()
        {
            return new VersionIdInfo("", "", "");
        }

        private static bool LooksNumeric(string value)
        {
            var dotted = false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c == '.')
                {
                    dotted = true;
                    continue;
                }

                if (c < '0' || c > '9')
                    return false;
            }

            return dotted || value.Length > 0;
        }
    }

    public sealed class MapIdInfo
    {
        public MapIdInfo(string raw, string clientBuild, string stamp)
        {
            Raw = raw ?? "";
            ClientBuild = clientBuild ?? "";
            Stamp = stamp ?? "";
        }

        public string Raw { get; }

        public string ClientBuild { get; }

        public string Stamp { get; }

        public static MapIdInfo Parse(string text)
        {
            var raw = TextLines.FirstContentLine(text);
            if (raw.Length == 0)
                return new MapIdInfo("", "", "");

            var separator = raw.IndexOf('_');
            if (separator <= 0)
                return new MapIdInfo(raw, raw, "");

            return new MapIdInfo(raw, raw.Substring(0, separator), raw.Substring(separator + 1));
        }

        public static MapIdInfo Empty()
        {
            return new MapIdInfo("", "", "");
        }
    }

    public sealed class ClientPatchManifest
    {
        public ClientPatchManifest(
            string product,
            string version,
            string proxySha256,
            string n3Sha256,
            string sourceSha,
            string normalizedProxySha256,
            string normalizedN3Sha256,
            string proxyHashError,
            string n3HashError)
        {
            Product = product ?? "";
            Version = version ?? "";
            ProxySha256 = proxySha256 ?? "";
            N3Sha256 = n3Sha256 ?? "";
            SourceSha = sourceSha ?? "";
            NormalizedProxySha256 = normalizedProxySha256 ?? "";
            NormalizedN3Sha256 = normalizedN3Sha256 ?? "";
            ProxyHashError = proxyHashError ?? "";
            N3HashError = n3HashError ?? "";
        }

        public string Product { get; }

        public string Version { get; }

        public string ProxySha256 { get; }

        public string N3Sha256 { get; }

        public string SourceSha { get; }

        public string NormalizedProxySha256 { get; }

        public string NormalizedN3Sha256 { get; }

        public string ProxyHashError { get; }

        public string N3HashError { get; }

        public static ClientPatchManifest Parse(string text)
        {
            var document = KeyValueDocument.Parse(text);
            var proxy = First(document, "ProxySha256", "VersionDllSha256", "VersionProxySha256");
            var n3 = First(document, "N3Sha256", "N3DllSha256");
            string proxyError;
            string n3Error;
            var normalizedProxy = NormalizeHash(proxy, "ProxySha256", out proxyError);
            var normalizedN3 = NormalizeHash(n3, "N3Sha256", out n3Error);
            return new ClientPatchManifest(
                First(document, "Product"),
                First(document, "Version"),
                proxy,
                n3,
                First(document, "SourceSha"),
                normalizedProxy,
                normalizedN3,
                proxyError,
                n3Error);
        }

        public static ClientPatchManifest Empty()
        {
            return Parse("");
        }

        private static string NormalizeHash(string raw, string label, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(raw))
                return "";

            string normalized;
            if (!Sha256Hex.TryNormalize(raw, out normalized))
            {
                error = label + " is not a SHA-256 hex string.";
                return "";
            }

            return normalized;
        }

        private static string First(KeyValueDocument document, params string[] keys)
        {
            for (var i = 0; i < keys.Length; i++)
            {
                var value = document.Get(keys[i]);
                if (!string.IsNullOrWhiteSpace(value))
                    return value.Trim();
            }

            return "";
        }
    }

    public static class ClientVersions
    {
        public static bool Compatible(string clientVersionId, string otherVersion)
        {
            if (string.IsNullOrWhiteSpace(otherVersion) || string.IsNullOrWhiteSpace(clientVersionId))
                return true;

            var client = clientVersionId.Trim();
            var other = otherVersion.Trim();
            if (client.StartsWith(other, StringComparison.OrdinalIgnoreCase)
                || other.StartsWith(client, StringComparison.OrdinalIgnoreCase))
                return true;

            var clientNumeric = client.Split('_')[0];
            var otherNumeric = other.Split('_')[0];
            if (string.Equals(clientNumeric, otherNumeric, StringComparison.OrdinalIgnoreCase))
                return true;

            return otherNumeric.StartsWith(clientNumeric + ".", StringComparison.OrdinalIgnoreCase)
                || clientNumeric.StartsWith(otherNumeric + ".", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// SHA-256 helpers shared by the patch manifest and the file verifier.
    /// </summary>
    public static class Sha256Hex
    {
        public static string Compute(byte[] data)
        {
            if (data == null)
                throw new ArgumentNullException("data");

            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var hash = sha.ComputeHash(data);
                var chars = new char[hash.Length * 2];
                const string hex = "0123456789abcdef";
                for (var i = 0; i < hash.Length; i++)
                {
                    chars[i * 2] = hex[hash[i] >> 4];
                    chars[(i * 2) + 1] = hex[hash[i] & 0x0F];
                }

                return new string(chars);
            }
        }

        public static bool TryNormalize(string hash, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(hash))
                return false;

            var text = hash.Trim();
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(2);

            text = text.Replace(" ", "").Replace("-", "");
            if (text.Length != 64)
                return false;

            for (var i = 0; i < text.Length; i++)
            {
                if (!Uri.IsHexDigit(text[i]))
                    return false;
            }

            normalized = text.ToLowerInvariant();
            return true;
        }

        public static bool Matches(string actual, string expected)
        {
            string left;
            string right;
            if (!TryNormalize(actual, out left) || !TryNormalize(expected, out right))
                return false;

            return string.Equals(left, right, StringComparison.Ordinal);
        }

        public static string Short(string hash)
        {
            if (string.IsNullOrEmpty(hash))
                return "";
            if (hash.Length <= 20)
                return hash;
            return hash.Substring(0, 12) + "..." + hash.Substring(hash.Length - 8);
        }
    }
}
