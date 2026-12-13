namespace AORebirth.Launcher.Core
{
    /// <summary>
    /// File names that live in an AORebirth client directory.
    /// </summary>
    public static class ClientFileNames
    {
        public const string GameExecutable = "AnarchyOnline.exe";
        public const string LegacyExecutable = "Anarchy.exe";
        public const string OfficialUpdater = "AnarchyPatcher.exe";
        public const string VersionProxy = "version.dll";
        public const string N3 = "N3.dll";
        public const string AnarchyCfg = "anarchy.cfg";
        public const string VersionId = "version.id";
        public const string MapId = "mapid.txt";
        public const string DimensionServer = "DimensionServer.url";
        public const string LauncherUrls = "AnarchyLauncher.url";
        public const string PatchInstall = "AORebirthClientPatch.install";

        public static readonly string[] MetadataFiles =
        {
            VersionProxy,
            N3,
            AnarchyCfg,
            VersionId,
            MapId,
            DimensionServer,
            LauncherUrls,
            PatchInstall
        };
    }
}
