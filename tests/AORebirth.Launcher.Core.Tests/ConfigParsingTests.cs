using System;
using System.IO;
using AORebirth.Launcher.Core.Config;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class ConfigParsingTests
    {
        [Fact]
        public void Parses_anarchy_cfg_version_map_and_launcher_urls()
        {
            var cfg = AnarchyCfg.Parse(Support.SampleDocuments.AnarchyCfg);
            Assert.Equal("cd_image", cfg.CdPath);
            Assert.Equal("Setupf", cfg.SetupPath);

            var version = VersionIdInfo.Parse("18.8.62_EP2\n");
            Assert.Equal("18.8.62_EP2", version.Raw);
            Assert.Equal("18.8.62", version.Version);
            Assert.Equal("EP2", version.Episode);

            var map = MapIdInfo.Parse("18.8.62.0_02.06.2023_15.50.17\n");
            Assert.Equal("18.8.62.0", map.ClientBuild);
            Assert.Equal("02.06.2023_15.50.17", map.Stamp);

            var urls = AnarchyLauncherUrls.Parse(Support.SampleDocuments.LauncherUrls);
            Assert.Equal("http://ao-rebirth.com/launcher/index.html", urls.ShowUrl);
            Assert.Equal(urls.ShowUrl, urls.NewsUrl);
            Assert.Equal("http://ao-rebirth.com/account/", urls.AccountUrl);
            Assert.Equal("http://ao-rebirth.com/launcher/index.html", urls.LoginUrl);
            Assert.Equal("http://ao-rebirth.com/support/errors/", urls.ErrorUrl);
            Assert.True(WebUrls.IsHttp(urls.AccountUrl));
            Assert.False(WebUrls.IsHttp("javascript:alert(1)"));
            Assert.False(WebUrls.IsHttp("file:///C:/secret"));
        }

        [Fact]
        public void Parses_dimension_server_without_a_scheme_and_as_a_key()
        {
            var raw = DimensionServerConfig.Parse("ao-rebirth.com:80/new-dimensions/dimensions_v3.txt");
            Assert.Equal("", raw.Error);
            Assert.Equal("ao-rebirth.com", raw.Url.Host);
            Assert.Equal(80, raw.Url.Port);
            Assert.Equal("/new-dimensions/dimensions_v3.txt", raw.Url.AbsolutePath);
            Assert.Equal("http", raw.Url.Scheme);

            var keyed = DimensionServerConfig.Parse("URL=http://ao-rebirth.com/new-dimensions/dimensions_v3.txt\n");
            Assert.Equal("ao-rebirth.com", keyed.Url.Host);
            Assert.Equal("/new-dimensions/dimensions_v3.txt", keyed.Url.AbsolutePath);

            var rejected = DimensionServerConfig.Parse("file:///tmp/dimensions_v3.txt");
            Assert.Null(rejected.Url);
            Assert.Contains("http", rejected.Error);
        }

        [Fact]
        public void Parses_patch_manifest_and_normalizes_hashes()
        {
            var dashed = "ba7816bf-8f01-cfea-4141-40de5dae2223-b00361a3-96177a9c-b410ff61-f20015ad";
            var manifest = ClientPatchManifest.Parse(
                "Product=AORebirth\n"
                + "Version=18.8.62_EP2\n"
                + "ProxySha256=0x" + dashed + "\n"
                + "N3Sha256=BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD\n"
                + "SourceSha=abc123\n");

            Assert.Equal("AORebirth", manifest.Product);
            Assert.Equal("18.8.62_EP2", manifest.Version);
            Assert.Equal("abc123", manifest.SourceSha);
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", manifest.NormalizedProxySha256);
            Assert.Equal(manifest.NormalizedProxySha256, manifest.NormalizedN3Sha256);
            Assert.Equal("", manifest.ProxyHashError);
            Assert.True(ClientVersions.Compatible("18.8.62_EP2", "18.8.62"));
            Assert.True(ClientVersions.Compatible("18.8.62_EP2", "18.8.62.0"));
            Assert.False(ClientVersions.Compatible("18.8.62_EP2", "19.0.0"));
        }

        [Fact]
        public void Sha256_of_abc_matches_the_known_vector()
        {
            var hash = Sha256Hex.Compute(System.Text.Encoding.ASCII.GetBytes("abc"));
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hash);
            Assert.True(Sha256Hex.Matches(hash.ToUpperInvariant(), "0x" + hash));
            Assert.False(Sha256Hex.TryNormalize("abc", out _));
        }

        [Fact]
        public void Core_sources_do_not_reference_the_unity_engine()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            string core = null;
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, "src", "AORebirth.Launcher.Core");
                if (Directory.Exists(candidate))
                {
                    core = candidate;
                    break;
                }

                dir = dir.Parent;
            }

            Assert.False(string.IsNullOrEmpty(core));
            var files = Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            for (var i = 0; i < files.Length; i++)
            {
                var text = File.ReadAllText(files[i]);
                Assert.DoesNotContain("UnityEngine", text);
            }
        }
    }
}
