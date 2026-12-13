using System;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AORebirth.Launcher.Core.Dimensions
{
    /// <summary>
    /// Downloads dimensions_v3.txt over plain HTTP. The desktop player uses this
    /// client so the ao-rebirth.com list is not blocked as an insecure request.
    /// </summary>
    public sealed class HttpDimensionListClient : IDimensionListClient
    {
        public const string UserAgent = "AORebirthLauncher/1.0";

        private readonly HttpClient _http;

        public HttpDimensionListClient()
            : this(CreateDefault())
        {
        }

        public HttpDimensionListClient(HttpClient http)
        {
            if (http == null)
                throw new ArgumentNullException("http");
            _http = http;
        }

        public async Task<DimensionDownload> DownloadAsync(Uri url, CancellationToken cancellationToken)
        {
            if (url == null)
                return DimensionDownload.Fail("Dimension list URL is missing.");
            if (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
                return DimensionDownload.Fail("Dimension list URL must be http or https.");

            try
            {
                using (var response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false))
                {
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        return DimensionDownload.Fail(
                            "Dimension list request failed: HTTP "
                            + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)
                            + ".");
                    }

                    return DimensionDownload.Ok(body);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return DimensionDownload.Fail("Dimension list request failed: " + ex.Message);
            }
        }

        private static HttpClient CreateDefault()
        {
            var http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(12);
            http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
            return http;
        }
    }
}
