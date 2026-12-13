using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Launch;
using AORebirth.Launcher.Core.Settings;

namespace AORebirth.Launcher.Core.Tests.Support
{
    internal sealed class RecordingProcess : IGameProcess
    {
        public List<ProcessLaunchRequest> Starts { get; } = new List<ProcessLaunchRequest>();

        public void Start(ProcessLaunchRequest request)
        {
            Starts.Add(request);
        }
    }

    internal sealed class FakeDimensions : IDimensionListClient
    {
        public int Calls { get; private set; }

        public Uri LastUrl { get; private set; }

        public Func<Uri, DimensionDownload> Handler { get; set; }

        public Task<DimensionDownload> DownloadAsync(Uri url, CancellationToken cancellationToken)
        {
            Calls++;
            LastUrl = url;
            var handler = Handler ?? (unused => DimensionDownload.Fail("not configured"));
            return Task.FromResult(handler(url));
        }
    }

    internal sealed class MemorySettings : ISettingsStore
    {
        public string Text { get; private set; }

        public int Saves { get; private set; }

        public void Seed(string text)
        {
            Text = text;
        }

        public StoredSettings Load()
        {
            if (Text == null)
                return StoredSettings.Missing();
            return LauncherSettingsJson.Parse(Text);
        }

        public void Save(LauncherSettings settings)
        {
            Text = LauncherSettingsJson.Serialize(settings);
            Saves++;
        }
    }
}
