using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using AORebirth.Launcher.Core.Performance;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class PlayerToolsTests
    {
        [Fact]
        public void Manifest_diff_reports_missing_modified_and_extra_but_not_user_data()
        {
            var manifest = ClientManifest.Parse("{\"version\":\"18.8\",\"baseUrl\":\"https://example/client/\",\"files\":["
                + "{\"path\":\"AnarchyOnline.exe\",\"size\":4,\"sha256\":\"aaaa\"},"
                + "{\"path\":\"N3.dll\",\"size\":2,\"sha256\":\"bbbb\"},"
                + "{\"path\":\"Prefs/Prefs.xml\",\"size\":1,\"sha256\":\"cccc\"}"
                + "]}");
            Assert.Equal("18.8", manifest.Version);
            Assert.Equal(3, manifest.Files.Count);
            var actual = new Dictionary<string, ManifestEntry>(StringComparer.OrdinalIgnoreCase);
            actual["AnarchyOnline.exe"] = new ManifestEntry { Path = "AnarchyOnline.exe", Size = 9, Sha256 = "ffff" };
            actual["Screenshots/shot.png"] = new ManifestEntry { Path = "Screenshots/shot.png", Size = 3, Sha256 = "dddd" };
            actual["d3d9.dll"] = new ManifestEntry { Path = "d3d9.dll", Size = 8, Sha256 = "eeee" };
            actual["AnarchyPatcher.exe"] = new ManifestEntry { Path = "AnarchyPatcher.exe", Size = 8, Sha256 = "1111" };
            var diff = ManifestDiff.Compare(manifest, actual);
            Assert.Contains("N3.dll", diff.Missing);
            Assert.Contains("AnarchyOnline.exe", diff.Modified);
            Assert.DoesNotContain(diff.Missing, item => item.IndexOf("Prefs", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.Empty(diff.Extra);
        }

        [Fact]
        public void Atomic_repair_rejects_a_bad_hash_and_replaces_with_a_backup()
        {
            var root = Path.Combine(Path.GetTempPath(), "aor-repair-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var dest = Path.Combine(root, "N3.dll");
                File.WriteAllBytes(dest, new byte[] { 1, 2, 3 });
                var good = new byte[] { 9, 9 };
                Assert.Throws<InvalidDataException>(() => AtomicRepair.Commit(dest, good, "deadbeef", Path.Combine(root, "bak")));
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(dest));
                var hash = AORebirth.Launcher.Core.Config.Sha256Hex.Compute(good);
                AtomicRepair.Commit(dest, good, hash, Path.Combine(root, "bak"));
                Assert.Equal(good, File.ReadAllBytes(dest));
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(root, "bak", "N3.dll.replaced")));
                Assert.False(File.Exists(dest + ".download"));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Backup_round_trip_prunes_old_zips()
        {
            var root = Path.Combine(Path.GetTempPath(), "aor-bak-" + Guid.NewGuid().ToString("N"));
            var client = Path.Combine(root, "client", "Prefs");
            var account = Path.Combine(root, "account");
            var backups = Path.Combine(root, "Backups");
            Directory.CreateDirectory(client);
            Directory.CreateDirectory(account);
            File.WriteAllText(Path.Combine(client, "ui.xml"), "<ui/>");
            File.WriteAllText(Path.Combine(account, "chat.xml"), "<chat/>");
            try
            {
                var first = SettingsArchive.Create(client, account, backups, new DateTime(2026, 12, 13, 1, 0, 0));
                SettingsArchive.Create(client, account, backups, new DateTime(2026, 12, 13, 2, 0, 0));
                SettingsArchive.Create(client, account, backups, new DateTime(2026, 12, 13, 3, 0, 0));
                Assert.Equal(3, SettingsArchive.List(backups).Count);
                SettingsArchive.Prune(backups, 2);
                var left = SettingsArchive.List(backups);
                Assert.Equal(2, left.Count);
                Assert.DoesNotContain(left, item => item == first);

                File.Delete(Path.Combine(client, "ui.xml"));
                SettingsArchive.Restore(left[0], client, account);
                Assert.Equal("<ui/>", File.ReadAllText(Path.Combine(client, "ui.xml")));
                using (var zip = ZipFile.OpenRead(left[0]))
                    Assert.Contains(zip.Entries, entry => entry.FullName.IndexOf("chat.xml", StringComparison.OrdinalIgnoreCase) >= 0);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Crash_codes_discord_frames_and_render_scale()
        {
            Assert.False(CrashExit.IsAbnormal(0));
            Assert.True(CrashExit.IsAbnormal(CrashExit.FromUnsigned(0xC0000374)));
            Assert.True(CrashExit.IsAbnormal(1));
            var redacted = CrashReportText.RedactPrefs("<Root>\n<Value name=\"Password\" value=\"secret\" />\n<Value name=\"DisplayWidth\" value=\"1024\" />\n</Root>");
            Assert.DoesNotContain("secret", redacted);
            Assert.Contains("DisplayWidth", redacted);

            Assert.False(DiscordPresence.ShouldConnect(true, ""));
            Assert.True(DiscordPresence.ShouldConnect(true, "123"));
            var frame = DiscordPresence.Frame(0, DiscordPresence.HandshakeJson("123"));
            Assert.Equal(0, BitConverter.ToInt32(frame, 0));
            Assert.Equal(frame.Length - 8, BitConverter.ToInt32(frame, 4));
            var activity = DiscordPresence.ActivityJson("AORebirth", 100, 42);
            Assert.Contains("Playing AO Rebirth", activity);
            Assert.Contains("AORebirth", activity);

            int width;
            int height;
            RenderScale.Choose(3440, 1440, out width, out height);
            Assert.Equal(2580, width);
            Assert.Equal(1080, height);
            RenderScale.Choose(2560, 1440, out width, out height);
            Assert.Equal(1920, width);
            Assert.Equal(1080, height);
            Assert.Contains("Radeon Super Resolution", RenderScale.Instructions("AMD"));
            Assert.False(ReShadePolicy.AllowInstall(true));
            Assert.Contains("DXVK", ReShadePolicy.BlockedReason());
            Assert.Contains("CAS.fx", ReShadePolicy.PresetText());
        }
    }
}
