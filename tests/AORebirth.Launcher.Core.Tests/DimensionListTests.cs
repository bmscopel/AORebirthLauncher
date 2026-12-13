using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AORebirth.Launcher.Core.Config;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Tests.Support;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class DimensionListTests
    {
        [Fact]
        public void Parses_the_live_dimensions_v3_list_and_defaults_to_aorebirth()
        {
            var list = DimensionListParser.Parse(SampleDocuments.DimensionsV3.Replace("\n", "\r\n"));
            Assert.Equal(4, list.Dimensions.Count);
            Assert.Equal(2, list.CountOperator(DimensionOperator.AORebirth));
            Assert.Equal(2, list.CountOperator(DimensionOperator.Funcom));

            var rubiKa = list.Dimensions[0];
            Assert.Equal("Rubi-Ka", rubiKa.DisplayName);
            Assert.Equal(DimensionOperator.Funcom, rubiKa.Operator);
            Assert.Equal("cm.d1.funcom.com", rubiKa.Host);
            Assert.Equal(7505, rubiKa.Port);
            Assert.Equal("rubi-ka@cm.d1.funcom.com:7505", rubiKa.Id);

            var rebirth = list.SelectDefault();
            Assert.Equal("AORebirth", rebirth.DisplayName);
            Assert.Equal(DimensionOperator.AORebirth, rebirth.Operator);
            Assert.Equal("2.24.96.30", rebirth.Host);
            Assert.Equal(7500, rebirth.Port);
            Assert.Equal("aorebirth@2.24.96.30:7500", rebirth.Id);
            Assert.False(DimensionClassifier.IsLoopback(rebirth.Host));

            var local = list.Dimensions[3];
            Assert.Equal("AORebirth Local", local.DisplayName);
            Assert.Equal(DimensionOperator.AORebirth, local.Operator);
            Assert.True(DimensionClassifier.IsLoopback(local.Host));

            var display = DimensionSelector.OrderForDisplay(list.Dimensions);
            Assert.Equal("AORebirth", display[0].DisplayName);
            Assert.Equal("AORebirth Local", display[1].DisplayName);
            Assert.Equal("Rubi-Ka", display[2].DisplayName);
            Assert.Equal("Rubi-Ka 2019", display[3].DisplayName);
        }

        [Fact]
        public void Classifies_by_name_and_host_and_falls_back_when_rebirth_is_absent()
        {
            Assert.Equal(
                DimensionOperator.AORebirth,
                DimensionClassifier.Classify("Custom", "", "2.24.96.30"));
            Assert.Equal(
                DimensionOperator.AORebirth,
                DimensionClassifier.Classify("Rubi-Ka Rebirth", "", "cm.d1.funcom.com"));
            Assert.Equal(
                DimensionOperator.Funcom,
                DimensionClassifier.Classify("Test", "live", "cm.dt.funcom.com"));
            Assert.Equal(
                DimensionOperator.Unknown,
                DimensionClassifier.Classify("Home", "", "example.com"));

            var funcomOnly = DimensionListParser.Parse(
                "STARTINFO\ndisplayname = Rubi-Ka\ndescription = Rubi-Ka\nconnect = cm.d1.funcom.com\nports = 7505\nENDINFO\n");
            Assert.Equal("Rubi-Ka", funcomOnly.SelectDefault().DisplayName);

            var localOnly = DimensionListParser.Parse(
                "STARTINFO\ndisplayname = AORebirth Local\nconnect = 127.0.0.1\nports = 7500\nENDINFO\n");
            Assert.Equal("AORebirth Local", localOnly.SelectDefault().DisplayName);
        }

        [Fact]
        public void Rejects_html_and_unclosed_blocks_so_callers_can_fall_back()
        {
            Assert.Throws<FormatException>(() => DimensionListParser.Parse("<html><body>error</body></html>"));
            Assert.Throws<FormatException>(() => DimensionListParser.Parse("STARTINFO\ndisplayname = AORebirth\n"));
            var empty = DimensionListParser.Parse("# nothing yet\n");
            Assert.Empty(empty.Dimensions);
        }

        [Fact]
        public void Network_failure_and_html_use_the_cached_list()
        {
            var cached = DimensionListFallback.Resolve(
                new Uri("http://ao-rebirth.com/new-dimensions/dimensions_v3.txt"),
                DimensionDownload.Fail("The connection was refused."),
                SampleDocuments.DimensionsV3);
            Assert.Equal(DimensionListOrigin.Cache, cached.Origin);
            Assert.True(cached.UsedFallback);
            Assert.Equal("AORebirth", cached.List.SelectDefault().DisplayName);
            Assert.Contains("refused", cached.Error);

            var html = DimensionListFallback.Resolve(
                null,
                DimensionDownload.Ok("<html>nope</html>"),
                SampleDocuments.DimensionsV3);
            Assert.True(html.UsedFallback);
            Assert.Contains("HTML", html.Error);

            var nothing = DimensionListFallback.Resolve(null, DimensionDownload.Fail("offline"), "");
            Assert.Equal(DimensionListOrigin.None, nothing.Origin);
            Assert.Empty(nothing.List.Dimensions);
            Assert.Equal("offline", nothing.Error);
        }

        [Fact]
        public async Task Http_client_reads_text_reports_failure_and_refuses_file_urls()
        {
            var port = FreePort();
            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
                listener.Start();
                var serve = Task.Run(() =>
                {
                    var context = listener.GetContext();
                    var agent = context.Request.UserAgent ?? "";
                    var body = Encoding.UTF8.GetBytes(agent.Contains("AORebirthLauncher")
                        ? SampleDocuments.DimensionsV3
                        : "missing-agent");
                    context.Response.StatusCode = 200;
                    context.Response.OutputStream.Write(body, 0, body.Length);
                    context.Response.OutputStream.Close();
                });

                var client = new HttpDimensionListClient();
                var download = await client.DownloadAsync(
                    new Uri("http://127.0.0.1:" + port + "/new-dimensions/dimensions_v3.txt"),
                    CancellationToken.None);
                await serve;
                listener.Stop();

                Assert.True(download.Success);
                Assert.Equal(4, DimensionListParser.Parse(download.Text).Dimensions.Count);
            }

            var closed = FreePort();
            var failed = await new HttpDimensionListClient().DownloadAsync(
                new Uri("http://127.0.0.1:" + closed + "/dimensions_v3.txt"),
                CancellationToken.None);
            Assert.False(failed.Success);
            Assert.Contains("failed", failed.Error);

            var blocked = await new HttpDimensionListClient().DownloadAsync(
                new Uri("file:///tmp/dimensions_v3.txt"),
                CancellationToken.None);
            Assert.False(blocked.Success);
            Assert.Contains("http", blocked.Error);
        }

        [Fact]
        public void Padded_live_dimension_rows_still_parse()
        {
            var text = "STARTINFO\n"
                + "description     =       Rubi-Ka\n"
                + "displayname     =       Rubi-Ka\n"
                + "connect         =       cm.d1.funcom.com\n"
                + "ports           =       7505\n"
                + "url             =\n"
                + "version         =       18.8.62\n"
                + "ENDINFO\n"
                + "STARTINFO\n"
                + "displayname     =       AORebirth\n"
                + "connect         =       2.24.96.30\n"
                + "ports           =       7500\n"
                + "ENDINFO\n";
            var list = DimensionListParser.Parse(text);
            Assert.Equal("AORebirth", list.SelectDefault().DisplayName);
            Assert.Equal(7500, list.SelectDefault().Port);
            Assert.Equal(DimensionOperator.Funcom, list.Dimensions[0].Operator);
        }

        [Fact]
        public async Task Live_dimension_list_loads_over_plain_http()
        {
            var config = DimensionServerConfig.Parse("ao-rebirth.com:80/new-dimensions/dimensions_v3.txt");
            Assert.Equal("ao-rebirth.com", config.Url.Host);
            Assert.Equal(80, config.Url.Port);
            Assert.Equal("/new-dimensions/dimensions_v3.txt", config.Url.AbsolutePath);
            Assert.Equal("http", config.Url.Scheme);

            var download = await new HttpDimensionListClient().DownloadAsync(config.Url, CancellationToken.None);
            Assert.True(download.Success, download.Error);
            var list = DimensionListParser.Parse(download.Text);
            Assert.Equal("AORebirth", list.SelectDefault().DisplayName);
            Assert.Contains(list.Dimensions, dimension => dimension.Operator == DimensionOperator.Funcom);
        }

        private static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}
