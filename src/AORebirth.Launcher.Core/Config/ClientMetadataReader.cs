using System;
using System.Collections.Generic;
using System.IO;
using AORebirth.Launcher.Core;

namespace AORebirth.Launcher.Core.Config
{
    public sealed class ClientMetadata
    {
        public ClientMetadata(
            string clientDirectory,
            DimensionServerConfig dimensionServer,
            AnarchyLauncherUrls launcherUrls,
            AnarchyCfg anarchy,
            VersionIdInfo version,
            MapIdInfo map,
            ClientPatchManifest patch,
            IReadOnlyList<string> readErrors)
        {
            ClientDirectory = clientDirectory ?? "";
            DimensionServer = dimensionServer ?? DimensionServerConfig.Parse("");
            LauncherUrls = launcherUrls ?? AnarchyLauncherUrls.Empty();
            Anarchy = anarchy ?? AnarchyCfg.Empty();
            Version = version ?? VersionIdInfo.Empty();
            Map = map ?? MapIdInfo.Empty();
            Patch = patch ?? ClientPatchManifest.Empty();
            ReadErrors = readErrors ?? Array.Empty<string>();
        }

        public string ClientDirectory { get; }

        public DimensionServerConfig DimensionServer { get; }

        public AnarchyLauncherUrls LauncherUrls { get; }

        public AnarchyCfg Anarchy { get; }

        public VersionIdInfo Version { get; }

        public MapIdInfo Map { get; }

        public ClientPatchManifest Patch { get; }

        public IReadOnlyList<string> ReadErrors { get; }

        public static ClientMetadata Empty(string clientDirectory)
        {
            return new ClientMetadata(
                clientDirectory,
                DimensionServerConfig.Parse(""),
                AnarchyLauncherUrls.Empty(),
                AnarchyCfg.Empty(),
                VersionIdInfo.Empty(),
                MapIdInfo.Empty(),
                ClientPatchManifest.Empty(),
                Array.Empty<string>());
        }
    }

    public sealed class ClientMetadataReader
    {
        private readonly IClientFileSystem _files;

        public ClientMetadataReader(IClientFileSystem files)
        {
            if (files == null)
                throw new ArgumentNullException("files");
            _files = files;
        }

        public ClientMetadata Read(string clientDirectory)
        {
            var directory = clientDirectory ?? "";
            var errors = new List<string>();
            if (directory.Trim().Length == 0)
                errors.Add("Client folder is not set.");
            else if (!_files.DirectoryExists(directory))
                errors.Add("Client folder does not exist.");

            var dimensionText = ReadFile(directory, ClientFileNames.DimensionServer, errors);
            var launcherText = ReadFile(directory, ClientFileNames.LauncherUrls, errors);
            var anarchyText = ReadFile(directory, ClientFileNames.AnarchyCfg, errors);
            var versionText = ReadFile(directory, ClientFileNames.VersionId, errors);
            var mapText = ReadFile(directory, ClientFileNames.MapId, errors);
            var patchText = ReadFile(directory, ClientFileNames.PatchInstall, errors);

            return new ClientMetadata(
                directory,
                dimensionText == null ? DimensionServerConfig.Parse("") : DimensionServerConfig.Parse(dimensionText),
                launcherText == null ? AnarchyLauncherUrls.Empty() : AnarchyLauncherUrls.Parse(launcherText),
                anarchyText == null ? AnarchyCfg.Empty() : AnarchyCfg.Parse(anarchyText),
                versionText == null ? VersionIdInfo.Empty() : VersionIdInfo.Parse(versionText),
                mapText == null ? MapIdInfo.Empty() : MapIdInfo.Parse(mapText),
                patchText == null ? ClientPatchManifest.Empty() : ClientPatchManifest.Parse(patchText),
                errors);
        }

        private string ReadFile(string directory, string name, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(directory))
                return null;

            string path;
            try
            {
                path = Path.Combine(directory, name);
            }
            catch (ArgumentException ex)
            {
                errors.Add("Could not read " + name + ": " + ex.Message);
                return null;
            }

            if (!_files.FileExists(path))
            {
                errors.Add("Missing " + name + ".");
                return null;
            }

            try
            {
                var text = _files.ReadAllText(path);
                if (text == null || text.Trim().Length == 0)
                {
                    errors.Add(name + " is empty.");
                    return "";
                }

                return text;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                errors.Add("Could not read " + name + ": " + ex.Message);
                return null;
            }
        }
    }
}
