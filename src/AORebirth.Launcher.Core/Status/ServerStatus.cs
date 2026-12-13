using System;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AORebirth.Launcher.Core.Status
{
    public sealed class ServerStatus
    {
        public ServerStatus(bool ok, bool online, int onlineUsers, string statusText)
        {
            Ok = ok;
            Online = online;
            OnlineUsers = onlineUsers;
            StatusText = statusText ?? "";
        }

        public bool Ok { get; }

        public bool Online { get; }

        public int OnlineUsers { get; }

        public string StatusText { get; }

        public string PresenceLabel
        {
            get
            {
                if (!Online)
                    return StatusText.Length == 0 ? "Offline" : StatusText;
                var noun = OnlineUsers == 1 ? "player" : "players";
                return "Online (" + OnlineUsers.ToString(CultureInfo.InvariantCulture) + " " + noun + ")";
            }
        }
    }

    public sealed class ServerStatusFetch
    {
        private ServerStatusFetch(bool succeeded, ServerStatus status, string error)
        {
            Succeeded = succeeded;
            Status = status;
            Error = error ?? "";
        }

        public bool Succeeded { get; }

        public ServerStatus Status { get; }

        public string Error { get; }

        public static ServerStatusFetch Ok(ServerStatus status)
        {
            return new ServerStatusFetch(true, status, "");
        }

        public static ServerStatusFetch Fail(string error)
        {
            return new ServerStatusFetch(false, null, string.IsNullOrWhiteSpace(error) ? "Server status could not be read." : error);
        }
    }

    /// <summary>
    /// Reads the small JSON document from ao-rebirth.com/server-status.php.
    /// Unknown fields are ignored. A bad document does not throw.
    /// </summary>
    public static class ServerStatusJson
    {
        public static bool TryParse(string json, out ServerStatus status)
        {
            status = null;
            if (string.IsNullOrWhiteSpace(json))
                return false;

            bool ok;
            bool online;
            int users;
            if (!TryBool(json, "ok", out ok) || !TryBool(json, "online", out online) || !TryInt(json, "onlineUsers", out users))
                return false;
            if (users < 0)
                return false;

            string text;
            if (!TryString(json, "statusText", out text))
                text = online ? "Online" : "Offline";

            status = new ServerStatus(ok, online, users, text);
            return true;
        }

        private static bool TryBool(string json, string key, out bool value)
        {
            value = false;
            string raw;
            if (!TryRaw(json, key, out raw))
                return false;
            if (raw.StartsWith("true", StringComparison.Ordinal))
            {
                value = true;
                return true;
            }

            if (raw.StartsWith("false", StringComparison.Ordinal))
            {
                value = false;
                return true;
            }

            return false;
        }

        private static bool TryInt(string json, string key, out int value)
        {
            value = 0;
            string raw;
            if (!TryRaw(json, key, out raw))
                return false;
            var end = 0;
            if (raw.Length > 0 && raw[0] == '-')
                end = 1;
            while (end < raw.Length && raw[end] >= '0' && raw[end] <= '9')
                end++;
            if (end == 0 || (raw[0] == '-' && end == 1))
                return false;
            return int.TryParse(raw.Substring(0, end), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryString(string json, string key, out string value)
        {
            value = "";
            string raw;
            if (!TryRaw(json, key, out raw) || raw.Length == 0 || raw[0] != '"')
                return false;
            var builder = new System.Text.StringBuilder();
            for (var i = 1; i < raw.Length; i++)
            {
                var c = raw[i];
                if (c == '"')
                {
                    value = builder.ToString();
                    return true;
                }

                if (c == '\\' && i + 1 < raw.Length)
                {
                    i++;
                    var escaped = raw[i];
                    if (escaped == '"' || escaped == '\\' || escaped == '/')
                        builder.Append(escaped);
                    else if (escaped == 'n')
                        builder.Append('\n');
                    else if (escaped == 't')
                        builder.Append('\t');
                    else
                        builder.Append(escaped);
                    continue;
                }

                builder.Append(c);
            }

            return false;
        }

        private static bool TryRaw(string json, string key, out string raw)
        {
            raw = "";
            var token = "\"" + key + "\"";
            var index = 0;
            while (index < json.Length)
            {
                var found = json.IndexOf(token, index, StringComparison.Ordinal);
                if (found < 0)
                    return false;
                var cursor = found + token.Length;
                while (cursor < json.Length && char.IsWhiteSpace(json[cursor]))
                    cursor++;
                if (cursor < json.Length && json[cursor] == ':')
                {
                    cursor++;
                    while (cursor < json.Length && char.IsWhiteSpace(json[cursor]))
                        cursor++;
                    raw = json.Substring(cursor);
                    return raw.Length > 0;
                }

                index = found + token.Length;
            }

            return false;
        }
    }

    public interface IServerStatusClient
    {
        Task<ServerStatusFetch> FetchAsync(Uri url, CancellationToken cancellationToken);
    }

    public sealed class HttpServerStatusClient : IServerStatusClient
    {
        public static readonly Uri DefaultUrl = new Uri("https://ao-rebirth.com/server-status.php");

        private readonly HttpClient _http;

        public HttpServerStatusClient()
            : this(CreateDefault())
        {
        }

        public HttpServerStatusClient(HttpClient http)
        {
            if (http == null)
                throw new ArgumentNullException("http");
            _http = http;
        }

        public async Task<ServerStatusFetch> FetchAsync(Uri url, CancellationToken cancellationToken)
        {
            if (url == null || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
                return ServerStatusFetch.Fail("Server status URL must be http or https.");

            try
            {
                using (var response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false))
                {
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                        return ServerStatusFetch.Fail("Server status request failed: HTTP " + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture) + ".");
                    ServerStatus status;
                    if (!ServerStatusJson.TryParse(body, out status))
                        return ServerStatusFetch.Fail("Server status was not the expected JSON.");
                    return ServerStatusFetch.Ok(status);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return ServerStatusFetch.Fail("Server status request failed: " + ex.Message);
            }
        }

        private static HttpClient CreateDefault()
        {
            var http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(8);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("AORebirthLauncher/1.0");
            return http;
        }
    }
}
