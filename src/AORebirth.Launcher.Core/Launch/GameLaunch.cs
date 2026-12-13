using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using AORebirth.Launcher.Core;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Integrity;

namespace AORebirth.Launcher.Core.Launch
{
    public static class IsolationMessages
    {
        public const string UpdaterBlocked = "AnarchyPatcher.exe is the official Funcom updater and cannot be launched.";
        public const string ArgumentsBlocked = "Launch arguments reference AnarchyPatcher. The official updater cannot be started.";
        public const string PathBlocked = "Launch executable must be a file name inside the client folder, not a path.";
        public const string IsolationHeld = "Official updater isolation is on. AnarchyPatcher.exe will not be started.";
    }

    public static class OfficialUpdaterIsolation
    {
        public static bool IsOfficialUpdater(string pathOrName)
        {
            var name = Path.GetFileName((pathOrName ?? "").Trim());
            return string.Equals(name, ClientFileNames.OfficialUpdater, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSafeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            var trimmed = name.Trim();
            if (trimmed.IndexOfAny(new[] { '/', '\\' }) >= 0)
                return false;
            if (Path.IsPathRooted(trimmed))
                return false;

            return string.Equals(trimmed, Path.GetFileName(trimmed), StringComparison.Ordinal);
        }

        public static bool TryResolveExecutable(string clientDirectory, string executableName, out string fullPath, out string error)
        {
            fullPath = "";
            error = null;
            var name = (executableName ?? "").Trim();
            if (name.Length == 0)
            {
                error = "Launch executable is not set.";
                return false;
            }

            if (!IsSafeFileName(name))
            {
                error = IsolationMessages.PathBlocked;
                return false;
            }

            if (IsOfficialUpdater(name))
            {
                error = IsolationMessages.UpdaterBlocked;
                return false;
            }

            try
            {
                fullPath = Path.Combine(clientDirectory ?? "", name);
            }
            catch (ArgumentException ex)
            {
                error = "Client path is not valid: " + ex.Message;
                return false;
            }

            return true;
        }

        public static string FindArgumentViolation(string arguments)
        {
            if (string.IsNullOrEmpty(arguments))
                return null;
            if (arguments.IndexOf("AnarchyPatcher", StringComparison.OrdinalIgnoreCase) >= 0)
                return IsolationMessages.ArgumentsBlocked;
            return null;
        }
    }

    public sealed class LaunchRequest
    {
        public LaunchRequest(
            string clientDirectory,
            string executableName,
            Dimension dimension,
            IReadOnlyList<Dimension> allDimensions,
            string additionalArguments)
        {
            ClientDirectory = clientDirectory ?? "";
            ExecutableName = executableName ?? "";
            Dimension = dimension;
            AllDimensions = allDimensions ?? Array.Empty<Dimension>();
            AdditionalArguments = additionalArguments ?? "";
        }

        public string ClientDirectory { get; }

        public string ExecutableName { get; }

        public Dimension Dimension { get; }

        public IReadOnlyList<Dimension> AllDimensions { get; }

        public string AdditionalArguments { get; }
    }

    public sealed class LaunchPlan
    {
        public LaunchPlan(
            bool canLaunch,
            string blockReason,
            string executablePath,
            string workingDirectory,
            string arguments,
            string commandPreview,
            IReadOnlyList<string> diagnostics)
        {
            CanLaunch = canLaunch;
            BlockReason = blockReason ?? "";
            ExecutablePath = executablePath ?? "";
            WorkingDirectory = workingDirectory ?? "";
            Arguments = arguments ?? "";
            CommandPreview = commandPreview ?? "";
            Diagnostics = diagnostics ?? Array.Empty<string>();
        }

        public bool CanLaunch { get; }

        public string BlockReason { get; }

        public string ExecutablePath { get; }

        public string WorkingDirectory { get; }

        public string Arguments { get; }

        public string CommandPreview { get; }

        public IReadOnlyList<string> Diagnostics { get; }
    }

    public sealed class ProcessLaunchRequest
    {
        public ProcessLaunchRequest(string fileName, string arguments, string workingDirectory)
        {
            FileName = fileName ?? "";
            Arguments = arguments ?? "";
            WorkingDirectory = workingDirectory ?? "";
        }

        public string FileName { get; }

        public string Arguments { get; }

        public string WorkingDirectory { get; }

        public void EnsureAllowed()
        {
            if (OfficialUpdaterIsolation.IsOfficialUpdater(FileName))
                throw new InvalidOperationException(IsolationMessages.UpdaterBlocked);
            var argumentViolation = OfficialUpdaterIsolation.FindArgumentViolation(Arguments);
            if (argumentViolation != null)
                throw new InvalidOperationException(argumentViolation);
        }
    }

    public interface IGameProcess
    {
        void Start(ProcessLaunchRequest request);
    }

    public sealed class LaunchExecutionResult
    {
        public LaunchExecutionResult(bool started, bool blocked, bool dryRun, string message)
        {
            Started = started;
            Blocked = blocked;
            DryRun = dryRun;
            Message = message ?? "";
        }

        public bool Started { get; }

        public bool Blocked { get; }

        public bool DryRun { get; }

        public string Message { get; }
    }

    /// <summary>
    /// Builds the AnarchyOnline.exe command line.
    /// IA is the login server IPv4 as a little-endian uint32. IP is that
    /// dimension's port. DU continues to the login screen. AORebirth
    /// (2.24.96.30:7500) is "IA509614082 IP7500 DU". Funcom Rubi-Ka
    /// (37.18.192.41:7505) is "IA700453413 IP7505 DU". None of these arguments
    /// start AnarchyPatcher.exe.
    /// </summary>
    public static class LaunchArgumentBuilder
    {
        private static readonly Regex UserIa = new Regex(@"(?i)(^|\s)IA\d+", RegexOptions.Compiled);
        private static readonly Regex UserIp = new Regex(@"(?i)(^|\s)IP\d+", RegexOptions.Compiled);
        private static readonly Regex UserDu = new Regex(@"(?i)(^|\s)DU(\s|$)", RegexOptions.Compiled);

        public static string Build(
            Dimension dimension,
            IReadOnlyList<Dimension> all,
            string additional,
            IList<string> diagnostics)
        {
            var extra = (additional ?? "").Trim();
            if (diagnostics == null)
                diagnostics = new List<string>();

            if (dimension == null)
            {
                diagnostics.Add("No dimension is selected. The client will open without a dimension port.");
                return extra;
            }

            if (UserIa.IsMatch(extra) || UserIp.IsMatch(extra) || UserDu.IsMatch(extra))
            {
                diagnostics.Add("Custom launch flags in settings replace the generated dimension flags.");
                diagnostics.Add(IsolationMessages.IsolationHeld);
                return extra;
            }

            var tokens = new List<string>();
            if (dimension.Port <= 0)
            {
                diagnostics.Add(dimension.DisplayName + " has no port. No port flag will be added.");
            }
            else
            {
                uint encoded;
                string ipv4;
                if (!LoginServerAddress.TryEncode(dimension.Host, out encoded, out ipv4))
                {
                    diagnostics.Add("Could not resolve " + dimension.Host + " to an IPv4 address.");
                }
                else
                {
                    var port = dimension.Port.ToString(CultureInfo.InvariantCulture);
                    tokens.Add(LoginServerAddress.FormatToken(encoded));
                    tokens.Add("IP" + port);
                    tokens.Add("DU");
                    diagnostics.Add("Login server " + ipv4 + ":" + port);
                }
            }

            diagnostics.Add(IsolationMessages.IsolationHeld);
            var generated = string.Join(" ", tokens);
            if (generated.Length == 0)
                return extra;
            if (extra.Length == 0)
                return generated;
            return generated + " " + extra;
        }

        public static string FormatCommand(string executablePath, string arguments)
        {
            var quoted = "\"" + (executablePath ?? "").Replace("\"", "\\\"") + "\"";
            if (string.IsNullOrWhiteSpace(arguments))
                return quoted;
            return quoted + " " + arguments.Trim();
        }
    }

    public static class LoginServerAddress
    {
        public static bool TryEncode(string host, out uint encoded, out string ipv4)
        {
            encoded = 0;
            ipv4 = "";
            IPAddress address;
            if (!TryResolveIPv4(host, out address))
                return false;

            var bytes = address.GetAddressBytes();
            if (bytes.Length != 4)
                return false;

            encoded = bytes[0]
                + ((uint)bytes[1] << 8)
                + ((uint)bytes[2] << 16)
                + ((uint)bytes[3] << 24);
            ipv4 = bytes[0].ToString(CultureInfo.InvariantCulture)
                + "."
                + bytes[1].ToString(CultureInfo.InvariantCulture)
                + "."
                + bytes[2].ToString(CultureInfo.InvariantCulture)
                + "."
                + bytes[3].ToString(CultureInfo.InvariantCulture);
            return true;
        }

        public static string FormatToken(uint encoded)
        {
            return "IA" + encoded.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryResolveIPv4(string host, out IPAddress address)
        {
            address = null;
            if (string.IsNullOrWhiteSpace(host))
                return false;

            var trimmed = host.Trim();
            IPAddress parsed;
            if (IPAddress.TryParse(trimmed, out parsed))
            {
                if (parsed.AddressFamily != AddressFamily.InterNetwork)
                    return false;
                address = parsed;
                return true;
            }

            try
            {
                var addresses = Dns.GetHostAddresses(trimmed);
                for (var i = 0; i < addresses.Length; i++)
                {
                    if (addresses[i].AddressFamily != AddressFamily.InterNetwork)
                        continue;
                    address = addresses[i];
                    return true;
                }
            }
            catch (SocketException)
            {
            }
            catch (ArgumentException)
            {
            }

            return false;
        }
    }

    public sealed class GameLaunchService
    {
        private readonly IGameProcess _process;

        public GameLaunchService(IGameProcess process)
        {
            if (process == null)
                throw new ArgumentNullException("process");
            _process = process;
        }

        public LaunchPlan Prepare(LaunchRequest request, ClientValidationReport validation)
        {
            if (request == null)
                throw new ArgumentNullException("request");

            var diagnostics = new List<string>();
            string executablePath;
            string nameError;
            var nameOk = OfficialUpdaterIsolation.TryResolveExecutable(
                request.ClientDirectory,
                request.ExecutableName,
                out executablePath,
                out nameError);
            if (!nameOk)
                diagnostics.Add(nameError);

            var arguments = LaunchArgumentBuilder.Build(
                request.Dimension,
                request.AllDimensions,
                request.AdditionalArguments,
                diagnostics);
            var argumentError = OfficialUpdaterIsolation.FindArgumentViolation(request.AdditionalArguments)
                ?? OfficialUpdaterIsolation.FindArgumentViolation(arguments);
            if (argumentError != null && (nameOk || !Contains(diagnostics, argumentError)))
                diagnostics.Add(argumentError);

            var directory = request.ClientDirectory ?? "";
            var directoryOk = directory.Trim().Length > 0 && validation != null && validation.DirectoryExists;
            if (!directoryOk)
            {
                var directoryMessage = directory.Trim().Length == 0
                    ? "Client folder is not set."
                    : "Client folder does not exist.";
                if (!Contains(diagnostics, directoryMessage))
                    diagnostics.Add(directoryMessage);
            }

            if (validation != null)
            {
                for (var i = 0; i < validation.Issues.Count; i++)
                {
                    var issue = validation.Issues[i];
                    if (issue.Severity == IssueSeverity.Error && !Contains(diagnostics, issue.Message))
                        diagnostics.Add(issue.Message);
                }
            }

            string block = null;
            if (!nameOk)
                block = nameError;
            else if (argumentError != null)
                block = argumentError;
            else if (!directoryOk)
                block = directory.Trim().Length == 0 ? "Client folder is not set." : "Client folder does not exist.";
            else if (validation == null)
                block = "Client folder has not been checked.";
            else if (validation.HasErrors)
                block = validation.FirstError;

            if (block == null)
            {
                var executableOnDisk = Path.Combine(directory, Path.GetFileName(executablePath));
                if (validation != null && !FileListed(validation, Path.GetFileName(executablePath)))
                    block = "Missing " + Path.GetFileName(executablePath) + ".";
                else if (string.IsNullOrEmpty(executableOnDisk))
                    block = "Launch executable is not set.";
            }

            var preview = LaunchArgumentBuilder.FormatCommand(executablePath, arguments);
            return new LaunchPlan(block == null, block, executablePath, directory, arguments, preview, diagnostics);
        }

        public LaunchExecutionResult Execute(LaunchPlan plan, bool dryRun)
        {
            if (plan == null)
                throw new ArgumentNullException("plan");

            var violation = OfficialUpdaterIsolation.IsOfficialUpdater(plan.ExecutablePath)
                ? IsolationMessages.UpdaterBlocked
                : OfficialUpdaterIsolation.FindArgumentViolation(plan.Arguments);
            if (violation != null)
                return new LaunchExecutionResult(false, true, false, violation);
            if (!plan.CanLaunch)
            {
                var reason = plan.BlockReason.Length == 0 ? "Launch is blocked." : plan.BlockReason;
                return new LaunchExecutionResult(false, true, false, reason);
            }

            if (dryRun)
                return new LaunchExecutionResult(false, false, true, "Dry run. The game was not started.");

            var request = new ProcessLaunchRequest(plan.ExecutablePath, plan.Arguments, plan.WorkingDirectory);
            request.EnsureAllowed();
            _process.Start(request);
            return new LaunchExecutionResult(
                true,
                false,
                false,
                "Started " + Path.GetFileName(plan.ExecutablePath) + ". AnarchyPatcher.exe was not launched.");
        }

        private static bool Contains(List<string> lines, string message)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (string.Equals(lines[i], message, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private static bool FileListed(ClientValidationReport validation, string fileName)
        {
            if (validation == null || string.IsNullOrEmpty(fileName))
                return false;

            var missing = "Missing " + fileName + ".";
            for (var i = 0; i < validation.Issues.Count; i++)
            {
                if (string.Equals(validation.Issues[i].Message, missing, StringComparison.Ordinal))
                    return false;
            }

            return true;
        }
    }

    public sealed class SystemGameProcess : IGameProcess
    {
        public void Start(ProcessLaunchRequest request)
        {
            if (request == null)
                throw new ArgumentNullException("request");

            request.EnsureAllowed();
            var process = Process.Start(CreateStartInfo(request));
            if (process != null)
                process.Dispose();
        }

        public static ProcessStartInfo CreateStartInfo(ProcessLaunchRequest request)
        {
            if (request == null)
                throw new ArgumentNullException("request");

            return new ProcessStartInfo
            {
                FileName = request.FileName,
                Arguments = request.Arguments ?? "",
                WorkingDirectory = request.WorkingDirectory ?? "",
                UseShellExecute = false
            };
        }
    }
}
