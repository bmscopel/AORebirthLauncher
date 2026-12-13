using System;
using System.IO;
using AORebirth.Launcher.Core.Performance;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class PrefsTests
    {
        private const string Sample = "<?xml version=\"1.0\"?>\r\n"
            + "<Root>\r\n"
            + "    <Value name=\"DisplayAnisotropicQuality\" value=\"16\" />\r\n"
            + "    <Value name=\"DisplayBitsPerPixel\" value=\"32\" />\r\n"
            + "    <Value name=\"DisplayBorderless\" value=\"false\" />\r\n"
            + "    <Value name=\"DisplayFXAAMode\" value=\"2\" />\r\n"
            + "    <Value name=\"DisplayFullscreen\" value=\"true\" />\r\n"
            + "    <Value name=\"DisplayHeight\" value=\"768\" />\r\n"
            + "    <Value name=\"DisplayWidth\" value=\"1024\" />\r\n"
            + "    <Value name=\"GUIName\" value='&quot;Default&quot;' />\r\n"
            + "    <Value name=\"PlayIntro\" value=\"1\" />\r\n"
            + "    <Value name=\"SoundOnOff\" value=\"true\" />\r\n"
            + "    <Value name=\"ChatFont\" value='&quot;Verdana&quot;' />\r\n"
            + "    <Archive name=\"LauncherConfig\">\r\n"
            + "        <Value name=\"DisplayWidth\" value=\"111\" />\r\n"
            + "        <Value name=\"Note\" value='&quot;Verdana&quot;' />\r\n"
            + "    </Archive>\r\n"
            + "</Root>\r\n";

        [Fact]
        public void Read_parses_the_live_prefs_shape()
        {
            var path = WriteSample();
            try
            {
                var settings = AoPrefsService.ReadDisplaySettings(path);
                Assert.Equal(1024, settings.DisplayWidth);
                Assert.Equal(768, settings.DisplayHeight);
                Assert.True(settings.DisplayFullscreen);
                Assert.False(settings.DisplayBorderless);
                Assert.Equal(AoDisplaySettings.ModeFullscreen, settings.Mode);
                Assert.Equal(2, settings.DisplayFXAAMode);
                Assert.Equal(16, settings.DisplayAnisotropicQuality);
                Assert.Equal(1, settings.PlayIntro);
                Assert.Equal("Default", settings.GuiName);
                Assert.Equal("1024×768 · Fullscreen", settings.BadgeText());
            }
            finally
            {
                Directory.Delete(Path.GetDirectoryName(path), true);
            }
        }

        [Fact]
        public void Write_updates_display_keys_and_keeps_quoted_strings_and_archive()
        {
            var path = WriteSample();
            try
            {
                var settings = AoPrefsService.ReadDisplaySettings(path);
                settings.DisplayWidth = 3440;
                settings.DisplayHeight = 1440;
                settings.SetMode(AoDisplaySettings.ModeBorderless);
                settings.DisplayFXAAMode = 0;
                settings.DisplayAnisotropicQuality = 8;
                settings.PlayIntro = 0;
                settings.GuiName = "MySkin";
                AoPrefsService.WriteDisplaySettings(path, settings);

                var text = File.ReadAllText(path);
                Assert.Contains("<Value name=\"DisplayWidth\" value=\"3440\" />", text);
                Assert.Contains("<Value name=\"DisplayHeight\" value=\"1440\" />", text);
                Assert.Contains("<Value name=\"DisplayFullscreen\" value=\"false\" />", text);
                Assert.Contains("<Value name=\"DisplayBorderless\" value=\"true\" />", text);
                Assert.Contains("<Value name=\"DisplayFXAAMode\" value=\"0\" />", text);
                Assert.Contains("<Value name=\"DisplayAnisotropicQuality\" value=\"8\" />", text);
                Assert.Contains("<Value name=\"PlayIntro\" value=\"0\" />", text);
                Assert.Contains("<Value name=\"GUIName\" value='&quot;MySkin&quot;' />", text);
                Assert.Contains("<Value name=\"ChatFont\" value='&quot;Verdana&quot;' />", text);
                Assert.Contains("<Value name=\"SoundOnOff\" value=\"true\" />", text);
                Assert.Contains("<Value name=\"DisplayBitsPerPixel\" value=\"32\" />", text);
                Assert.Contains("<Archive name=\"LauncherConfig\">\r\n        <Value name=\"DisplayWidth\" value=\"111\" />\r\n        <Value name=\"Note\" value='&quot;Verdana&quot;' />\r\n    </Archive>", text);
                Assert.Contains("<?xml version=\"1.0\"?>", text);

                var roundTrip = AoPrefsService.ReadDisplaySettings(path);
                Assert.Equal(3440, roundTrip.DisplayWidth);
                Assert.Equal(1440, roundTrip.DisplayHeight);
                Assert.Equal(AoDisplaySettings.ModeBorderless, roundTrip.Mode);
                Assert.Equal(0, roundTrip.DisplayFXAAMode);
                Assert.Equal(8, roundTrip.DisplayAnisotropicQuality);
                Assert.Equal(0, roundTrip.PlayIntro);
                Assert.Equal("MySkin", roundTrip.GuiName);
                Assert.Equal("111", ExtractArchiveWidth(text));

                var backup = File.ReadAllText(path + ".bak");
                Assert.Contains("value=\"1024\"", backup);
                File.WriteAllText(path + ".bak", "original-backup");
                settings.DisplayFXAAMode = 3;
                AoPrefsService.WriteDisplaySettings(path, settings);
                Assert.Equal("original-backup", File.ReadAllText(path + ".bak"));
                Assert.Contains("value=\"3\"", File.ReadAllText(path));
            }
            finally
            {
                Directory.Delete(Path.GetDirectoryName(path), true);
            }
        }

        [Fact]
        public void Write_inserts_a_missing_value_before_root_close()
        {
            var xml = Sample.Replace("    <Value name=\"DisplayFXAAMode\" value=\"2\" />\r\n", "");
            var path = WriteRaw(xml);
            try
            {
                var settings = AoPrefsService.ReadDisplaySettings(path);
                Assert.Equal(2, settings.DisplayFXAAMode);
                settings.DisplayFXAAMode = 1;
                settings.SetMode(AoDisplaySettings.ModeWindowed);
                AoPrefsService.WriteDisplaySettings(path, settings);
                var text = File.ReadAllText(path);
                Assert.Contains("<Value name=\"DisplayFXAAMode\" value=\"1\" />", text);
                Assert.Contains("<Value name=\"DisplayFullscreen\" value=\"false\" />", text);
                Assert.Contains("<Value name=\"DisplayBorderless\" value=\"false\" />", text);
                Assert.Contains("<Value name=\"ChatFont\" value='&quot;Verdana&quot;' />", text);
                Assert.True(text.IndexOf("DisplayFXAAMode", StringComparison.Ordinal) < text.IndexOf("</Root>", StringComparison.Ordinal));
                Assert.Contains("<Archive name=\"LauncherConfig\">", text);
            }
            finally
            {
                Directory.Delete(Path.GetDirectoryName(path), true);
            }
        }

        [Fact]
        public void Find_prefers_the_client_prefs_then_the_newest_account_file()
        {
            var root = Path.Combine(Path.GetTempPath(), "aor-prefs-" + Guid.NewGuid().ToString("N"));
            var client = Path.Combine(root, "AO Rebirth");
            var local = Path.Combine(root, "Local");
            var older = Path.Combine(local, "Funcom", "Anarchy Online", "oldhash", "AO Rebirth", "Prefs", "Prefs.xml");
            var newer = Path.Combine(local, "Funcom", "Anarchy Online", "cd94a273", "AO Rebirth", "Prefs", "Prefs.xml");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(older));
                Directory.CreateDirectory(Path.GetDirectoryName(newer));
                File.WriteAllText(older, "<Root></Root>");
                File.WriteAllText(newer, "<Root></Root>");
                File.SetLastWriteTimeUtc(older, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                File.SetLastWriteTimeUtc(newer, new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc));

                Assert.Equal(newer, AoPrefsService.FindPrefsXmlPath(client, local));

                var portable = Path.Combine(client, "Prefs", "Prefs.xml");
                Directory.CreateDirectory(Path.GetDirectoryName(portable));
                File.WriteAllText(portable, "<Root></Root>");
                Assert.Equal(portable, AoPrefsService.FindPrefsXmlPath(client, local));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Gui_skins_always_include_default_and_cd_image_folders()
        {
            var root = Path.Combine(Path.GetTempPath(), "aor-gui-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.Equal(new[] { "Default" }, AoPrefsService.ListAvailableGuiSkins(root));
                Directory.CreateDirectory(Path.Combine(root, "cd_image", "gui", "Default"));
                Directory.CreateDirectory(Path.Combine(root, "cd_image", "gui", "Verdana"));
                Directory.CreateDirectory(Path.Combine(root, "cd_image", "gui", "Compact"));
                File.WriteAllText(Path.Combine(root, "cd_image", "gui", "not-a-skin.txt"), "x");
                var skins = AoPrefsService.ListAvailableGuiSkins(root);
                Assert.Equal(new[] { "Default", "Compact", "Verdana" }, skins);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Gui_skins_include_the_account_gui_folder_and_unknown_names_are_kept()
        {
            var root = Path.Combine(Path.GetTempPath(), "aor-gui-both-" + Guid.NewGuid().ToString("N"));
            var client = Path.Combine(root, "AO Rebirth");
            var local = Path.Combine(root, "Local");
            var prefs = Path.Combine(local, "Funcom", "Anarchy Online", "cd94a273", "AO Rebirth", "Prefs", "Prefs.xml");
            try
            {
                Directory.CreateDirectory(Path.Combine(client, "cd_image", "gui", "Verdana"));
                Directory.CreateDirectory(Path.Combine(local, "Funcom", "Anarchy Online", "cd94a273", "AO Rebirth", "Gui", "AORebirth"));
                var skins = AoPrefsService.ListAvailableGuiSkins(client, local);
                Assert.Equal(new[] { "Default", "AORebirth", "Verdana" }, skins);

                Directory.CreateDirectory(Path.GetDirectoryName(prefs));
                File.WriteAllText(prefs, Sample.Replace("&quot;Default&quot;", "&quot;AORebirth&quot;"));
                var settings = AoPrefsService.ReadDisplaySettings(prefs);
                Assert.Equal("AORebirth", settings.GuiName);
                settings.DisplayWidth = 1920;
                settings.GuiName = "Default";
                var withoutCustom = AoPrefsService.ListAvailableGuiSkins(client, Path.Combine(root, "missing-local"));
                Assert.DoesNotContain("AORebirth", withoutCustom);
                Assert.Equal("AORebirth", AoPrefsService.ResolveGuiName("AORebirth", "Default", withoutCustom));
                AoPrefsService.WriteDisplaySettings(prefs, settings, client, Path.Combine(root, "missing-local"));
                var kept = File.ReadAllText(prefs);
                Assert.Contains("<Value name=\"GUIName\" value='&quot;AORebirth&quot;' />", kept);
                Assert.Contains("<Value name=\"DisplayWidth\" value=\"1920\" />", kept);

                settings.GuiName = "Default";
                AoPrefsService.WriteDisplaySettings(prefs, settings, client, local);
                Assert.Contains("<Value name=\"GUIName\" value='&quot;Default&quot;' />", File.ReadAllText(prefs));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Resolution_list_puts_native_first_and_keeps_common_and_prefs_sizes()
        {
            var detected = new[]
            {
                new DisplayResolution { Width = 1920, Height = 1080 },
                new DisplayResolution { Width = 1280, Height = 720 },
                new DisplayResolution { Width = 1920, Height = 1080 }
            };
            var list = DisplayResolutions.Merge(detected, 1920, 1080, 1024, 768);
            Assert.Equal("1920 × 1080 (Native)", list[0].Label);
            Assert.Contains(list, item => item.Width == 3440 && item.Height == 1440);
            Assert.Contains(list, item => item.Width == 2560 && item.Height == 1440);
            Assert.Contains(list, item => item.Width == 2560 && item.Height == 1080);
            Assert.Contains(list, item => item.Width == 1600 && item.Height == 900);
            Assert.Contains(list, item => item.Width == 1024 && item.Height == 768);
            Assert.True(list[1].Width > list[list.Count - 1].Width || list[1].Height >= list[list.Count - 1].Height);
        }

        private static string ExtractArchiveWidth(string text)
        {
            var archive = text.IndexOf("<Archive", StringComparison.Ordinal);
            var slice = text.Substring(archive);
            var marker = "value=\"";
            var at = slice.IndexOf(marker, StringComparison.Ordinal);
            var start = at + marker.Length;
            var end = slice.IndexOf('"', start);
            return slice.Substring(start, end - start);
        }

        private static string WriteSample()
        {
            return WriteRaw(Sample);
        }

        private static string WriteRaw(string xml)
        {
            var dir = Path.Combine(Path.GetTempPath(), "aor-prefs-file-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "Prefs.xml");
            File.WriteAllText(path, xml);
            return path;
        }
    }
}
