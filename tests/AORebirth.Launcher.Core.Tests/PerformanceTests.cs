using System;
using System.IO;
using System.IO.Compression;
using System.Formats.Tar;
using AORebirth.Launcher.Core.Performance;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class PerformanceTests
    {
        [Fact]
        public void Dxvk_conf_writes_fps_vsync_latency_and_hud()
        {
            var text = DxvkConfig.Render(new DxvkSettings
            {
                FrameRateCap = "144",
                VSync = true,
                LowLatency = true,
                Hud = "GPU + FPS"
            });
            Assert.Contains("d3d9.maxFrameRate = 144", text);
            Assert.Contains("d3d9.presentInterval = 1", text);
            Assert.Contains("d3d9.maxFrameLatency = 1", text);
            Assert.Contains("dxvk.hud = devinfo,fps,frametimes,gpuload", text);

            var unlimited = DxvkConfig.Render(new DxvkSettings
            {
                FrameRateCap = "Unlimited",
                VSync = false,
                LowLatency = false,
                Hud = "Off"
            });
            Assert.Contains("d3d9.maxFrameRate = 0", unlimited);
            Assert.Contains("d3d9.presentInterval = 0", unlimited);
            Assert.DoesNotContain("maxFrameLatency", unlimited);
            Assert.DoesNotContain("dxvk.hud", unlimited);

            Assert.Contains("dxvk.hud = fps", DxvkConfig.Render(new DxvkSettings
            {
                FrameRateCap = "60",
                Hud = "FPS",
                LowLatency = true
            }));
        }

        [Fact]
        public void Dxvk_archive_extracts_the_32_bit_d3d9_and_install_round_trips()
        {
            var payload = new byte[] { 0x4D, 0x5A, 0x44, 0x58 };
            byte[] packed;
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionLevel.Fastest, true))
                using (var writer = new TarWriter(gzip))
                {
                    var entry = new PaxTarEntry(TarEntryType.RegularFile, "dxvk-1.0/x32/d3d9.dll");
                    entry.DataStream = new MemoryStream(payload);
                    writer.WriteEntry(entry);
                }

                packed = output.ToArray();
            }

            var extracted = DxvkArchive.ExtractX32D3d9(new MemoryStream(packed));
            Assert.Equal(payload, extracted);

            var root = Path.Combine(Path.GetTempPath(), "aor-dxvk-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                File.WriteAllBytes(Path.Combine(root, "d3d9.dll"), new byte[] { 1, 2, 3 });
                DxvkInstallation.Install(root, extracted, DxvkConfig.Render(DxvkSettings.CreateDefault()));
                Assert.True(DxvkInstallation.IsActive(root));
                Assert.Equal(payload, File.ReadAllBytes(Path.Combine(root, "d3d9.dll")));
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(root, "d3d9.dll.bak")));
                DxvkInstallation.Remove(root);
                Assert.False(DxvkInstallation.IsActive(root));
                Assert.False(File.Exists(Path.Combine(root, "dxvk.conf")));
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(root, "d3d9.dll")));
            }
            finally
            {
                Directory.Delete(root, true);
            }

            Assert.Equal(
                "https://github.com/doitsujin/dxvk/releases/download/v2.5/dxvk-2.5.tar.gz",
                DxvkReleaseJson.FindTarGzUrl("{\"assets\":[{\"browser_download_url\":\"https://github.com/doitsujin/dxvk/releases/download/v2.5/dxvk-2.5.tar.gz\"}]}"));
        }

        [Fact]
        public void Large_address_aware_flag_is_detected_and_patched()
        {
            var image = new byte[0x100];
            image[0] = (byte)'M';
            image[1] = (byte)'Z';
            image[0x3C] = 0x80;
            image[0x80] = (byte)'P';
            image[0x81] = (byte)'E';
            var flags = (ushort)0x0102;
            image[0x80 + 22] = (byte)(flags & 0xFF);
            image[0x80 + 23] = (byte)(flags >> 8);
            Assert.False(LargeAddressAware.IsEnabled(image));

            var patched = LargeAddressAware.WithFlag(image);
            Assert.True(LargeAddressAware.IsEnabled(patched));
            ushort characteristics;
            int offset;
            Assert.True(LargeAddressAware.TryRead(patched, out characteristics, out offset));
            Assert.Equal((ushort)0x0122, characteristics);

            var already = new byte[0x100];
            already[0] = (byte)'M';
            already[1] = (byte)'Z';
            already[0x3C] = 0x80;
            already[0x80] = (byte)'P';
            already[0x81] = (byte)'E';
            already[0x80 + 22] = 0x22;
            already[0x80 + 23] = 0x01;
            Assert.True(LargeAddressAware.IsEnabled(already));
        }

        [Fact]
        public void Launcher_news_html_becomes_briefing_notes()
        {
            var html = "<p class=\"left_header_text\">AO-Rebirth private test server: Online</p>"
                + "<font color = lightblue>Account Dimension Reminder</b></font>"
                + "<p>Official Funcom dimensions remain available from the same server dropdown.</p>"
                + "<font color=lightblue>Update 18.8 is LIVE!</b></font>"
                + "<p>This update heralds the arrival of the New Graphics Engine open beta!</p>"
                + "<span class=\"tip\"><p>Visit the Discord today!</p></span>";
            var notes = LauncherNewsParser.Parse(html);
            Assert.Contains(notes, note => note.Title.Contains("private test server"));
            Assert.Contains(notes, note => note.Title == "Account Dimension Reminder" && note.Body.Contains("Funcom"));
            Assert.Contains(notes, note => note.Title == "Update 18.8 is LIVE!" && note.Body.Contains("New Graphics"));
            Assert.Contains(notes, note => note.Title == "Tip of the Day" && note.Body.Contains("Discord"));
            Assert.Empty(LauncherNewsParser.Parse(""));
        }

        [Theory]
        [InlineData("font> Hey, we have a Discord server!... <", "Hey, we have a Discord server!...")]
        [InlineData("b> Official Funcom dimensions... <", "Official Funcom dimensions...")]
        [InlineData("Changes to Dimension Services: b> <", "Changes to Dimension Services:")]
        public void Broken_html_fragments_become_plain_text(string raw, string expected)
        {
            Assert.Equal(expected, HtmlText.ToPlain(raw));
        }

        [Fact]
        public void Live_launcher_html_drops_split_tags_and_hides_empty_excerpts()
        {
            var html = "<p class=\"left_header_text\">AO-Rebirth private test server: Online</p>"
                + "<font color=lightblue><br>Live (RK-Rebirth): Online<br><br><font color=lightblue>AO-Rebirth: Online</font></font>"
                + "<font size=3>Hey, we have a Discord server! <br>To join, click the fancy Discord button above!</font>"
                + "<p><b><font color = lightblue>Account Dimension Reminder</b></font></p>"
                + "<p>Official Funcom dimensions remain available from the same server dropdown.</p>"
                + "<p><b><font color = lightblue>Changes to Dimension Services</b></font></p><p></p>"
                + "<p><b><font color = lightblue>Update 18.8 is LIVE!</b></font></p>"
                + "<p>This update heralds the arrival of the New Graphics Engine open beta!</p>";
            var notes = LauncherNewsParser.Parse(html);
            Assert.Contains(notes, note => (note.Title + " " + note.Body).Contains("Hey, we have a Discord server!"));
            Assert.Contains(notes, note => note.Title == "Account Dimension Reminder" && note.Body.Contains("Official Funcom dimensions"));
            Assert.Contains(notes, note => note.Title == "Changes to Dimension Services" && note.Excerpt.Length == 0);
            Assert.Contains(notes, note => note.Title == "Update 18.8 is LIVE!" && note.Excerpt.Contains("New Graphics"));
            for (var i = 0; i < notes.Count; i++)
            {
                var visible = notes[i].Title + " " + notes[i].Excerpt;
                Assert.DoesNotContain("font>", visible);
                Assert.DoesNotContain("b>", visible);
                Assert.False(visible.TrimEnd().EndsWith("<"));
            }

            Assert.Equal("", new BriefingNote("Changes to Dimension Services", "b> <").Excerpt);
            Assert.Equal("", new BriefingNote("Empty", " <b></b> ").Excerpt);
        }

        [Fact]
        public void Prefs_backup_zips_the_client_prefs_folder()
        {
            var root = Path.Combine(Path.GetTempPath(), "aor-prefs-" + Guid.NewGuid().ToString("N"));
            var prefs = Path.Combine(root, "Prefs");
            Directory.CreateDirectory(prefs);
            File.WriteAllText(Path.Combine(prefs, "char.ini"), "name=test");
            try
            {
                var zip = PrefsBackup.Create(root, "", new DateTime(2026, 12, 13, 18, 5, 6));
                Assert.True(File.Exists(zip));
                Assert.EndsWith("Prefs-20261213-180506.zip", zip);
                using (var archive = ZipFile.OpenRead(zip))
                {
                    Assert.Contains(archive.Entries, entry => entry.Name == "char.ini");
                }
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Gpu_preference_and_window_chrome_helpers()
        {
            Assert.False(DirectXGpuPreference.IsDedicated(""));
            Assert.Equal("GpuPreference=2;", DirectXGpuPreference.Enable(""));
            Assert.True(DirectXGpuPreference.IsDedicated(DirectXGpuPreference.Enable("SwapEffectUpgradeEnable=1;")));
            Assert.Equal("", DirectXGpuPreference.Disable("GpuPreference=2;"));
            var styled = WindowChromeStyle.Caption | WindowChromeStyle.ThickFrame | 0x10000000;
            var stripped = WindowChromeStyle.WithoutCaptionAndFrame(styled);
            Assert.Equal(0, stripped & WindowChromeStyle.Caption);
            Assert.Equal(0, stripped & WindowChromeStyle.ThickFrame);
            Assert.Equal("AboveNormal", CpuPriorityNames.Normalize("nope"));
            Assert.Equal("High", CpuPriorityNames.Normalize("high"));
        }
    }
}
