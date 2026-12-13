using System.IO;
using AORebirth.Launcher.Core;

namespace AORebirth.Launcher.Core.Tests.Support
{
    internal static class ClientBuilder
    {
        public const string Root = @"G:\AO Rebirth";

        public static MemoryFiles CreateValid(bool includeCdImage, bool includeUpdater)
        {
            var files = new MemoryFiles();
            files.AddDirectory(Root);
            if (includeCdImage)
                files.AddDirectory(Path.Combine(Root, "cd_image"));

            files.AddBytes(Path.Combine(Root, ClientFileNames.GameExecutable), new byte[] { 0x4D, 0x5A });
            files.AddBytes(Path.Combine(Root, ClientFileNames.LegacyExecutable), new byte[] { 0x4D, 0x5A });
            files.AddBytes(Path.Combine(Root, ClientFileNames.VersionProxy), HashSamples.ProxyBytes);
            files.AddBytes(Path.Combine(Root, ClientFileNames.N3), HashSamples.N3Bytes);
            files.AddText(Path.Combine(Root, ClientFileNames.AnarchyCfg), SampleDocuments.AnarchyCfg);
            files.AddText(Path.Combine(Root, ClientFileNames.VersionId), "18.8.62_EP2\n");
            files.AddText(Path.Combine(Root, ClientFileNames.MapId), "18.8.62.0_02.06.2023_15.50.17\n");
            files.AddText(
                Path.Combine(Root, ClientFileNames.DimensionServer),
                "ao-rebirth.com:80/new-dimensions/dimensions_v3.txt\n");
            files.AddText(Path.Combine(Root, ClientFileNames.LauncherUrls), SampleDocuments.LauncherUrls);
            files.AddText(
                Path.Combine(Root, ClientFileNames.PatchInstall),
                SampleDocuments.Patch(HashSamples.ProxyHash, HashSamples.N3Hash));
            if (includeUpdater)
                files.AddBytes(Path.Combine(Root, ClientFileNames.OfficialUpdater), new byte[] { 0x4D, 0x5A });
            return files;
        }
    }
}
