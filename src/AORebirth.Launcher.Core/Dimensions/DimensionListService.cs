using System;
using System.Threading;
using System.Threading.Tasks;

namespace AORebirth.Launcher.Core.Dimensions
{
    public enum DimensionListOrigin
    {
        None = 0,
        Network = 1,
        Cache = 2
    }

    public sealed class DimensionDownload
    {
        private DimensionDownload(bool success, string text, string error)
        {
            Success = success;
            Text = text ?? "";
            Error = error ?? "";
        }

        public bool Success { get; }

        public string Text { get; }

        public string Error { get; }

        public static DimensionDownload Ok(string text)
        {
            return new DimensionDownload(true, text, "");
        }

        public static DimensionDownload Fail(string error)
        {
            return new DimensionDownload(false, "", string.IsNullOrWhiteSpace(error) ? "Dimension list request failed." : error);
        }
    }

    public interface IDimensionListClient
    {
        Task<DimensionDownload> DownloadAsync(Uri url, CancellationToken cancellationToken);
    }

    public sealed class DimensionListFetchResult
    {
        public DimensionListFetchResult(DimensionListOrigin origin, DimensionList list, string error, string rawText, Uri source)
        {
            Origin = origin;
            List = list ?? DimensionList.Empty();
            Error = error ?? "";
            RawText = rawText ?? "";
            Source = source;
        }

        public DimensionListOrigin Origin { get; }

        public DimensionList List { get; }

        public string Error { get; }

        public string RawText { get; }

        public Uri Source { get; }

        public bool UsedFallback
        {
            get { return Origin == DimensionListOrigin.Cache && Error.Length > 0; }
        }
    }

    public static class DimensionListFallback
    {
        public static DimensionListFetchResult FromCache(string cachedText, string cachedUrl)
        {
            Uri source = null;
            if (!string.IsNullOrWhiteSpace(cachedUrl))
                Uri.TryCreate(cachedUrl.Trim(), UriKind.Absolute, out source);
            return Resolve(source, null, cachedText);
        }

        public static DimensionListFetchResult Resolve(Uri source, DimensionDownload download, string cachedText)
        {
            var error = download == null ? "" : download.Error;
            if (download != null && download.Success)
            {
                try
                {
                    var list = DimensionListParser.Parse(download.Text);
                    return new DimensionListFetchResult(DimensionListOrigin.Network, list, "", download.Text, source);
                }
                catch (FormatException ex)
                {
                    error = ex.Message;
                }
            }
            else if (download != null && error.Length == 0)
            {
                error = "Dimension list request failed.";
            }

            if (!string.IsNullOrWhiteSpace(cachedText))
            {
                try
                {
                    var cached = DimensionListParser.Parse(cachedText);
                    return new DimensionListFetchResult(DimensionListOrigin.Cache, cached, error, cachedText, source);
                }
                catch (FormatException)
                {
                    if (error.Length == 0)
                        error = "The saved dimension list could not be read.";
                }
            }

            if (download == null && error.Length == 0)
                error = "";

            return new DimensionListFetchResult(DimensionListOrigin.None, DimensionList.Empty(), error, "", source);
        }
    }
}
