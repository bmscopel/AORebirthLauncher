using System;
using System.Collections.Generic;
using System.IO;
using AORebirth.Launcher.Core;
using AORebirth.Launcher.Core.Config;
using AORebirth.Launcher.Core.Launch;

namespace AORebirth.Launcher.Core.Integrity
{
    public enum IssueSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public enum IntegrityState
    {
        NotChecked = 0,
        MissingFile = 1,
        MissingExpectedHash = 2,
        InvalidExpectedHash = 3,
        Match = 4,
        Mismatch = 5,
        Unreadable = 6
    }

    public sealed class ValidationIssue
    {
        public ValidationIssue(IssueSeverity severity, string message)
        {
            Severity = severity;
            Message = message ?? "";
        }

        public IssueSeverity Severity { get; }

        public string Message { get; }
    }

    public sealed class FileIntegrity
    {
        public FileIntegrity(string relativePath, IntegrityState state, string expectedHash, string actualHash, string message)
        {
            RelativePath = relativePath ?? "";
            State = state;
            ExpectedHash = expectedHash ?? "";
            ActualHash = actualHash ?? "";
            Message = message ?? "";
        }

        public string RelativePath { get; }

        public IntegrityState State { get; }

        public string ExpectedHash { get; }

        public string ActualHash { get; }

        public string Message { get; }

        public static FileIntegrity Missing(string relativePath)
        {
            return new FileIntegrity(relativePath, IntegrityState.MissingFile, "", "", relativePath + " is missing.");
        }
    }

    public sealed class ClientValidationReport
    {
        public ClientValidationReport(
            bool directoryExists,
            bool patcherPresent,
            FileIntegrity proxy,
            FileIntegrity n3,
            IReadOnlyList<ValidationIssue> issues)
        {
            DirectoryExists = directoryExists;
            PatcherPresent = patcherPresent;
            Proxy = proxy ?? FileIntegrity.Missing(ClientFileNames.VersionProxy);
            N3 = n3 ?? FileIntegrity.Missing(ClientFileNames.N3);
            Issues = issues ?? Array.Empty<ValidationIssue>();
        }

        public bool DirectoryExists { get; }

        public bool PatcherPresent { get; }

        public FileIntegrity Proxy { get; }

        public FileIntegrity N3 { get; }

        public IReadOnlyList<ValidationIssue> Issues { get; }

        public bool HasErrors
        {
            get
            {
                for (var i = 0; i < Issues.Count; i++)
                {
                    if (Issues[i].Severity == IssueSeverity.Error)
                        return true;
                }

                return false;
            }
        }

        public string FirstError
        {
            get
            {
                for (var i = 0; i < Issues.Count; i++)
                {
                    if (Issues[i].Severity == IssueSeverity.Error)
                        return Issues[i].Message;
                }

                return "";
            }
        }

        public string BadgeTone
        {
            get { return IntegrityBadge.Tone(this); }
        }

        public string BadgeLabel
        {
            get { return IntegrityBadge.Label(BadgeTone); }
        }
    }

    public static class IntegrityBadge
    {
        public const string Verified = "verified";
        public const string Mismatch = "mismatch";
        public const string Incomplete = "incomplete";
        public const string Unverified = "unverified";
        public const string Missing = "missing";

        public static string Tone(ClientValidationReport report)
        {
            if (report == null || !report.DirectoryExists)
                return Missing;
            if (report.Proxy.State == IntegrityState.Mismatch || report.N3.State == IntegrityState.Mismatch)
                return Mismatch;
            if (report.HasErrors)
                return Incomplete;
            if (report.Proxy.State == IntegrityState.Match && report.N3.State == IntegrityState.Match)
                return Verified;
            return Unverified;
        }

        public static string Label(string tone)
        {
            switch (tone)
            {
                case Verified:
                    return "VERIFIED";
                case Mismatch:
                    return "MISMATCH";
                case Incomplete:
                    return "INCOMPLETE";
                case Unverified:
                    return "UNVERIFIED";
                default:
                    return "NO CLIENT";
            }
        }
    }

    public sealed class ClientDirectoryValidator
    {
        private readonly IClientFileSystem _files;

        public ClientDirectoryValidator(IClientFileSystem files)
        {
            if (files == null)
                throw new ArgumentNullException("files");
            _files = files;
        }

        public ClientValidationReport Validate(string clientDirectory, string executableName, ClientMetadata metadata)
        {
            var issues = new List<ValidationIssue>();
            var directory = clientDirectory ?? "";
            var directoryExists = directory.Trim().Length > 0 && _files.DirectoryExists(directory);
            if (!directoryExists)
            {
                issues.Add(Error(directory.Trim().Length == 0
                    ? "Client folder is not set."
                    : "Client folder does not exist."));
                return new ClientValidationReport(
                    false,
                    false,
                    FileIntegrity.Missing(ClientFileNames.VersionProxy),
                    FileIntegrity.Missing(ClientFileNames.N3),
                    issues);
            }

            var executable = (executableName ?? "").Trim();
            if (executable.Length == 0)
            {
                issues.Add(Error("Launch executable is not set."));
            }
            else if (OfficialUpdaterIsolation.IsOfficialUpdater(executable))
            {
                issues.Add(Error(IsolationMessages.UpdaterBlocked));
            }
            else if (!OfficialUpdaterIsolation.IsSafeFileName(executable))
            {
                issues.Add(Error(IsolationMessages.PathBlocked));
            }
            else
            {
                RequireFile(directory, executable, issues);
            }

            RequireFile(directory, ClientFileNames.AnarchyCfg, issues);
            RequireFile(directory, ClientFileNames.VersionId, issues);
            RequireFile(directory, ClientFileNames.MapId, issues);
            RequireFile(directory, ClientFileNames.DimensionServer, issues);
            RequireFile(directory, ClientFileNames.LauncherUrls, issues);
            RequireFile(directory, ClientFileNames.PatchInstall, issues);

            var patch = metadata == null ? ClientPatchManifest.Empty() : metadata.Patch;
            var proxy = CheckHash(directory, ClientFileNames.VersionProxy, patch.ProxySha256, patch.NormalizedProxySha256, patch.ProxyHashError, "proxy");
            var n3 = CheckHash(directory, ClientFileNames.N3, patch.N3Sha256, patch.NormalizedN3Sha256, patch.N3HashError, "N3");
            issues.Add(new ValidationIssue(SeverityFor(proxy.State), proxy.Message));
            issues.Add(new ValidationIssue(SeverityFor(n3.State), n3.Message));

            if (metadata != null && metadata.Anarchy != null && metadata.Anarchy.CdPath.Length > 0)
            {
                var cdPath = Path.Combine(directory, metadata.Anarchy.CdPath);
                if (!_files.DirectoryExists(cdPath))
                    issues.Add(Warning("ANARCHY_CD folder was not found: " + metadata.Anarchy.CdPath + "."));
            }

            if (metadata != null
                && metadata.Version != null
                && metadata.Patch != null
                && metadata.Version.Raw.Length > 0
                && metadata.Patch.Version.Length > 0
                && !string.Equals(metadata.Version.Raw, metadata.Patch.Version, StringComparison.OrdinalIgnoreCase)
                && !ClientVersions.Compatible(metadata.Version.Raw, metadata.Patch.Version))
            {
                issues.Add(Warning("version.id (" + metadata.Version.Raw + ") does not match the patch manifest version (" + metadata.Patch.Version + ")."));
            }

            if (metadata != null && metadata.Patch != null && metadata.Patch.Product.Length > 0)
            {
                var product = metadata.Patch.Product;
                if (metadata.Patch.Version.Length > 0)
                    product += " " + metadata.Patch.Version;
                issues.Add(Info("Patch manifest: " + product + "."));
            }

            if (metadata != null && metadata.Patch != null && metadata.Patch.SourceSha.Length > 0)
                issues.Add(Info("Patch source SHA: " + metadata.Patch.SourceSha + "."));

            var patcherPath = Path.Combine(directory, ClientFileNames.OfficialUpdater);
            var patcherPresent = _files.FileExists(patcherPath);
            if (patcherPresent)
                issues.Add(Info("AnarchyPatcher.exe is in the client folder. It will not be started."));

            return new ClientValidationReport(true, patcherPresent, proxy, n3, issues);
        }

        private void RequireFile(string directory, string name, List<ValidationIssue> issues)
        {
            var path = Path.Combine(directory, name);
            if (!_files.FileExists(path))
                issues.Add(Error("Missing " + name + "."));
        }

        private FileIntegrity CheckHash(
            string directory,
            string name,
            string rawExpected,
            string normalizedExpected,
            string hashError,
            string role)
        {
            var path = Path.Combine(directory, name);
            if (!_files.FileExists(path))
                return FileIntegrity.Missing(name);

            if (!string.IsNullOrEmpty(hashError))
            {
                return new FileIntegrity(
                    name,
                    IntegrityState.InvalidExpectedHash,
                    rawExpected,
                    "",
                    hashError);
            }

            if (string.IsNullOrEmpty(normalizedExpected))
            {
                return new FileIntegrity(
                    name,
                    IntegrityState.MissingExpectedHash,
                    "",
                    "",
                    name + " is present, but AORebirthClientPatch.install does not declare its SHA-256.");
            }

            byte[] bytes;
            try
            {
                bytes = _files.ReadAllBytes(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new FileIntegrity(name, IntegrityState.Unreadable, normalizedExpected, "", "Could not read " + name + ": " + ex.Message);
            }

            var actual = Sha256Hex.Compute(bytes);
            if (string.Equals(actual, normalizedExpected, StringComparison.Ordinal))
            {
                return new FileIntegrity(
                    name,
                    IntegrityState.Match,
                    normalizedExpected,
                    actual,
                    name + " matches the " + role + " hash in AORebirthClientPatch.install (" + Sha256Hex.Short(actual) + ").");
            }

            return new FileIntegrity(
                name,
                IntegrityState.Mismatch,
                normalizedExpected,
                actual,
                name + " hash does not match. Expected " + Sha256Hex.Short(normalizedExpected) + ", actual " + Sha256Hex.Short(actual) + ".");
        }

        private static IssueSeverity SeverityFor(IntegrityState state)
        {
            switch (state)
            {
                case IntegrityState.Match:
                case IntegrityState.MissingExpectedHash:
                    return IssueSeverity.Info;
                case IntegrityState.Mismatch:
                case IntegrityState.InvalidExpectedHash:
                case IntegrityState.MissingFile:
                case IntegrityState.Unreadable:
                    return IssueSeverity.Error;
                default:
                    return IssueSeverity.Warning;
            }
        }

        private static ValidationIssue Error(string message)
        {
            return new ValidationIssue(IssueSeverity.Error, message);
        }

        private static ValidationIssue Warning(string message)
        {
            return new ValidationIssue(IssueSeverity.Warning, message);
        }

        private static ValidationIssue Info(string message)
        {
            return new ValidationIssue(IssueSeverity.Info, message);
        }
    }
}
