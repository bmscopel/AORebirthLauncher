using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AORebirth.Launcher.Core;
using AORebirth.Launcher.Core.Config;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Integrity;
using AORebirth.Launcher.Core.Launch;
using AORebirth.Launcher.Core.Settings;

namespace AORebirth.Launcher.Core.Session
{
    public sealed class SettingsLoad
    {
        public SettingsLoad(
            LauncherSettings settings,
            bool createdNew,
            bool isolationClamped,
            bool appliedDefaultDirectory,
            string parseError)
        {
            Settings = settings ?? LauncherSettings.CreateDefault();
            CreatedNew = createdNew;
            IsolationClamped = isolationClamped;
            AppliedDefaultDirectory = appliedDefaultDirectory;
            ParseError = parseError;
        }

        public LauncherSettings Settings { get; }

        public bool CreatedNew { get; }

        public bool IsolationClamped { get; }

        public bool AppliedDefaultDirectory { get; }

        public string ParseError { get; }
    }

    public sealed class LauncherSnapshot
    {
        public LauncherSnapshot(
            LauncherSettings settings,
            ClientMetadata metadata,
            ClientValidationReport validation,
            DimensionListFetchResult dimensions,
            IReadOnlyList<Dimension> displayDimensions,
            Dimension selectedDimension,
            LaunchPlan plan,
            IReadOnlyList<string> log,
            string status)
        {
            Settings = settings;
            Metadata = metadata;
            Validation = validation;
            Dimensions = dimensions;
            DisplayDimensions = displayDimensions ?? Array.Empty<Dimension>();
            SelectedDimension = selectedDimension;
            Plan = plan;
            Log = log ?? Array.Empty<string>();
            Status = status ?? "";
        }

        public LauncherSettings Settings { get; }

        public ClientMetadata Metadata { get; }

        public ClientValidationReport Validation { get; }

        public DimensionListFetchResult Dimensions { get; }

        public IReadOnlyList<Dimension> DisplayDimensions { get; }

        public Dimension SelectedDimension { get; }

        public LaunchPlan Plan { get; }

        public IReadOnlyList<string> Log { get; }

        public string Status { get; }
    }

    public sealed class LauncherCoordinator
    {
        private readonly IClientFileSystem _files;
        private readonly IDimensionListClient _dimensions;
        private readonly ISettingsStore _store;
        private readonly ClientMetadataReader _reader;
        private readonly ClientDirectoryValidator _validator;
        private readonly GameLaunchService _launch;

        public LauncherCoordinator(
            IClientFileSystem files,
            IDimensionListClient dimensions,
            IGameProcess process,
            ISettingsStore store)
        {
            if (files == null)
                throw new ArgumentNullException("files");
            if (dimensions == null)
                throw new ArgumentNullException("dimensions");
            if (store == null)
                throw new ArgumentNullException("store");

            _files = files;
            _dimensions = dimensions;
            _store = store;
            _reader = new ClientMetadataReader(files);
            _validator = new ClientDirectoryValidator(files);
            _launch = new GameLaunchService(process);
        }

        public string DefaultClientDirectory
        {
            get { return ClientDirectoryDefaults.WindowsDefault; }
        }

        public bool DefaultClientDirectoryAvailable
        {
            get { return _files.DirectoryExists(ClientDirectoryDefaults.WindowsDefault); }
        }

        public SettingsLoad LoadSettings()
        {
            var loaded = _store.Load();
            var settings = loaded.Settings;
            if (!string.IsNullOrEmpty(loaded.ParseError))
                return new SettingsLoad(settings, loaded.CreatedNew, false, false, loaded.ParseError);

            var directory = ClientDirectoryDefaults.Resolve(_files, settings.ClientDirectory);
            var appliedDefault = !string.Equals(directory ?? "", settings.ClientDirectory ?? "", StringComparison.Ordinal);
            if (appliedDefault)
                settings.ClientDirectory = directory;

            var clamped = loaded.IsolationClamped;
            if (!settings.IsolateFromOfficialUpdater)
            {
                settings.IsolateFromOfficialUpdater = true;
                clamped = true;
            }

            if (string.IsNullOrWhiteSpace(settings.LaunchExecutable))
                settings.LaunchExecutable = ClientFileNames.GameExecutable;

            if (appliedDefault || clamped || loaded.CreatedNew)
                _store.Save(settings);

            return new SettingsLoad(settings, loaded.CreatedNew, clamped, appliedDefault, null);
        }

        public LauncherSnapshot Inspect(LauncherSettings settings)
        {
            return Inspect(settings, true);
        }

        public LauncherSnapshot Inspect(LauncherSettings settings, bool persistSelection)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");

            var cached = DimensionListFallback.FromCache(settings.CachedDimensionList, settings.CachedDimensionListUrl);
            return Compose(settings, cached, null, persistSelection);
        }

        public LauncherSnapshot SaveAndInspect(LauncherSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");

            settings.IsolateFromOfficialUpdater = true;
            if (string.IsNullOrWhiteSpace(settings.LaunchExecutable))
                settings.LaunchExecutable = ClientFileNames.GameExecutable;
            _store.Save(settings);
            return Inspect(settings, true);
        }

        public async Task<LauncherSnapshot> RefreshDimensionsAsync(LauncherSettings settings, CancellationToken cancellationToken)
        {
            var resolved = await FetchDimensionsAsync(settings, cancellationToken).ConfigureAwait(false);
            return ApplyFetchedDimensions(settings, resolved);
        }

        public async Task<DimensionListFetchResult> FetchDimensionsAsync(LauncherSettings settings, CancellationToken cancellationToken)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");

            var metadata = _reader.Read(settings.ClientDirectory);
            var url = metadata.DimensionServer == null ? null : metadata.DimensionServer.Url;
            DimensionDownload download;
            if (url == null)
            {
                var reason = metadata.DimensionServer == null ? "" : metadata.DimensionServer.Error;
                if (string.IsNullOrWhiteSpace(reason))
                    reason = "DimensionServer.url did not contain a URL.";
                download = DimensionDownload.Fail(reason);
            }
            else
            {
                download = await _dimensions.DownloadAsync(url, cancellationToken).ConfigureAwait(false);
            }

            return DimensionListFallback.Resolve(url, download, settings.CachedDimensionList);
        }

        public LauncherSnapshot ApplyFetchedDimensions(LauncherSettings settings, DimensionListFetchResult resolved)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");
            if (resolved == null)
                resolved = DimensionListFallback.FromCache(settings.CachedDimensionList, settings.CachedDimensionListUrl);

            if (resolved.Origin == DimensionListOrigin.Network)
            {
                settings.CachedDimensionList = resolved.RawText ?? "";
                settings.CachedDimensionListUrl = resolved.Source == null ? "" : resolved.Source.AbsoluteUri;
                _store.Save(settings);
            }

            var preface = new List<string>();
            if (resolved.Origin == DimensionListOrigin.Network)
            {
                preface.Add("Downloaded " + resolved.List.Dimensions.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " dimensions from " + resolved.Source + ".");
            }
            else if (resolved.UsedFallback)
            {
                preface.Add("Dimension list download failed (" + resolved.Error + "). Using the saved list.");
            }
            else if (resolved.Error.Length > 0)
            {
                preface.Add("Dimension list is unavailable. " + resolved.Error);
            }

            return Compose(settings, resolved, preface, true);
        }

        public LaunchExecutionResult Launch(LauncherSnapshot snapshot)
        {
            if (snapshot == null)
                throw new ArgumentNullException("snapshot");

            var dryRun = snapshot.Settings != null && snapshot.Settings.DryRun;
            return _launch.Execute(snapshot.Plan, dryRun);
        }

        private LauncherSnapshot Compose(
            LauncherSettings settings,
            DimensionListFetchResult dimensions,
            IReadOnlyList<string> preface,
            bool persistSelection)
        {
            var metadata = _reader.Read(settings.ClientDirectory);
            var validation = _validator.Validate(settings.ClientDirectory, settings.LaunchExecutable, metadata);
            var list = dimensions == null || dimensions.List == null ? DimensionList.Empty() : dimensions.List;
            var selected = list.Find(settings.SelectedDimensionId);
            var savedMissing = selected == null && !string.IsNullOrEmpty(settings.SelectedDimensionId) && list.Dimensions.Count > 0;
            if (selected == null)
                selected = list.SelectDefault();

            if (persistSelection
                && selected != null
                && !string.Equals(settings.SelectedDimensionId, selected.Id, StringComparison.Ordinal))
            {
                settings.SelectedDimensionId = selected.Id;
                _store.Save(settings);
            }

            var plan = _launch.Prepare(
                new LaunchRequest(
                    settings.ClientDirectory,
                    settings.LaunchExecutable,
                    selected,
                    list.Dimensions,
                    settings.AdditionalLaunchArguments),
                validation);

            var log = new List<string>();
            if (preface != null)
            {
                for (var i = 0; i < preface.Count; i++)
                    log.Add(preface[i]);
            }
            else if (dimensions != null && dimensions.Origin == DimensionListOrigin.Cache)
            {
                log.Add("Using the saved dimension list.");
            }
            else if (dimensions != null && dimensions.Origin == DimensionListOrigin.None && dimensions.Error.Length > 0)
            {
                log.Add(dimensions.Error);
            }

            if (string.IsNullOrWhiteSpace(settings.ClientDirectory))
                log.Add("Client folder is not set.");
            else
                log.Add("Client folder: " + settings.ClientDirectory);

            if (metadata.Version.Raw.Length > 0 || metadata.Map.Raw.Length > 0)
            {
                log.Add("version.id " + (metadata.Version.Raw.Length == 0 ? "(missing)" : metadata.Version.Raw)
                    + " · map " + (metadata.Map.Raw.Length == 0 ? "(missing)" : metadata.Map.ClientBuild));
            }

            for (var i = 0; i < metadata.ReadErrors.Count; i++)
            {
                var error = metadata.ReadErrors[i];
                if (error.StartsWith("Could not read", StringComparison.Ordinal) || error.EndsWith(" is empty.", StringComparison.Ordinal))
                    log.Add(error);
            }

            for (var i = 0; i < validation.Issues.Count; i++)
            {
                var issue = validation.Issues[i];
                if (issue.Severity == IssueSeverity.Error)
                    log.Add("Error: " + issue.Message);
                else if (issue.Severity == IssueSeverity.Warning)
                    log.Add("Warning: " + issue.Message);
                else
                    log.Add(issue.Message);
            }

            log.Add(list.Dimensions.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " dimensions ("
                + list.CountOperator(DimensionOperator.AORebirth).ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " AORebirth, "
                + list.CountOperator(DimensionOperator.Funcom).ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " Funcom).");

            if (savedMissing && selected != null)
                log.Add("Saved dimension was not in the list. Defaulted to " + selected.DisplayName + ".");

            if (selected == null)
            {
                log.Add("No dimension selected.");
            }
            else
            {
                log.Add("Selected " + selected.DisplayName + " · " + selected.Endpoint + " · " + OperatorLabel(selected.Operator) + ".");
                if (selected.Version.Length > 0
                    && metadata.Version.Raw.Length > 0
                    && !ClientVersions.Compatible(metadata.Version.Raw, selected.Version))
                {
                    log.Add("Warning: client " + metadata.Version.Raw + " does not match dimension version " + selected.Version + ".");
                }
            }

            log.Add("Command: " + plan.CommandPreview);
            if (plan.Diagnostics != null)
            {
                for (var i = 0; i < plan.Diagnostics.Count; i++)
                {
                    if (plan.Diagnostics[i].StartsWith("Login server ", StringComparison.Ordinal))
                        log.Add(plan.Diagnostics[i]);
                }
            }
            if (plan.WorkingDirectory.Length > 0)
                log.Add("Working directory: " + plan.WorkingDirectory);
            if (!plan.CanLaunch)
                log.Add("Blocked: " + plan.BlockReason);
            else
                log.Add(IsolationMessages.IsolationHeld);

            return new LauncherSnapshot(
                settings,
                metadata,
                validation,
                dimensions ?? DimensionListFallback.FromCache("", ""),
                DimensionSelector.OrderForDisplay(list.Dimensions),
                selected,
                plan,
                log,
                BuildStatus(settings, validation, plan, selected));
        }

        private static string BuildStatus(
            LauncherSettings settings,
            ClientValidationReport validation,
            LaunchPlan plan,
            Dimension selected)
        {
            if (validation == null || !validation.DirectoryExists)
                return "Choose the AORebirth client folder.";
            if (plan == null || !plan.CanLaunch)
                return "Launch blocked. " + (plan == null ? "" : plan.BlockReason);
            if (settings != null && settings.DryRun)
                return "Dry run. Launch will only show the command.";

            var name = selected == null ? "the client" : selected.DisplayName;
            return "Ready to launch " + name + ".";
        }

        private static string OperatorLabel(DimensionOperator op)
        {
            switch (op)
            {
                case DimensionOperator.AORebirth:
                    return "AORebirth";
                case DimensionOperator.Funcom:
                    return "Funcom";
                default:
                    return "Unknown";
            }
        }
    }
}
