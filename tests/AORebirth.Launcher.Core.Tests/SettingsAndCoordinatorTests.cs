using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AORebirth.Launcher.Core;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Integrity;
using AORebirth.Launcher.Core.Session;
using AORebirth.Launcher.Core.Settings;
using AORebirth.Launcher.Core.Tests.Support;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class SettingsAndCoordinatorTests
    {
        [Fact]
        public void Settings_round_trip_escapes_text_and_clamps_isolation()
        {
            var settings = LauncherSettings.CreateDefault();
            settings.ClientDirectory = @"G:\AO Rebirth";
            settings.SelectedDimensionId = "aorebirth@2.24.96.30:7500";
            settings.AdditionalLaunchArguments = "say \"hi\"\\";
            settings.DryRun = true;
            settings.MinimizeAfterLaunch = false;
            settings.IsolateFromOfficialUpdater = false;
            settings.CachedDimensionList = "STARTINFO\nline \"quoted\"\nENDINFO";
            settings.CachedDimensionListUrl = "http://ao-rebirth.com/new-dimensions/dimensions_v3.txt";

            var parsed = LauncherSettingsJson.Parse(LauncherSettingsJson.Serialize(settings));
            Assert.True(parsed.IsolationClamped);
            Assert.True(parsed.Settings.IsolateFromOfficialUpdater);
            Assert.Equal(settings.ClientDirectory, parsed.Settings.ClientDirectory);
            Assert.Equal(settings.SelectedDimensionId, parsed.Settings.SelectedDimensionId);
            Assert.Equal(settings.AdditionalLaunchArguments, parsed.Settings.AdditionalLaunchArguments);
            Assert.True(parsed.Settings.DryRun);
            Assert.False(parsed.Settings.MinimizeAfterLaunch);
            Assert.Equal(settings.CachedDimensionList, parsed.Settings.CachedDimensionList);
            Assert.Equal(settings.CachedDimensionListUrl, parsed.Settings.CachedDimensionListUrl);

            var broken = LauncherSettingsJson.Parse("{");
            Assert.False(string.IsNullOrEmpty(broken.ParseError));
            Assert.Equal(ClientFileNames.GameExecutable, broken.Settings.LaunchExecutable);
            Assert.True(broken.Settings.MinimizeAfterLaunch);

            var legacy = LauncherSettingsJson.Parse("{\"dryRun\":false}");
            Assert.True(legacy.Settings.MinimizeAfterLaunch);
        }

        [Fact]
        public void Json_store_persists_and_keeps_isolation_on()
        {
            var path = Path.Combine(Path.GetTempPath(), "aorebirth-launcher-tests", Guid.NewGuid().ToString("N"), "settings.json");
            var store = new JsonSettingsStore(path);
            var settings = LauncherSettings.CreateDefault();
            settings.ClientDirectory = @"G:\AO Rebirth";
            settings.IsolateFromOfficialUpdater = false;
            store.Save(settings);

            var loaded = store.Load();
            Assert.False(loaded.CreatedNew);
            Assert.False(loaded.IsolationClamped);
            Assert.True(loaded.Settings.IsolateFromOfficialUpdater);
            Assert.Equal(@"G:\AO Rebirth", loaded.Settings.ClientDirectory);
            Assert.Contains("\"isolateFromOfficialUpdater\": true", File.ReadAllText(path));
            Directory.Delete(Path.GetDirectoryName(path), true);
        }

        [Fact]
        public void Default_client_directory_is_used_only_when_present_and_unset()
        {
            var files = new MemoryFiles();
            Assert.Equal("", ClientDirectoryDefaults.Resolve(files, ""));
            Assert.Equal(@"D:\Games\AO", ClientDirectoryDefaults.Resolve(files, @"D:\Games\AO"));

            files.AddDirectory(ClientDirectoryDefaults.WindowsDefault);
            Assert.Equal(ClientDirectoryDefaults.WindowsDefault, ClientDirectoryDefaults.Resolve(files, "  "));
            Assert.Equal(@"D:\Games\AO", ClientDirectoryDefaults.Resolve(files, @"D:\Games\AO"));

            var resolved = LauncherSettingsPaths.Resolve(
                @"D:\custom\settings.json",
                @"C:\Users\ao\AppData\Roaming",
                @"C:\Users\ao");
            Assert.Equal(@"D:\custom\settings.json", resolved);
            var normal = LauncherSettingsPaths.Resolve(null, @"C:\Users\ao\AppData\Roaming", @"C:\Users\ao");
            Assert.EndsWith(Path.Combine("AORebirthLauncher", "settings.json"), normal);
        }

        [Fact]
        public async Task Coordinator_defaults_verifies_and_launches_without_the_patcher()
        {
            var files = ClientBuilder.CreateValid(true, true);
            var dimensions = new FakeDimensions();
            dimensions.Handler = url => DimensionDownload.Ok(SampleDocuments.DimensionsV3);
            var process = new RecordingProcess();
            var store = new MemorySettings();
            var coordinator = new LauncherCoordinator(files, dimensions, process, store);

            var loaded = coordinator.LoadSettings();
            Assert.True(loaded.CreatedNew);
            Assert.True(loaded.AppliedDefaultDirectory);
            Assert.Equal(ClientBuilder.Root, loaded.Settings.ClientDirectory);
            Assert.True(loaded.Settings.IsolateFromOfficialUpdater);

            var snapshot = await coordinator.RefreshDimensionsAsync(loaded.Settings, CancellationToken.None);
            Assert.Equal("ao-rebirth.com", dimensions.LastUrl.Host);
            Assert.Equal("/new-dimensions/dimensions_v3.txt", dimensions.LastUrl.AbsolutePath);
            Assert.Equal("AORebirth", snapshot.SelectedDimension.DisplayName);
            Assert.Equal(DimensionOperator.AORebirth, snapshot.SelectedDimension.Operator);
            Assert.Equal("AORebirth", snapshot.DisplayDimensions[0].DisplayName);
            Assert.Equal(IntegrityBadge.Verified, snapshot.Validation.BadgeTone);
            Assert.True(snapshot.Plan.CanLaunch);
            Assert.Equal("IA509614082 IP7500 DU", snapshot.Plan.Arguments);
            Assert.Contains("2.24.96.30:7500", string.Join(" ", snapshot.Log));
            Assert.DoesNotContain("AnarchyPatcher", snapshot.Plan.Arguments);
            Assert.Equal(ClientBuilder.Root, snapshot.Plan.WorkingDirectory);
            Assert.Contains("Ready to launch AORebirth", snapshot.Status);

            var started = coordinator.Launch(snapshot);
            Assert.True(started.Started);
            Assert.Single(process.Starts);
            Assert.Equal(ClientFileNames.GameExecutable, Path.GetFileName(process.Starts[0].FileName));
            Assert.DoesNotContain("AnarchyPatcher", process.Starts[0].FileName);

            snapshot.Settings.DryRun = true;
            var preview = coordinator.Launch(snapshot);
            Assert.True(preview.DryRun);
            Assert.Single(process.Starts);
        }

        [Fact]
        public async Task Offline_download_keeps_the_saved_list_and_a_bad_settings_file_is_left_alone()
        {
            var files = ClientBuilder.CreateValid(true, false);
            var dimensions = new FakeDimensions();
            dimensions.Handler = url => DimensionDownload.Fail("The connection was refused.");
            var store = new MemorySettings();
            var settings = LauncherSettings.CreateDefault();
            settings.ClientDirectory = ClientBuilder.Root;
            settings.CachedDimensionList = SampleDocuments.DimensionsV3;
            store.Save(settings);
            var savesAfterSeed = store.Saves;

            var coordinator = new LauncherCoordinator(files, dimensions, new RecordingProcess(), store);
            var snapshot = await coordinator.RefreshDimensionsAsync(settings, CancellationToken.None);
            Assert.True(snapshot.Dimensions.UsedFallback);
            Assert.Equal(4, snapshot.Dimensions.List.Dimensions.Count);
            Assert.Equal("AORebirth", snapshot.SelectedDimension.DisplayName);
            Assert.Contains("refused", string.Join("\n", snapshot.Log));
            Assert.True(snapshot.Plan.CanLaunch);

            var broken = new MemorySettings();
            broken.Seed("{");
            var brokenLoad = new LauncherCoordinator(files, dimensions, new RecordingProcess(), broken).LoadSettings();
            Assert.False(string.IsNullOrEmpty(brokenLoad.ParseError));
            Assert.Equal(0, broken.Saves);
            Assert.Equal("{", broken.Text);
            Assert.True(savesAfterSeed >= 1);
        }

        [Fact]
        public async Task File_urls_are_not_requested()
        {
            var files = ClientBuilder.CreateValid(true, false);
            files.AddText(Path.Combine(ClientBuilder.Root, ClientFileNames.DimensionServer), "file:///etc/passwd\n");
            var dimensions = new FakeDimensions();
            dimensions.Handler = url => throw new InvalidOperationException("should not download");
            var coordinator = new LauncherCoordinator(files, dimensions, new RecordingProcess(), new MemorySettings());
            var settings = LauncherSettings.CreateDefault();
            settings.ClientDirectory = ClientBuilder.Root;
            var snapshot = await coordinator.RefreshDimensionsAsync(settings, CancellationToken.None);
            Assert.Equal(0, dimensions.Calls);
            Assert.Contains("http", string.Join("\n", snapshot.Log));
            Assert.Empty(snapshot.Dimensions.List.Dimensions);
        }

        [Fact]
        public void Turning_isolation_off_in_a_file_is_saved_back_on()
        {
            var files = new MemoryFiles();
            var store = new MemorySettings();
            store.Seed("{\n  \"isolateFromOfficialUpdater\": false\n}\n");
            var coordinator = new LauncherCoordinator(files, new FakeDimensions(), new RecordingProcess(), store);
            var loaded = coordinator.LoadSettings();
            Assert.True(loaded.IsolationClamped);
            Assert.True(loaded.Settings.IsolateFromOfficialUpdater);
            Assert.Contains("\"isolateFromOfficialUpdater\": true", store.Text);
        }
    }
}
