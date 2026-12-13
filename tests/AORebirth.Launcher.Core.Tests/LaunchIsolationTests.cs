using System;
using System.IO;
using AORebirth.Launcher.Core;
using AORebirth.Launcher.Core.Config;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Integrity;
using AORebirth.Launcher.Core.Launch;
using AORebirth.Launcher.Core.Tests.Support;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class LaunchIsolationTests
    {
        [Fact]
        public void Verified_client_launches_aorebirth_without_the_funcom_updater()
        {
            var files = ClientBuilder.CreateValid(includeCdImage: true, includeUpdater: true);
            var list = DimensionListParser.Parse(SampleDocuments.DimensionsV3);
            var metadata = new ClientMetadataReader(files).Read(ClientBuilder.Root);
            var validation = new ClientDirectoryValidator(files).Validate(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                metadata);
            Assert.Equal(IntegrityBadge.Verified, validation.BadgeTone);
            Assert.True(validation.PatcherPresent);
            Assert.False(validation.HasErrors);

            var process = new RecordingProcess();
            var service = new GameLaunchService(process);
            var plan = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                list.SelectDefault(),
                list.Dimensions,
                "-windowed"), validation);

            Assert.True(plan.CanLaunch);
            Assert.Equal("IA509614082 IP7500 DU -windowed", plan.Arguments);
            Assert.DoesNotContain("AnarchyPatcher", plan.Arguments);
            Assert.Equal(ClientBuilder.Root, plan.WorkingDirectory);
            Assert.Equal(ClientFileNames.GameExecutable, Path.GetFileName(plan.ExecutablePath));
            Assert.Contains("IA509614082 IP7500 DU -windowed", plan.CommandPreview);

            var started = service.Execute(plan, false);
            Assert.True(started.Started);
            Assert.Single(process.Starts);
            Assert.Equal(plan.ExecutablePath, process.Starts[0].FileName);
            Assert.Equal(ClientBuilder.Root, process.Starts[0].WorkingDirectory);
            Assert.Equal("IA509614082 IP7500 DU -windowed", process.Starts[0].Arguments);
            Assert.DoesNotContain("AnarchyPatcher", process.Starts[0].FileName);

            var preview = service.Execute(plan, true);
            Assert.True(preview.DryRun);
            Assert.False(preview.Started);
            Assert.Single(process.Starts);

            var info = SystemGameProcess.CreateStartInfo(process.Starts[0]);
            Assert.False(info.UseShellExecute);
            Assert.Equal(plan.ExecutablePath, info.FileName);
        }

        [Fact]
        public void Funcom_and_local_dimensions_get_different_arguments()
        {
            var list = DimensionListParser.Parse(SampleDocuments.DimensionsV3);
            var files = ClientBuilder.CreateValid(true, false);
            var validation = new ClientDirectoryValidator(files).Validate(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                new ClientMetadataReader(files).Read(ClientBuilder.Root));
            var service = new GameLaunchService(new RecordingProcess());

            var rubiKa = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                list.Dimensions[0],
                list.Dimensions,
                ""), validation);
            Assert.Equal("IA700453413 IP7505 DU", rubiKa.Arguments);
            Assert.Contains("37.18.192.41:7505", string.Join(" ", rubiKa.Diagnostics));

            var rubiKa2019 = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                list.Dimensions[1],
                list.Dimensions,
                ""), validation);
            Assert.Equal("IA700453413 IP7506 DU", rubiKa2019.Arguments);

            var local = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                list.Dimensions[3],
                list.Dimensions,
                ""), validation);
            Assert.Equal("IA16777343 IP7500 DU", local.Arguments);
            Assert.Contains("127.0.0.1:7500", string.Join(" ", local.Diagnostics));
            Assert.True(local.CanLaunch);

            var custom = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                list.SelectDefault(),
                list.Dimensions,
                "IP7501 DU"), validation);
            Assert.Equal("IP7501 DU", custom.Arguments);
        }

        [Theory]
        [InlineData("AnarchyPatcher.exe")]
        [InlineData("anarchypatcher.exe")]
        [InlineData("ANARCHYPATCHER.EXE")]
        [InlineData(@"..\AnarchyPatcher.exe")]
        [InlineData(@"C:\Funcom\Anarchy Online\AnarchyPatcher.exe")]
        public void Refuses_to_start_the_official_updater(string executable)
        {
            var files = ClientBuilder.CreateValid(true, true);
            var validation = new ClientDirectoryValidator(files).Validate(
                ClientBuilder.Root,
                executable,
                new ClientMetadataReader(files).Read(ClientBuilder.Root));
            var process = new RecordingProcess();
            var service = new GameLaunchService(process);
            var plan = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                executable,
                null,
                Array.Empty<Dimension>(),
                ""), validation);

            Assert.False(plan.CanLaunch);
            var result = service.Execute(plan, false);
            Assert.True(result.Blocked);
            Assert.False(result.Started);
            Assert.Empty(process.Starts);
        }

        [Fact]
        public void Refuses_arguments_that_mention_the_updater_and_forged_plans()
        {
            var files = ClientBuilder.CreateValid(true, true);
            var list = DimensionListParser.Parse(SampleDocuments.DimensionsV3);
            var validation = new ClientDirectoryValidator(files).Validate(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                new ClientMetadataReader(files).Read(ClientBuilder.Root));
            var process = new RecordingProcess();
            var service = new GameLaunchService(process);
            var plan = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                list.SelectDefault(),
                list.Dimensions,
                "IP7500 DU AnarchyPatcher.exe /silent"), validation);

            Assert.False(plan.CanLaunch);
            Assert.Equal(IsolationMessages.ArgumentsBlocked, plan.BlockReason);
            Assert.True(service.Execute(plan, true).Blocked);
            Assert.Empty(process.Starts);

            var forged = new LaunchPlan(
                true,
                "",
                Path.Combine(ClientBuilder.Root, ClientFileNames.OfficialUpdater),
                ClientBuilder.Root,
                "IP7500 DU",
                "preview",
                Array.Empty<string>());
            Assert.True(service.Execute(forged, false).Blocked);

            var forgedArgs = new LaunchPlan(
                true,
                "",
                Path.Combine(ClientBuilder.Root, ClientFileNames.GameExecutable),
                ClientBuilder.Root,
                "cmd /c AnarchyPatcher.exe",
                "preview",
                Array.Empty<string>());
            Assert.True(service.Execute(forgedArgs, false).Blocked);
            Assert.Empty(process.Starts);

            var system = new SystemGameProcess();
            Assert.Throws<InvalidOperationException>(() => system.Start(
                new ProcessLaunchRequest(ClientFileNames.OfficialUpdater, "", ClientBuilder.Root)));
        }

        [Fact]
        public void Hash_mismatch_blocks_launch_and_a_missing_cd_folder_does_not()
        {
            var mismatch = ClientBuilder.CreateValid(true, false);
            mismatch.AddText(
                Path.Combine(ClientBuilder.Root, ClientFileNames.PatchInstall),
                SampleDocuments.Patch(new string('a', 64), HashSamples.N3Hash));
            var metadata = new Config.ClientMetadataReader(mismatch).Read(ClientBuilder.Root);
            var validation = new ClientDirectoryValidator(mismatch).Validate(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                metadata);
            Assert.Equal(IntegrityState.Mismatch, validation.Proxy.State);
            Assert.Equal(IntegrityState.Match, validation.N3.State);
            Assert.Equal(IntegrityBadge.Mismatch, validation.BadgeTone);
            Assert.True(validation.HasErrors);

            var service = new GameLaunchService(new RecordingProcess());
            var blocked = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                null,
                Array.Empty<Dimension>(),
                ""), validation);
            Assert.False(blocked.CanLaunch);
            Assert.Contains("version.dll", blocked.BlockReason);

            var missingCd = ClientBuilder.CreateValid(false, false);
            var cdReport = new ClientDirectoryValidator(missingCd).Validate(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                new Config.ClientMetadataReader(missingCd).Read(ClientBuilder.Root));
            Assert.Equal(IntegrityBadge.Verified, cdReport.BadgeTone);
            Assert.Contains(cdReport.Issues, issue => issue.Message.Contains("ANARCHY_CD"));
            var allowed = service.Prepare(new LaunchRequest(
                ClientBuilder.Root,
                ClientFileNames.GameExecutable,
                null,
                Array.Empty<Dimension>(),
                ""), cdReport);
            Assert.True(allowed.CanLaunch);
        }

        [Fact]
        public void Real_files_round_trip_through_sha256()
        {
            var root = Path.Combine(Path.GetTempPath(), "aorebirth-launcher-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var proxyPath = Path.Combine(root, ClientFileNames.VersionProxy);
                File.WriteAllBytes(proxyPath, HashSamples.ProxyBytes);
                var hash = Sha256Hex.Compute(File.ReadAllBytes(proxyPath));
                Assert.Equal(HashSamples.ProxyHash, hash);
                Assert.True(new SystemClientFileSystem().FileExists(proxyPath));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
