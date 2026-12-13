using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AORebirth.Launcher.Core.Ui;
using AORebirth.Launcher.Core;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Integrity;
using AORebirth.Launcher.Core.Launch;
using AORebirth.Launcher.Core.Performance;
using AORebirth.Launcher.Core.Session;
using AORebirth.Launcher.Core.Settings;
using AORebirth.Launcher.Core.Status;

namespace AORebirth.Launcher.Desktop
{
    public partial class MainWindow : Window
    {
        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmWindowCornerPreference = 33;
        private const int DwmRoundCorners = 2;

        private readonly List<string> _notes = new List<string>();
        private LauncherCoordinator _coordinator;
        private DesktopGameProcess _game;
        private HttpServerStatusClient _statusClient;
        private LauncherSnapshot _snapshot;
        private ServerStatus _liveStatus;
        private int _refreshEpoch;
        private int _statusEpoch;
        private bool _rendering;
        private bool _placing;
        private bool _playBusy;
        private string _pingText = "—";
        private string _pingTarget = "";
        private string _displayClientDir;
        private AoDisplaySettings _diskDisplay = AoDisplaySettings.CreateDefault();

        public MainWindow()
        {
            InitializeComponent();
            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            StateChanged += OnWindowStateChanged;
            SizeChanged += OnWindowSizeChanged;
            Closing += SaveWindowPlacement;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            var handle = new WindowInteropHelper(this).Handle;
            var dark = 1;
            var round = DwmRoundCorners;
            DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
            DwmSetWindowAttribute(handle, DwmWindowCornerPreference, ref round, sizeof(int));
            var source = HwndSource.FromHwnd(handle);
            if (source != null)
                source.AddHook(WindowHook);
        }

        private IntPtr WindowHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0024)
            {
                ApplyWorkArea(hwnd, lParam);
                handled = true;
            }

            return IntPtr.Zero;
        }

        private void ApplyWorkArea(IntPtr hwnd, IntPtr lParam)
        {
            var monitor = MonitorFromWindow(hwnd, 2);
            var info = new MONITORINFO();
            info.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO));
            if (!GetMonitorInfo(monitor, ref info))
                return;
            var minmax = (MINMAXINFO)System.Runtime.InteropServices.Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));
            minmax.ptReserved.X = 0;
            minmax.ptReserved.Y = 0;
            minmax.ptMaxPosition.X = info.rcWork.Left - info.rcMonitor.Left;
            minmax.ptMaxPosition.Y = info.rcWork.Top - info.rcMonitor.Top;
            minmax.ptMaxSize.X = info.rcWork.Right - info.rcWork.Left;
            minmax.ptMaxSize.Y = info.rcWork.Bottom - info.rcWork.Top;
            minmax.ptMinTrackSize.X = (int)MinWidth;
            minmax.ptMinTrackSize.Y = (int)MinHeight;
            var maxTrack = minmax.ptMaxTrackSize;
            minmax.ptMaxTrackSize.X = maxTrack.X;
            minmax.ptMaxTrackSize.Y = maxTrack.Y;
            System.Runtime.InteropServices.Marshal.StructureToPtr(minmax, lParam, true);
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _game = new DesktopGameProcess();
            _game.Exited = OnGameExited;
            _coordinator = new LauncherCoordinator(
                new SystemClientFileSystem(),
                new HttpDimensionListClient(),
                _game,
                new JsonSettingsStore(LauncherSettingsPaths.Resolve()));
            _statusClient = new HttpServerStatusClient();
            var loaded = _coordinator.LoadSettings();
            if (!string.IsNullOrEmpty(loaded.ParseError))
                Note("Settings file could not be read. " + loaded.ParseError);
            if (loaded.AppliedDefaultDirectory)
                Note("Client folder defaulted to " + loaded.Settings.ClientDirectory + ".");
            if (loaded.IsolationClamped)
                Note("Official updater isolation stays on. AnarchyPatcher.exe is never launched.");
            _snapshot = _coordinator.Inspect(loaded.Settings, string.IsNullOrEmpty(loaded.ParseError));
            RestoreWindowPlacement(_snapshot.Settings);
            var assemblyVersion = typeof(MainWindow).Assembly.GetName().Version;
            if (assemblyVersion != null && VersionCorner != null)
                VersionCorner.Text = "v" + assemblyVersion.ToString(3);
            Render();
            if (GpuTipsText != null)
                GpuTipsText.Text = WindowsOptimize.GpuTip();
            MoveUnderline(TabLauncher);
            await RefreshDimensionsAsync();
            await RefreshStatusAsync();
            await RefreshNewsAsync();
        }

        private void Render()
        {
            if (_snapshot == null)
                return;
            _rendering = true;
            try
            {
                var settings = _snapshot.Settings;
                var selected = _snapshot.SelectedDimension;
                var report = _snapshot.Validation;
                StatusCaption.Text = StatusLine();
                var version = _snapshot.Metadata.Version.Raw;
                VersionLabel.Text = T("VersionWord") + "  " + (version.Length == 0 ? "—" : version);
                IntegrityWord.Text = report == null ? T("Unchecked") : LocalizeBadge(report.BadgeTone);
                IntegrityDot.Fill = DotBrush(report == null ? "off" : DotForBadge(report.BadgeTone));
                if (_liveStatus == null)
                {
                    PresenceWord.Text = "Offline";
                    PresenceDot.Fill = DotBrush("off");
                }
                else
                {
                    PresenceWord.Text = _liveStatus.PresenceLabel;
                    PresenceDot.Fill = DotBrush(_liveStatus.Online ? "ok" : "bad");
                }

                ConnectedLabel.Text = selected == null ? "Rubi-Ka" : selected.DisplayName;
                ClientPathBox.Text = settings.ClientDirectory ?? "";
                ExecutableBox.Text = settings.LaunchExecutable ?? "";
                ArgumentsBox.Text = settings.AdditionalLaunchArguments ?? "";
                DryRunBox.IsChecked = settings.DryRun;
                MinimizeBox.IsChecked = settings.MinimizeAfterLaunch;
                ManifestUrlBox.Text = settings.ManifestUrl ?? "";
                DiscordAppIdBox.Text = settings.DiscordAppId ?? "";
                DiscordPresenceBox.IsChecked = settings.DiscordPresence;
                BackupOnLaunchBox.IsChecked = settings.BackupOnLaunch;
                BackupKeepBox.Text = (settings.BackupKeep < 1 ? 10 : settings.BackupKeep).ToString(CultureInfo.InvariantCulture);
                SelectByTag(FpsCombo, string.IsNullOrEmpty(settings.DxvkFrameRateCap) ? "Unlimited" : settings.DxvkFrameRateCap);
                SelectByTag(HudCombo, string.IsNullOrEmpty(settings.DxvkHud) ? "Off" : settings.DxvkHud);
                SelectByTag(PriorityCombo, string.IsNullOrEmpty(settings.CpuPriority) ? "AboveNormal" : settings.CpuPriority);
                VsyncBox.IsChecked = settings.DxvkVSync;
                LatencyBox.IsChecked = settings.DxvkLowLatency;
                BorderlessBox.IsChecked = settings.BorderlessWindow;
                SelectByTag(UiScaleCombo, LauncherChrome.NormalizeScale(settings.UiScale));
                var dxvk = DxvkInstallation.IsActive(settings.ClientDirectory);
                DxvkStateText.Text = dxvk ? T("DxvkOn") : T("DxvkOff");
                GpuPillText.Text = dxvk ? T("GpuOn") : T("GpuOff");
                GpuPillText.Foreground = dxvk
                    ? new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E))
                    : new SolidColorBrush(Color.FromRgb(0xF0, 0xC6, 0x74));
                LaaStateText.Text = LocalizeLaa(DescribeLargeAddress(settings.ClientDirectory));
                try
                {
                    var exe = System.IO.Path.Combine(settings.ClientDirectory ?? "", "AnarchyOnline.exe");
                    GpuPrefBox.IsChecked = System.IO.File.Exists(exe) && WindowsGpuPreferences.IsDedicated(exe);
                }
                catch (SystemException)
                {
                    GpuPrefBox.IsChecked = false;
                }
                EnsureDisplayEditor(settings.ClientDirectory);
                ProxyDetail.Text = report == null || report.Proxy == null ? "" : report.Proxy.Message;
                N3Detail.Text = report == null || report.N3 == null ? "" : report.N3.Message;
                CommandPreview.Text = _snapshot.Plan == null ? "" : _snapshot.Plan.CommandPreview;
                PlayButton.Tag = _playBusy ? "busy" : null;
                PlayButton.IsEnabled = !_playBusy;
                PlayButton.Content = _playBusy ? T("Launching") : settings.DryRun ? T("Preview") : T("Play");
                var displayNow = ReadDisplayUi();
                var modeLabel = displayNow.Mode == AoDisplaySettings.ModeFullscreen
                    ? T("ModeFullscreen")
                    : displayNow.Mode == AoDisplaySettings.ModeWindowed ? T("ModeWindowed") : T("ModeBorderless");
                var resolution = displayNow.DisplayWidth.ToString(CultureInfo.InvariantCulture)
                    + "×"
                    + displayNow.DisplayHeight.ToString(CultureInfo.InvariantCulture)
                    + " · "
                    + modeLabel;
                ResolutionBadge.Content = resolution;
                var presence = _liveStatus == null || !_liveStatus.Online
                    ? T("Offline")
                    : _liveStatus.OnlineUsers == 1 ? T("Player") : UiText.Format("Players", _liveStatus.OnlineUsers.ToString(CultureInfo.InvariantCulture));
                PlayMeta.Text = (selected == null ? "Rubi-Ka" : selected.DisplayName)
                    + "   ·   "
                    + presence
                    + "   ·   "
                    + (_pingText ?? "—")
                    + "   ·   "
                    + resolution;
                RequestPing(selected);

                var rows = new List<DimensionRow>();
                var display = _snapshot.DisplayDimensions;
                var selectedId = selected == null ? "" : selected.Id;
                if (display != null)
                {
                    for (var i = 0; i < display.Count; i++)
                    {
                        var dimension = display[i];
                        var detail = dimension.Endpoint;
                        var known = dimension.Operator == DimensionOperator.AORebirth && !DimensionClassifier.IsLoopback(dimension.Host);
                        var statusText = known && _liveStatus != null ? _liveStatus.PresenceLabel : "";
                        var statusBrush = (Brush)new SolidColorBrush(Color.FromRgb(0x8A, 0x99, 0xB3));
                        var players = T("NoStatus");
                        if (known && _liveStatus != null)
                        {
                            statusBrush = DotBrush(_liveStatus.Online ? "ok" : "bad");
                            players = _liveStatus.Online
                                ? (_liveStatus.OnlineUsers == 1 ? T("Player") : UiText.Format("Players", _liveStatus.OnlineUsers.ToString(CultureInfo.InvariantCulture)))
                                : T("Offline");
                        }
                        else if (DimensionClassifier.IsLoopback(dimension.Host))
                        {
                            players = T("LocalServer");
                        }

                        rows.Add(new DimensionRow
                        {
                            Id = dimension.Id,
                            Name = dimension.DisplayName,
                            Tag = dimension.Operator == DimensionOperator.AORebirth ? "AORebirth" : dimension.Operator == DimensionOperator.Funcom ? "Funcom" : "Other",
                            Detail = detail,
                            StatusText = statusText,
                            Selected = dimension.Id == selectedId,
                            IsRebirth = dimension.Operator == DimensionOperator.AORebirth,
                            StatusBrush = statusBrush,
                            Players = players
                        });
                    }
                }

                DimensionList.ItemsSource = rows;
                LogList.ItemsSource = null;
                var lines = new List<string>();
                if (_snapshot.Log != null)
                    lines.AddRange(_snapshot.Log);
                lines.AddRange(_notes);
                LogList.ItemsSource = lines;
                ApplyChrome();
                ApplyUiScale();
            }
            finally
            {
                _rendering = false;
            }
        }

        private string StatusLine()
        {
            var settings = _snapshot.Settings;
            var plan = _snapshot.Plan;
            if (_snapshot.Validation == null || !_snapshot.Validation.DirectoryExists)
                return "Choose the AORebirth client folder.";
            if (settings.DryRun && plan != null && plan.CanLaunch)
                return "Dry run. The game will not start.";
            if (plan != null && !plan.CanLaunch)
                return plan.BlockReason.Length == 0 ? "Launch blocked." : plan.BlockReason;
            return "Ready to launch Anarchy Online";
        }

        private async System.Threading.Tasks.Task RefreshDimensionsAsync()
        {
            if (_snapshot == null)
                return;
            var epoch = ++_refreshEpoch;
            var settings = _snapshot.Settings.Clone();
            try
            {
                var fetched = await _coordinator.FetchDimensionsAsync(settings, System.Threading.CancellationToken.None);
                if (epoch != _refreshEpoch)
                    return;
                _snapshot = _coordinator.ApplyFetchedDimensions(settings, fetched);
                Render();
            }
            catch (Exception ex)
            {
                if (epoch == _refreshEpoch)
                    Note("Dimension refresh failed. " + ex.Message);
            }
        }

        private async System.Threading.Tasks.Task RefreshStatusAsync()
        {
            var epoch = ++_statusEpoch;
            try
            {
                var fetch = await _statusClient.FetchAsync(HttpServerStatusClient.DefaultUrl, System.Threading.CancellationToken.None);
                if (epoch != _statusEpoch)
                    return;
                _liveStatus = fetch.Succeeded ? fetch.Status : null;
                if (!fetch.Succeeded)
                    Note("Server status is offline. " + fetch.Error);
                if (_snapshot != null)
                    Render();
            }
            catch (Exception ex)
            {
                if (epoch == _statusEpoch)
                {
                    _liveStatus = null;
                    Note("Server status is offline. " + ex.Message);
                }
            }
        }

        private void Apply(Action<LauncherSettings> edit, bool refreshDimensions)
        {
            if (_snapshot == null || edit == null)
                return;
            var next = _snapshot.Settings.Clone();
            edit(next);
            _snapshot = _coordinator.SaveAndInspect(next);
            Render();
            if (refreshDimensions)
                _ = RefreshDimensionsAsync();
        }

        private string T(string key)
        {
            return UiText.Get(key);
        }

        private void SetPlayBusy(bool busy)
        {
            _playBusy = busy;
            if (PlayButton == null)
                return;
            PlayButton.Tag = busy ? "busy" : null;
            PlayButton.IsEnabled = !busy;
            PlayButton.Content = busy ? T("Launching") : T("Play");
        }

        private void ApplyChrome()
        {
            if (TabLauncher == null)
                return;
            TabLauncher.Content = T("NavLauncher");
            TabPerformance.Content = T("NavPerformance");
            TabCommunity.Content = T("NavCommunity");
            TabSettings.Content = T("NavSettings");
            AccountButton.Content = T("Account");
            DiscordButton.Content = T("Discord");
            if (OverflowAccount != null)
                OverflowAccount.Header = T("Account");
            if (OverflowDiscord != null)
                OverflowDiscord.Header = T("Discord");
            HeroTagline.Text = T("Tagline");
            NewsHeading.Text = T("News");
            if (DimensionHeading != null)
                DimensionHeading.Text = T("SelectDimension");
            if (RefreshButton != null)
                RefreshButton.Content = T("Refresh");
            if (GuidesButton != null)
                GuidesButton.Content = T("Guides");
            if (DatabaseButton != null)
                DatabaseButton.Content = T("Database");
            if (ForumButton != null)
                ForumButton.Content = T("Forum");
            if (SupportButton != null)
                SupportButton.Content = T("Support");
            Tip(FpsCombo, "TipFps");
            Tip(VsyncBox, "TipVsync");
            Tip(LatencyBox, "TipLatency");
            Tip(HudCombo, "TipHud");
            Tip(GpuPrefBox, "TipGpu");
            Tip(ResolutionCombo, "TipResolution");
            Tip(DisplayModeCombo, "TipMode");
            Tip(FxaaCombo, "TipFxaa");
            Tip(AfCombo, "TipAf");
            Tip(GuiCombo, "TipSkin");
            Tip(SkipIntroBox, "TipIntro");
            Tip(PriorityCombo, "TipPriority");
            Tip(BorderlessBox, "TipBorderless");
            Tip(ClientPathBox, "TipClient");
            Tip(ExecutableBox, "TipExecutable");
            Tip(ArgumentsBox, "TipFlags");
            Tip(DryRunBox, "TipDryRun");
            Tip(MinimizeBox, "TipMinimize");
            if (FpsUnlimitedItem != null)
                FpsUnlimitedItem.Content = T("Unlimited");
            if (HudOffItem != null)
                HudOffItem.Content = T("HudOff");
            if (HudFpsItem != null)
                HudFpsItem.Content = T("HudFps");
            if (HudGpuItem != null)
                HudGpuItem.Content = T("HudGpu");
            if (ModeBorderlessItem != null)
                ModeBorderlessItem.Content = T("ModeBorderless");
            if (ModeFullscreenItem != null)
                ModeFullscreenItem.Content = T("ModeFullscreen");
            if (ModeWindowedItem != null)
                ModeWindowedItem.Content = T("ModeWindowed");
            if (FxaaOffItem != null)
                FxaaOffItem.Content = T("FxaaOff");
            if (FxaaLowItem != null)
                FxaaLowItem.Content = T("FxaaLow");
            if (FxaaMediumItem != null)
                FxaaMediumItem.Content = T("FxaaMedium");
            if (FxaaHighItem != null)
                FxaaHighItem.Content = T("FxaaHigh");
            if (AfOffItem != null)
                AfOffItem.Content = T("AfOff");
            if (PriorityNormalItem != null)
                PriorityNormalItem.Content = T("PriorityNormal");
            if (PriorityAboveItem != null)
                PriorityAboveItem.Content = T("PriorityAbove");
            if (PriorityHighItem != null)
                PriorityHighItem.Content = T("PriorityHigh");
            VsyncBox.Content = T("Vsync");
            LatencyBox.Content = T("LowLatency");
            GpuPrefBox.Content = T("GpuPref");
            SkipIntroBox.Content = T("SkipIntro");
            BorderlessBox.Content = T("BorderlessHelp");
            DryRunBox.Content = T("DryRun");
            MinimizeBox.Content = T("Minimize");
        }

        private void Tip(FrameworkElement element, string key)
        {
            if (element == null)
                return;
            element.ToolTip = T(key);
        }

        private void Toast(string message, bool error)
        {
            if (ToastPanel == null || string.IsNullOrWhiteSpace(message))
                return;
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x18, 0x26)),
                BorderBrush = new SolidColorBrush(error ? Color.FromRgb(0xEF, 0x44, 0x44) : Color.FromRgb(0xD4, 0xAF, 0x37)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 8),
                MaxWidth = 320,
                Opacity = 0
            };
            card.Child = new TextBlock
            {
                Text = message,
                Foreground = (Brush)FindResource("TextBrush"),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            };
            ToastPanel.Children.Add(card);
            card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3.4) };
            timer.Tick += delegate
            {
                timer.Stop();
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(180));
                fade.Completed += delegate { ToastPanel.Children.Remove(card); };
                card.BeginAnimation(OpacityProperty, fade);
            };
            timer.Start();
        }

        private void FadeIn(FrameworkElement element)
        {
            if (element == null)
                return;
            var shift = element.RenderTransform as TranslateTransform;
            if (shift == null)
            {
                shift = new TranslateTransform();
                element.RenderTransform = shift;
            }

            shift.Y = 8;
            element.Opacity = 0;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        }

        private Button ActiveTab()
        {
            if (TabPerformance != null && Equals(TabPerformance.Tag, "active"))
                return TabPerformance;
            if (TabCommunity != null && Equals(TabCommunity.Tag, "active"))
                return TabCommunity;
            if (TabSettings != null && Equals(TabSettings.Tag, "active"))
                return TabSettings;
            return TabLauncher;
        }

        private void MoveUnderline(Button tab)
        {
            var strip = TabUnderline == null ? null : TabUnderline.Parent as UIElement;
            if (tab == null || strip == null || TabUnderline == null || TabUnderlineShift == null || tab.ActualWidth <= 0)
                return;
            var point = tab.TranslatePoint(new Point(0, 0), strip);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(180);
            TabUnderlineShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(point.X, duration) { EasingFunction = ease });
            TabUnderline.BeginAnimation(WidthProperty, new DoubleAnimation(tab.ActualWidth, duration) { EasingFunction = ease });
        }

        private void RequestPing(Dimension selected)
        {
            var key = selected == null ? "" : selected.Id;
            if (key == _pingTarget)
                return;
            _pingTarget = key;
            _pingText = "—";
            if (selected == null || string.IsNullOrWhiteSpace(selected.Host) || selected.Port <= 0)
                return;
            var host = selected.Host;
            var port = selected.Port;
            System.Threading.Tasks.Task.Run(delegate
            {
                var ms = MeasurePing(host, port);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_pingTarget != key)
                        return;
                    _pingText = ms < 0 ? "—" : ms.ToString(CultureInfo.InvariantCulture) + " ms";
                    if (PlayMeta != null && _snapshot != null && _snapshot.SelectedDimension != null && _snapshot.SelectedDimension.Id == key)
                        PlayMeta.Text = ReplacePing(PlayMeta.Text, _pingText);
                }));
            });
        }

        private static string ReplacePing(string line, string ping)
        {
            if (string.IsNullOrEmpty(line))
                return ping;
            var parts = line.Split(new[] { "   ·   " }, StringSplitOptions.None);
            if (parts.Length < 3)
                return line;
            parts[2] = ping;
            return string.Join("   ·   ", parts);
        }

        private static int MeasurePing(string host, int port)
        {
            try
            {
                var started = DateTime.UtcNow;
                using (var client = new System.Net.Sockets.TcpClient())
                {
                    var connect = client.ConnectAsync(host, port);
                    if (!connect.Wait(1200) || !client.Connected)
                        return -1;
                }

                var elapsed = (int)(DateTime.UtcNow - started).TotalMilliseconds;
                return elapsed < 1 ? 1 : elapsed;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private string LocalizeBadge(string tone)
        {
            if (tone == IntegrityBadge.Verified)
                return T("Verified");
            if (tone == IntegrityBadge.Mismatch)
                return T("Mismatch");
            if (tone == IntegrityBadge.Incomplete)
                return T("Incomplete");
            if (tone == IntegrityBadge.Unverified)
                return T("Unverified");
            if (tone == IntegrityBadge.Missing)
                return T("NoClient");
            return T("Unchecked");
        }

        private string LocalizeLaa(string message)
        {
            if (message == "Enabled (4 GB)")
                return T("LaaEnabled");
            if (message != null && message.StartsWith("Not enabled", StringComparison.Ordinal))
                return T("LaaOff");
            if (message == "AnarchyOnline.exe was not found.")
                return T("LaaMissing");
            return message ?? "";
        }

        private static void SelectByTag(ComboBox box, string tag)
        {
            if (box == null || string.IsNullOrEmpty(tag))
                return;
            for (var i = 0; i < box.Items.Count; i++)
            {
                var item = box.Items[i] as ComboBoxItem;
                var value = item == null ? "" : item.Tag as string;
                if (string.IsNullOrEmpty(value) && item != null)
                    value = item.Content as string;
                if (string.Equals(value, tag, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
        }

        private static string ItemValue(ComboBox box)
        {
            var item = box == null ? null : box.SelectedItem as ComboBoxItem;
            if (item == null)
                return "";
            var tag = item.Tag as string;
            return string.IsNullOrEmpty(tag) ? (item.Content == null ? "" : item.Content.ToString()) : tag;
        }

        private void NoteResolvedTarget()
        {
            if (_snapshot == null || _snapshot.Plan == null || _snapshot.Plan.Diagnostics == null)
                return;
            var lines = _snapshot.Plan.Diagnostics;
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].StartsWith("Login server ", StringComparison.Ordinal))
                {
                    Note(lines[i]);
                    return;
                }
            }
        }

        private void Note(string message)
        {
            _notes.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + message);
            if (LogList != null && _snapshot != null)
            {
                var lines = new List<string>();
                if (_snapshot.Log != null)
                    lines.AddRange(_snapshot.Log);
                lines.AddRange(_notes);
                LogList.ItemsSource = lines;
            }
        }

        private void ShowLauncher(object sender, RoutedEventArgs e)
        {
            ShowPage("launcher");
        }

        private void ShowCommunity(object sender, RoutedEventArgs e)
        {
            ShowPage("community");
        }

        private void ShowSettings(object sender, RoutedEventArgs e)
        {
            ShowPage("settings");
        }

        private void ShowDisplaySettings(object sender, RoutedEventArgs e)
        {
            ShowPage("performance");
        }

        private void OptimizeClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                Toast(T("ChooseClient"), true);
                return;
            }

            var suggestion = WindowsOptimize.Suggest(_snapshot.Settings.DxvkFrameRateCap);
            var refresh = RefreshRates.Choose(WindowsDisplaySettings.CurrentRefreshHertz());
            var dialog = new OptimizeDialog(suggestion, refresh) { Owner = this };
            if (dialog.ShowDialog() != true)
                return;
            var outcome = WindowsOptimize.Apply(_snapshot.Settings.ClientDirectory, _snapshot.Settings.DxvkFrameRateCap, dialog.Read());
            ShowOptimizeResult("Optimize finished.", outcome);
            if (!string.IsNullOrEmpty(outcome.FrameRateCap))
                Apply(next => next.DxvkFrameRateCap = outcome.FrameRateCap, false);
        }

        private void RestoreDefaultsClick(object sender, RoutedEventArgs e)
        {
            var outcome = WindowsOptimize.Restore();
            ShowOptimizeResult(outcome.Lines.Count == 1 && outcome.Lines[0] == "Nothing to restore."
                ? "Nothing to restore."
                : "Previous settings restored.", outcome);
            if (!string.IsNullOrEmpty(outcome.FrameRateCap))
                Apply(next => next.DxvkFrameRateCap = outcome.FrameRateCap, false);
        }

        private void ShowOptimizeResult(string toast, OptimizeOutcome outcome)
        {
            Toast(toast, false);
            if (outcome == null || outcome.Lines == null)
                return;
            for (var i = 0; i < outcome.Lines.Count; i++)
                Note(outcome.Lines[i]);
            MessageBox.Show(this, string.Join("\n", outcome.Lines.ToArray()), "Optimize", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void EnsureDisplayEditor(string clientDirectory)
        {
            var key = clientDirectory ?? "";
            if (string.Equals(_displayClientDir, key, StringComparison.OrdinalIgnoreCase) && ResolutionCombo.Items.Count > 0)
            {
                UpdateResolutionBadge();
                return;
            }

            _displayClientDir = key;
            LoadDisplayEditor(key);
        }

        private void LoadDisplayEditor(string clientDirectory)
        {
            var found = AoPrefsService.FindPrefsXmlPath(clientDirectory);
            var path = AoPrefsService.ResolvePrefsXmlPath(clientDirectory);
            _diskDisplay = AoPrefsService.ReadDisplaySettings(found);
            PrefsPathText.Text = string.IsNullOrEmpty(path)
                ? "Choose the AORebirth client folder to locate Prefs.xml."
                : path;

            var resolutions = WindowsDisplaySettings.List(_diskDisplay.DisplayWidth, _diskDisplay.DisplayHeight);
            ResolutionCombo.Items.Clear();
            for (var i = 0; i < resolutions.Count; i++)
                ResolutionCombo.Items.Add(resolutions[i]);
            SelectResolution(_diskDisplay.DisplayWidth, _diskDisplay.DisplayHeight);
            SelectByTag(DisplayModeCombo, _diskDisplay.Mode);
            EnsureTagged(FxaaCombo, _diskDisplay.DisplayFXAAMode, FxaaLabel(_diskDisplay.DisplayFXAAMode));
            EnsureTagged(AfCombo, _diskDisplay.DisplayAnisotropicQuality, AfLabel(_diskDisplay.DisplayAnisotropicQuality));

            GuiCombo.Items.Clear();
            var skins = AoPrefsService.ListAvailableGuiSkins(clientDirectory, LocalAppDataPath());
            var guiName = string.IsNullOrWhiteSpace(_diskDisplay.GuiName) ? "Default" : _diskDisplay.GuiName;
            var hasSkin = false;
            for (var i = 0; i < skins.Count; i++)
            {
                GuiCombo.Items.Add(skins[i]);
                if (string.Equals(skins[i], guiName, StringComparison.OrdinalIgnoreCase))
                    hasSkin = true;
            }

            if (!hasSkin)
                GuiCombo.Items.Add(guiName);
            for (var i = 0; i < GuiCombo.Items.Count; i++)
            {
                if (string.Equals(GuiCombo.Items[i] as string, guiName, StringComparison.OrdinalIgnoreCase))
                {
                    GuiCombo.SelectedIndex = i;
                    break;
                }
            }

            SkipIntroBox.IsChecked = _diskDisplay.PlayIntro == 0;
            UpdateResolutionBadge();
        }

        private static string FxaaLabel(int mode)
        {
            if (mode == 0)
                return "Off (0)";
            if (mode == 1)
                return "Low (1)";
            if (mode == 2)
                return "Medium (2)";
            if (mode == 3)
                return "High (3)";
            return mode.ToString(CultureInfo.InvariantCulture);
        }

        private static string AfLabel(int quality)
        {
            if (quality == 0)
                return "Off (0)";
            if (quality == 4)
                return "4x (4)";
            if (quality == 8)
                return "8x (8)";
            if (quality == 16)
                return "16x (16)";
            return quality.ToString(CultureInfo.InvariantCulture) + "x (" + quality.ToString(CultureInfo.InvariantCulture) + ")";
        }

        private void SelectResolution(int width, int height)
        {
            for (var i = 0; i < ResolutionCombo.Items.Count; i++)
            {
                var item = ResolutionCombo.Items[i] as DisplayResolution;
                if (item != null && item.Width == width && item.Height == height)
                {
                    ResolutionCombo.SelectedIndex = i;
                    return;
                }
            }

            if (ResolutionCombo.Items.Count > 0)
                ResolutionCombo.SelectedIndex = 0;
        }

        private static void EnsureTagged(ComboBox box, int value, string label)
        {
            var tag = value.ToString(CultureInfo.InvariantCulture);
            for (var i = 0; i < box.Items.Count; i++)
            {
                var item = box.Items[i] as ComboBoxItem;
                if (item != null && string.Equals(item.Tag as string, tag, StringComparison.Ordinal))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }

            box.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
            box.SelectedIndex = box.Items.Count - 1;
        }

        private AoDisplaySettings ReadDisplayUi()
        {
            var settings = _diskDisplay == null ? AoDisplaySettings.CreateDefault() : _diskDisplay.Clone();
            var resolution = ResolutionCombo.SelectedItem as DisplayResolution;
            if (resolution != null)
            {
                settings.DisplayWidth = resolution.Width;
                settings.DisplayHeight = resolution.Height;
            }

            var modeItem = DisplayModeCombo.SelectedItem as ComboBoxItem;
            if (modeItem != null)
                settings.SetMode(ItemValue(DisplayModeCombo));
            settings.DisplayFXAAMode = TaggedInt(FxaaCombo, settings.DisplayFXAAMode);
            settings.DisplayAnisotropicQuality = TaggedInt(AfCombo, settings.DisplayAnisotropicQuality);
            var skin = GuiCombo.SelectedItem as string;
            if (!string.IsNullOrWhiteSpace(skin))
                settings.GuiName = skin;
            settings.PlayIntro = SkipIntroBox.IsChecked == true ? 0 : 1;
            return settings;
        }

        private static int TaggedInt(ComboBox box, int fallback)
        {
            var item = box == null ? null : box.SelectedItem as ComboBoxItem;
            if (item == null || item.Tag == null)
                return fallback;
            int parsed;
            if (int.TryParse(item.Tag.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        private bool DisplayIsModified()
        {
            if (_diskDisplay == null || ResolutionCombo.Items.Count == 0)
                return false;
            var ui = ReadDisplayUi();
            return ui.DisplayWidth != _diskDisplay.DisplayWidth
                || ui.DisplayHeight != _diskDisplay.DisplayHeight
                || !string.Equals(ui.Mode, _diskDisplay.Mode, StringComparison.Ordinal)
                || ui.DisplayFXAAMode != _diskDisplay.DisplayFXAAMode
                || ui.DisplayAnisotropicQuality != _diskDisplay.DisplayAnisotropicQuality
                || (ui.PlayIntro == 0) != (_diskDisplay.PlayIntro == 0)
                || !string.Equals(ui.GuiName ?? "", _diskDisplay.GuiName ?? "", StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateResolutionBadge()
        {
            if (ResolutionCombo.Items.Count == 0)
                return;
            ResolutionBadge.Content = ReadDisplayUi().BadgeText();
        }

        private void DisplayOptionChanged(object sender, EventArgs e)
        {
            if (_rendering || ResolutionCombo.Items.Count == 0)
                return;
            UpdateResolutionBadge();
        }

        private void SaveDisplayClick(object sender, RoutedEventArgs e)
        {
            string message;
            if (!SaveDisplaySettings(out message))
            {
                StatusCaption.Text = T("DisplayFailed");
                Note(message);
                Toast(message, true);
                return;
            }

            StatusCaption.Text = T("DisplaySaved");
            Note(message);
            Toast(T("DisplaySaved"), false);
        }

        private bool TrySaveDisplayIfModified()
        {
            if (!DisplayIsModified())
                return true;
            string message;
            if (!SaveDisplaySettings(out message))
            {
                StatusCaption.Text = "Could not save display settings.";
                Note(message);
                return false;
            }

            Note(message);
            return true;
        }

        private bool SaveDisplaySettings(out string message)
        {
            message = "";
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                message = "Choose the AORebirth client folder.";
                return false;
            }

            try
            {
                var path = AoPrefsService.ResolvePrefsXmlPath(_snapshot.Settings.ClientDirectory);
                if (string.IsNullOrEmpty(path))
                {
                    message = "Choose the AORebirth client folder.";
                    return false;
                }

                var settings = ReadDisplayUi();
                AoPrefsService.WriteDisplaySettings(path, settings, _snapshot.Settings.ClientDirectory, LocalAppDataPath());
                _diskDisplay = settings.Clone();
                SelectGui(_diskDisplay.GuiName);
                PrefsPathText.Text = path;
                UpdateResolutionBadge();
                message = "Saved display settings to " + path;
                return true;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return false;
            }
        }

        private void ShowPerformance(object sender, RoutedEventArgs e)
        {
            ShowPage("performance");
        }

        private void ShowPage(string page)
        {
            PageLauncher.Visibility = page == "launcher" ? Visibility.Visible : Visibility.Collapsed;
            PagePerformance.Visibility = page == "performance" ? Visibility.Visible : Visibility.Collapsed;
            PageCommunity.Visibility = page == "community" ? Visibility.Visible : Visibility.Collapsed;
            PageSettings.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;
            TabLauncher.Tag = page == "launcher" ? "active" : null;
            TabPerformance.Tag = page == "performance" ? "active" : null;
            TabCommunity.Tag = page == "community" ? "active" : null;
            TabSettings.Tag = page == "settings" ? "active" : null;
            var shown = page == "performance" ? (FrameworkElement)PagePerformance
                : page == "community" ? PageCommunity
                : page == "settings" ? PageSettings
                : PageLauncher;
            FadeIn(shown);
            MoveUnderline(ActiveTab());
        }

        private void DimensionClick(object sender, RoutedEventArgs e)
        {
            var button = sender as FrameworkElement;
            var id = button == null ? null : button.Tag as string;
            if (string.IsNullOrEmpty(id) || _snapshot == null || id == _snapshot.Settings.SelectedDimensionId)
                return;
            Apply(next => next.SelectedDimensionId = id, false);
        }

        private void RefreshClick(object sender, RoutedEventArgs e)
        {
            _ = RefreshDimensionsAsync();
            _ = RefreshStatusAsync();
        }

        private void PlayClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || _game == null)
                return;
            if (!TrySaveDisplayIfModified())
                return;
            if (_snapshot.Settings.BackupOnLaunch)
            {
                try
                {
                    var account = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "Funcom",
                        "Anarchy Online");
                    var zip = PlayerToolsHost.BackupTree(_snapshot.Settings.ClientDirectory, account, _snapshot.Settings.BackupKeep);
                    Note("UI backup " + zip);
                }
                catch (Exception ex)
                {
                    Note("UI backup failed. " + ex.Message);
                }
            }
            _game.PriorityName = _snapshot.Settings.CpuPriority;
            _game.Borderless = _snapshot.Settings.BorderlessWindow;
            var launching = !_snapshot.Settings.DryRun;
            if (launching)
                SetPlayBusy(true);
            NoteResolvedTarget();
            var result = _coordinator.Launch(_snapshot);
            Note(result.Message);
            StatusCaption.Text = result.Started ? T("Starting") : result.Message;
            if (!result.Started)
            {
                SetPlayBusy(false);
                if (!result.DryRun)
                    Toast(result.Message, true);
            }
            else
            {
                Toast(T("Starting"), false);
                var dimensionName = _snapshot.SelectedDimension == null ? "" : _snapshot.SelectedDimension.DisplayName;
                PlayerToolsHost.TryPresence(_snapshot.Settings.DiscordPresence, _snapshot.Settings.DiscordAppId, dimensionName);
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
                timer.Tick += delegate
                {
                    timer.Stop();
                    SetPlayBusy(false);
                };
                timer.Start();
            }
            if (result.Started && _snapshot.Settings.MinimizeAfterLaunch)
                WindowState = WindowState.Minimized;
        }

        private void OnGameExited(int pid, int code)
        {
            if (!CrashExit.IsAbnormal(code))
                return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                var hex = "0x" + unchecked((uint)code).ToString("X8");
                var choice = MessageBox.Show(this, "Anarchy Online exited abnormally (" + hex + "). Create a crash report?", "Crash report", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (choice != MessageBoxResult.Yes)
                    return;
                try
                {
                    var prefsPath = _snapshot == null ? "" : AoPrefsService.ResolvePrefsXmlPath(_snapshot.Settings.ClientDirectory);
                    var prefs = !string.IsNullOrEmpty(prefsPath) && System.IO.File.Exists(prefsPath) ? System.IO.File.ReadAllText(prefsPath) : "";
                    var log = new System.Text.StringBuilder();
                    if (_snapshot != null && _snapshot.Log != null)
                    {
                        for (var i = 0; i < _snapshot.Log.Count; i++)
                            log.AppendLine(_snapshot.Log[i]);
                    }
                    for (var i = 0; i < _notes.Count; i++)
                        log.AppendLine(_notes[i]);
                    var zip = PlayerToolsHost.CreateCrashReport(_snapshot == null ? "" : _snapshot.Settings.ClientDirectory, prefs, log.ToString(), code);
                    Note("Crash report " + zip);
                    var share = MessageBox.Show(this, "Saved " + zip + ".\n\nOpen the AO Rebirth Discord?", "Crash report", MessageBoxButton.YesNo, MessageBoxImage.Information);
                    if (share == MessageBoxResult.Yes)
                        Open("https://discord.gg/hJpuR5aaCD", "Discord");
                    else if (MessageBox.Show(this, "Open the AO Rebirth forum?", "Crash report", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                        Open("https://forum.ao-rebirth.com/", "Forum");
                }
                catch (Exception ex)
                {
                    Toast("Crash report failed. " + ex.Message, true);
                }
            }));
        }

        private void ManifestUrlLostFocus(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null || ManifestUrlBox.Text == (_snapshot.Settings.ManifestUrl ?? ""))
                return;
            Apply(next => next.ManifestUrl = ManifestUrlBox.Text.Trim(), false);
        }

        private void DiscordAppIdLostFocus(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null || DiscordAppIdBox.Text == (_snapshot.Settings.DiscordAppId ?? ""))
                return;
            Apply(next => next.DiscordAppId = DiscordAppIdBox.Text.Trim(), false);
        }

        private void BackupKeepLostFocus(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null)
                return;
            int keep;
            if (!int.TryParse((BackupKeepBox.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out keep) || keep < 1)
                keep = 10;
            if (keep == _snapshot.Settings.BackupKeep)
                return;
            Apply(next => next.BackupKeep = keep, false);
        }

        private void BackupOnLaunchChanged(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null)
                return;
            var value = BackupOnLaunchBox.IsChecked == true;
            if (value == _snapshot.Settings.BackupOnLaunch)
                return;
            Apply(next => next.BackupOnLaunch = value, false);
        }

        private void DiscordPresenceChanged(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null)
                return;
            var value = DiscordPresenceBox.IsChecked == true;
            if (value == _snapshot.Settings.DiscordPresence)
                return;
            Apply(next => next.DiscordPresence = value, false);
        }

        private async void VerifyFilesClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                Toast(T("ChooseClient"), true);
                return;
            }

            try
            {
                StatusCaption.Text = "Loading manifest...";
                var text = await PlayerToolsHost.LoadManifestTextAsync(_snapshot.Settings.ManifestUrl);
                var manifest = ClientManifest.Parse(text);
                var diff = PlayerToolsHost.Verify(_snapshot.Settings.ClientDirectory, manifest, delegate (string item) { Note(item); });
                var summary = "Missing " + diff.Missing.Count + ", modified " + diff.Modified.Count + ", extra " + diff.Extra.Count + ".";
                Note(summary);
                if (diff.Missing.Count == 0 && diff.Modified.Count == 0)
                {
                    Toast("Files verified. " + summary, false);
                    return;
                }

                if (MessageBox.Show(this, summary + "\n\nRepair the missing and modified files?", "Verify files", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;
                var repair = await PlayerToolsHost.RepairAsync(_snapshot.Settings.ClientDirectory, manifest, diff);
                Toast(repair, false);
                Note(repair);
            }
            catch (Exception ex)
            {
                Toast("Verify failed. " + ex.Message, true);
            }
        }

        private void GenerateManifestClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                Toast(T("ChooseClient"), true);
                return;
            }

            try
            {
                var path = PlayerToolsHost.Generate(_snapshot.Settings.ClientDirectory);
                Toast("Manifest written.", false);
                Note("Manifest " + path);
            }
            catch (Exception ex)
            {
                Toast("Could not write the manifest. " + ex.Message, true);
            }
        }

        private void RestoreBackupClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                Toast(T("ChooseClient"), true);
                return;
            }

            var backups = System.IO.Path.Combine(_snapshot.Settings.ClientDirectory, "Backups");
            var files = SettingsArchive.List(backups);
            if (files.Count == 0)
            {
                Toast("No Prefs backups were found.", true);
                return;
            }

            if (MessageBox.Show(this, "Restore " + System.IO.Path.GetFileName(files[0]) + " ? The current UI settings are backed up first.", "Restore backup", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            try
            {
                var account = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Funcom", "Anarchy Online");
                var clientPrefs = System.IO.Path.Combine(_snapshot.Settings.ClientDirectory, "Prefs");
                PlayerToolsHost.BackupTree(_snapshot.Settings.ClientDirectory, account, _snapshot.Settings.BackupKeep);
                SettingsArchive.Restore(files[0], clientPrefs, account);
                Toast("UI settings restored.", false);
            }
            catch (Exception ex)
            {
                Toast("Restore failed. " + ex.Message, true);
            }
        }

        private void RenderScaleClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null)
                return;
            var prefs = AoPrefsService.ResolvePrefsXmlPath(_snapshot.Settings.ClientDirectory);
            if (string.IsNullOrEmpty(prefs) || !System.IO.File.Exists(prefs))
            {
                Toast("Prefs.xml was not found.", true);
                return;
            }

            var current = AoPrefsService.ReadDisplaySettings(prefs);
            var nativeW = _snapshot.Settings.NativeWidth > 0 ? _snapshot.Settings.NativeWidth : current.DisplayWidth;
            var nativeH = _snapshot.Settings.NativeHeight > 0 ? _snapshot.Settings.NativeHeight : current.DisplayHeight;
            int width;
            int height;
            RenderScale.Choose(nativeW, nativeH, out width, out height);
            var xml = System.IO.File.ReadAllText(prefs);
            xml = AoPrefsService.SetRootValues(xml, new[] { "DisplayWidth", "DisplayHeight" }, new[]
            {
                width.ToString(CultureInfo.InvariantCulture),
                height.ToString(CultureInfo.InvariantCulture)
            });
            var backup = prefs + ".bak";
            if (!System.IO.File.Exists(backup))
                System.IO.File.Copy(prefs, backup, false);
            System.IO.File.WriteAllText(prefs, xml);
            Apply(next =>
            {
                next.NativeWidth = nativeW;
                next.NativeHeight = nativeH;
            }, false);
            Toast(width + "×" + height + ". " + RenderScale.Instructions(WindowsOptimize.PrimaryVendor()), false);
        }

        private void RestoreNativeClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || _snapshot.Settings.NativeWidth <= 0 || _snapshot.Settings.NativeHeight <= 0)
            {
                Toast("Native resolution has not been saved yet.", true);
                return;
            }

            var prefs = AoPrefsService.ResolvePrefsXmlPath(_snapshot.Settings.ClientDirectory);
            if (string.IsNullOrEmpty(prefs) || !System.IO.File.Exists(prefs))
            {
                Toast("Prefs.xml was not found.", true);
                return;
            }

            var xml = System.IO.File.ReadAllText(prefs);
            xml = AoPrefsService.SetRootValues(xml, new[] { "DisplayWidth", "DisplayHeight" }, new[]
            {
                _snapshot.Settings.NativeWidth.ToString(CultureInfo.InvariantCulture),
                _snapshot.Settings.NativeHeight.ToString(CultureInfo.InvariantCulture)
            });
            System.IO.File.WriteAllText(prefs, xml);
            Toast("Restored " + _snapshot.Settings.NativeWidth + "×" + _snapshot.Settings.NativeHeight + ".", false);
            Render();
        }

        private void ReShadeClick(object sender, RoutedEventArgs e)
        {
            var dxvk = _snapshot != null && DxvkInstallation.IsActive(_snapshot.Settings.ClientDirectory);
            if (!ReShadePolicy.AllowInstall(dxvk))
            {
                MessageBox.Show(this, ReShadePolicy.BlockedReason(), "ReShade", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                Toast(T("ChooseClient"), true);
                return;
            }

            var preset = System.IO.Path.Combine(_snapshot.Settings.ClientDirectory, "AORebirth.ini");
            System.IO.File.WriteAllText(preset, ReShadePolicy.PresetText());
            Note("ReShade preset " + preset + ". Default overlay key is Home.");
            Open("https://reshade.me/", "ReShade");
            Toast("ReShade preset written. Install starts at reshade.me. Overlay key is Home.", false);
        }

        private void BrowseClick(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog();
            dialog.Title = "Select the AORebirth client folder";
            if (!string.IsNullOrWhiteSpace(ClientPathBox.Text))
                dialog.InitialDirectory = ClientPathBox.Text;
            if (dialog.ShowDialog(this) == true)
                Apply(next => next.ClientDirectory = dialog.FolderName, true);
        }

        private void ClientPathLostFocus(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null || ClientPathBox.Text == _snapshot.Settings.ClientDirectory)
                return;
            Apply(next => next.ClientDirectory = ClientPathBox.Text, true);
        }

        private void ExecutableLostFocus(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null || ExecutableBox.Text == _snapshot.Settings.LaunchExecutable)
                return;
            Apply(next => next.LaunchExecutable = ExecutableBox.Text, false);
        }

        private void ArgumentsLostFocus(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null || ArgumentsBox.Text == (_snapshot.Settings.AdditionalLaunchArguments ?? ""))
                return;
            Apply(next => next.AdditionalLaunchArguments = ArgumentsBox.Text, false);
        }

        private void DryRunChanged(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null)
                return;
            var value = DryRunBox.IsChecked == true;
            if (value == _snapshot.Settings.DryRun)
                return;
            Apply(next => next.DryRun = value, false);
        }

        private void MinimizeChanged(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null)
                return;
            var value = MinimizeBox.IsChecked == true;
            if (value == _snapshot.Settings.MinimizeAfterLaunch)
                return;
            Apply(next => next.MinimizeAfterLaunch = value, false);
        }

        private void MinimizeWindow(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void CloseWindow(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void OpenAccount(object sender, RoutedEventArgs e)
        {
            Open("https://ao-rebirth.com/", "Account");
        }

        private void OpenDiscord(object sender, RoutedEventArgs e)
        {
            Open("https://discord.gg/hJpuR5aaCD", "Discord");
        }

        private void OpenForum(object sender, RoutedEventArgs e)
        {
            Open("https://forum.ao-rebirth.com/", "Forum");
        }

        private void OpenGuides(object sender, RoutedEventArgs e)
        {
            Open("https://ao-rebirth.com/aou/index.php", "Guides");
        }

        private void OpenDatabase(object sender, RoutedEventArgs e)
        {
            Open("https://ao-rebirth.com/database.php#items", "Database");
        }

        private void OpenSupport(object sender, RoutedEventArgs e)
        {
            Open("https://ao-rebirth.com/support.php", "Support");
        }

        private void Open(string url, string label)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                Note("Opened " + label + ".");
            }
            catch (Exception ex)
            {
                Note("Could not open " + label + ". " + ex.Message);
            }
        }

        private static string IntegrityWordText(string tone)
        {
            if (tone == IntegrityBadge.Verified)
                return "Verified";
            if (tone == IntegrityBadge.Mismatch)
                return "Mismatch";
            if (tone == IntegrityBadge.Incomplete)
                return "Incomplete";
            if (tone == IntegrityBadge.Unverified)
                return "Unverified";
            return "No client";
        }

        private static string DotForBadge(string tone)
        {
            if (tone == IntegrityBadge.Verified)
                return "ok";
            if (tone == IntegrityBadge.Mismatch)
                return "bad";
            if (tone == IntegrityBadge.Missing)
                return "off";
            return "warn";
        }

        private static Brush DotBrush(string tone)
        {
            if (tone == "ok")
                return new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
            if (tone == "warn")
                return new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            if (tone == "bad")
                return new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
            return new SolidColorBrush(Color.FromRgb(0x8A, 0x99, 0xB3));
        }

        private static void SelectCombo(ComboBox box, string text)
        {
            if (box == null || string.IsNullOrEmpty(text))
                return;
            for (var i = 0; i < box.Items.Count; i++)
            {
                var item = box.Items[i] as ComboBoxItem;
                var content = item == null ? "" : item.Content as string;
                if (string.Equals(content, text, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
        }

        private static string DescribeLargeAddress(string clientDirectory)
        {
            var exe = System.IO.Path.Combine(clientDirectory ?? "", "AnarchyOnline.exe");
            if (!System.IO.File.Exists(exe))
                return "AnarchyOnline.exe was not found.";
            try
            {
                return LargeAddressAware.IsEnabled(System.IO.File.ReadAllBytes(exe))
                    ? "Enabled (4 GB)"
                    : "Not enabled. The 4 GB patch is available.";
            }
            catch (Exception ex)
            {
                return "Could not read AnarchyOnline.exe. " + ex.Message;
            }
        }

        private DxvkSettings CurrentDxvk()
        {
            var settings = _snapshot == null ? LauncherSettings.CreateDefault() : _snapshot.Settings;
            return new DxvkSettings
            {
                FrameRateCap = settings.DxvkFrameRateCap,
                VSync = settings.DxvkVSync,
                LowLatency = settings.DxvkLowLatency,
                Hud = settings.DxvkHud
            };
        }

        private void DxvkOptionChanged(object sender, EventArgs e)
        {
            if (_rendering || _snapshot == null || FpsCombo.SelectedItem == null || HudCombo.SelectedItem == null)
                return;
            Apply(next =>
            {
                next.DxvkFrameRateCap = ItemValue(FpsCombo);
                next.DxvkHud = ItemValue(HudCombo);
                next.DxvkVSync = VsyncBox.IsChecked == true;
                next.DxvkLowLatency = LatencyBox.IsChecked == true;
            }, false);
            if (DxvkInstallation.IsActive(_snapshot.Settings.ClientDirectory))
                DxvkInstallation.WriteConfiguration(_snapshot.Settings.ClientDirectory, DxvkConfig.Render(CurrentDxvk()));
        }

        private void PriorityChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_rendering || _snapshot == null || PriorityCombo.SelectedItem == null)
                return;
            var stored = ItemValue(PriorityCombo);
            if (stored == _snapshot.Settings.CpuPriority)
                return;
            Apply(next => next.CpuPriority = stored, false);
        }

        private void BorderlessChanged(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null)
                return;
            var value = BorderlessBox.IsChecked == true;
            if (value == _snapshot.Settings.BorderlessWindow)
                return;
            Apply(next => next.BorderlessWindow = value, false);
        }

        private void ToggleMaximize(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (MaxButton != null)
            {
                var maximized = WindowState == WindowState.Maximized;
                MaxButton.Content = maximized ? "❐" : "□";
                MaxButton.ToolTip = maximized ? "Restore" : "Maximize";
            }

            ApplyUiScale();
        }

        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplyUiScale();
        }

        private void UiScaleChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_rendering || _snapshot == null || UiScaleCombo.SelectedItem == null)
                return;
            var mode = LauncherChrome.NormalizeScale(ItemValue(UiScaleCombo));
            if (mode == LauncherChrome.NormalizeScale(_snapshot.Settings.UiScale))
            {
                ApplyUiScale();
                return;
            }

            Apply(next => next.UiScale = mode, false);
        }

        private void ApplyUiScale()
        {
            if (UiScaleTransform == null)
                return;
            var mode = _snapshot == null ? "Auto" : _snapshot.Settings.UiScale;
            var scale = LauncherChrome.Scale(mode, ActualWidth, ActualHeight);
            UiScaleTransform.ScaleX = scale;
            UiScaleTransform.ScaleY = scale;
            var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(this);
            if (chrome != null)
                chrome.CaptionHeight = 56 * scale;
            FitTitleBar();
        }

        private void FitTitleBar()
        {
            if (AccountButton == null || DiscordButton == null || OverflowButton == null || UiScaleTransform == null)
                return;
            var scale = UiScaleTransform.ScaleX < 1 ? 1 : UiScaleTransform.ScaleX;
            var dpi = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null && source.CompositionTarget.TransformToDevice.M11 > 0)
                dpi = source.CompositionTarget.TransformToDevice.M11;
            AccountButton.Visibility = Visibility.Visible;
            DiscordButton.Visibility = Visibility.Visible;
            AccountButton.Measure(new Size(double.PositiveInfinity, 56));
            DiscordButton.Measure(new Size(double.PositiveInfinity, 56));
            var account = AccountButton.DesiredSize.Width;
            var discord = DiscordButton.DesiredSize.Width;
            var fit = TitleBarLayout.Arrange(ActualWidth, ActualHeight, dpi, scale, account, discord);
            AccountButton.Visibility = fit.ShowAccount ? Visibility.Visible : Visibility.Collapsed;
            DiscordButton.Visibility = fit.ShowDiscord ? Visibility.Visible : Visibility.Collapsed;
            OverflowButton.Visibility = fit.ShowOverflow ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowTitleOverflow(object sender, RoutedEventArgs e)
        {
            if (OverflowButton == null || OverflowButton.ContextMenu == null)
                return;
            OverflowButton.ContextMenu.PlacementTarget = OverflowButton;
            OverflowButton.ContextMenu.IsOpen = true;
        }

        private static string LocalAppDataPath()
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        private void SelectGui(string guiName)
        {
            if (GuiCombo == null)
                return;
            var name = string.IsNullOrWhiteSpace(guiName) ? "Default" : guiName;
            for (var i = 0; i < GuiCombo.Items.Count; i++)
            {
                if (string.Equals(GuiCombo.Items[i] as string, name, StringComparison.OrdinalIgnoreCase))
                {
                    GuiCombo.SelectedIndex = i;
                    return;
                }
            }

            GuiCombo.Items.Add(name);
            GuiCombo.SelectedIndex = GuiCombo.Items.Count - 1;
        }

        private void RestoreWindowPlacement(LauncherSettings settings)
        {
            if (settings == null || settings.WindowWidth < MinWidth || settings.WindowHeight < MinHeight)
                return;
            if (!LauncherChrome.IsOnScreen(settings.WindowLeft, settings.WindowTop, settings.WindowWidth, settings.WindowHeight, CaptureMonitors()))
                return;
            _placing = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = settings.WindowLeft;
            Top = settings.WindowTop;
            Width = settings.WindowWidth;
            Height = settings.WindowHeight;
            if (settings.WindowMaximized)
                WindowState = WindowState.Maximized;
            _placing = false;
        }

        private void SaveWindowPlacement(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_placing || _snapshot == null || _coordinator == null || WindowState == WindowState.Minimized)
                return;
            var bounds = WindowState == WindowState.Maximized ? RestoreBounds : new Rect(Left, Top, ActualWidth, ActualHeight);
            var next = _snapshot.Settings.Clone();
            next.WindowLeft = (int)bounds.Left;
            next.WindowTop = (int)bounds.Top;
            next.WindowWidth = Math.Max((int)bounds.Width, (int)MinWidth);
            next.WindowHeight = Math.Max((int)bounds.Height, (int)MinHeight);
            next.WindowMaximized = WindowState == WindowState.Maximized;
            _coordinator.SaveAndInspect(next);
        }

        private static ScreenRect[] CaptureMonitors()
        {
            var found = new System.Collections.Generic.List<ScreenRect>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr monitor, IntPtr hdc, ref RECT rect, IntPtr data)
            {
                var info = new MONITORINFO();
                info.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfo(monitor, ref info))
                {
                    found.Add(new ScreenRect
                    {
                        X = info.rcMonitor.Left,
                        Y = info.rcMonitor.Top,
                        Width = info.rcMonitor.Right - info.rcMonitor.Left,
                        Height = info.rcMonitor.Bottom - info.rcMonitor.Top
                    });
                }

                return true;
            }, IntPtr.Zero);
            return found.ToArray();
        }

        private void GpuPrefChanged(object sender, RoutedEventArgs e)
        {
            if (_rendering || _snapshot == null)
                return;
            var exe = System.IO.Path.Combine(_snapshot.Settings.ClientDirectory ?? "", "AnarchyOnline.exe");
            if (!System.IO.File.Exists(exe))
            {
                StatusCaption.Text = "Choose the AORebirth client folder before setting the GPU.";
                return;
            }

            try
            {
                WindowsGpuPreferences.SetDedicated(exe, GpuPrefBox.IsChecked == true);
                Note(GpuPrefBox.IsChecked == true
                    ? "Windows will prefer the high-performance GPU for AnarchyOnline.exe."
                    : "Removed the dedicated GPU preference for AnarchyOnline.exe.");
            }
            catch (Exception ex)
            {
                Note("Could not update the GPU preference. " + ex.Message);
            }
        }

        private async void InstallDxvkClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                StatusCaption.Text = "Choose the AORebirth client folder.";
                return;
            }

            StatusCaption.Text = "Downloading DXVK…";
            try
            {
                using (var http = new System.Net.Http.HttpClient())
                {
                    http.Timeout = TimeSpan.FromSeconds(60);
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("AORebirthLauncher/1.0");
                    var json = await http.GetStringAsync("https://api.github.com/repos/doitsujin/dxvk/releases/latest");
                    var url = DxvkReleaseJson.FindTarGzUrl(json);
                    if (url.Length == 0)
                        throw new InvalidOperationException("The latest DXVK release has no tar.gz asset.");
                    var bytes = await http.GetByteArrayAsync(url);
                    var dll = DxvkArchive.ExtractX32D3d9(new System.IO.MemoryStream(bytes));
                    DxvkInstallation.Install(_snapshot.Settings.ClientDirectory, dll, DxvkConfig.Render(CurrentDxvk()));
                }

                StatusCaption.Text = T("DxvkInstalled");
                Note(T("DxvkInstalled"));
                Toast(T("DxvkInstalled"), false);
                Render();
            }
            catch (Exception ex)
            {
                StatusCaption.Text = T("DxvkFailed");
                Note(T("DxvkFailed") + " " + ex.Message);
                Toast(T("DxvkFailed"), true);
            }
        }

        private void RemoveDxvkClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
                return;
            DxvkInstallation.Remove(_snapshot.Settings.ClientDirectory);
            StatusCaption.Text = "DXVK removed. The game is back on DirectX 9.";
            Note("Removed DXVK and restored d3d9.dll.bak when it was present.");
            Render();
        }

        private void EnableLaaClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null)
                return;
            var exe = System.IO.Path.Combine(_snapshot.Settings.ClientDirectory ?? "", "AnarchyOnline.exe");
            try
            {
                var message = LargeAddressAware.EnableOnDisk(exe);
                LaaStateText.Text = message;
                StatusCaption.Text = message;
                Note(message);
            }
            catch (Exception ex)
            {
                StatusCaption.Text = "4 GB patch failed.";
                Note("4 GB patch failed. " + ex.Message);
            }
        }

        private void BackupPrefsClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
            {
                StatusCaption.Text = "Choose the AORebirth client folder.";
                return;
            }

            try
            {
                var funcom = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Funcom",
                    "Anarchy Online");
                var zip = PrefsBackup.Create(_snapshot.Settings.ClientDirectory, funcom, DateTime.Now);
                StatusCaption.Text = "Prefs saved to " + zip;
                Note("Prefs backup created. " + zip);
            }
            catch (Exception ex)
            {
                StatusCaption.Text = "Prefs backup failed.";
                Note("Prefs backup failed. " + ex.Message);
            }
        }

        private void OpenBackupsClick(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || string.IsNullOrWhiteSpace(_snapshot.Settings.ClientDirectory))
                return;
            var folder = System.IO.Path.Combine(_snapshot.Settings.ClientDirectory, "Backups");
            System.IO.Directory.CreateDirectory(folder);
            Open(folder, "Backups");
        }

        private async System.Threading.Tasks.Task RefreshNewsAsync()
        {
            ShowNewsSkeleton();
            try
            {
                using (var http = new System.Net.Http.HttpClient())
                {
                    http.Timeout = TimeSpan.FromSeconds(8);
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("AORebirthLauncher/1.0");
                    var html = await http.GetStringAsync("https://ao-rebirth.com/launcher/index.html");
                    var notes = LauncherNewsParser.Parse(html);
                    if (notes.Count == 0)
                    {
                        ShowNewsFallback(true);
                        return;
                    }

                    BriefingStack.Children.Clear();
                    for (var i = 0; i < notes.Count; i++)
                        BriefingStack.Children.Add(NewsCard(notes[i]));
                }
            }
            catch (Exception)
            {
                ShowNewsFallback(true);
            }
        }

        private void ShowNewsSkeleton()
        {
            if (BriefingStack == null)
                return;
            BriefingStack.Children.Clear();
            for (var i = 0; i < 2; i++)
            {
                var bone = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x23, 0x33)),
                    CornerRadius = new CornerRadius(8),
                    Height = 64,
                    Margin = new Thickness(0, 0, 0, 8),
                    Opacity = 0.45
                };
                bone.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 0.7, TimeSpan.FromMilliseconds(700))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                });
                BriefingStack.Children.Add(bone);
            }
        }

        private void ShowNewsFallback(bool offline)
        {
            BriefingStack.Children.Clear();
            if (offline)
            {
                BriefingStack.Children.Add(new TextBlock
                {
                    Text = T("NewsOffline"),
                    Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x99, 0xB3)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 8)
                });
            }

            BriefingStack.Children.Add(NewsCard(new BriefingNote(T("BriefingCap"), T("BriefingCapBody"))));
            BriefingStack.Children.Add(NewsCard(new BriefingNote(T("BriefingExp"), T("BriefingExpBody"))));
            BriefingStack.Children.Add(NewsCard(new BriefingNote(T("BriefingUpdate"), T("BriefingUpdateBody"))));
        }

        private Button NewsCard(BriefingNote note)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = note.Title,
                Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xC6, 0x74)),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrEmpty(note.Date))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = note.Date,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x99, 0xB3)),
                    FontSize = 11,
                    Margin = new Thickness(0, 4, 0, 0)
                });
            }

            if (!string.IsNullOrWhiteSpace(note.Excerpt))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = note.Excerpt,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xCF, 0xD8, 0xE8)),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 0)
                });
            }

            var button = new Button
            {
                Content = stack,
                Tag = note.Url,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = new SolidColorBrush(Color.FromRgb(0x0A, 0x0E, 0x1A)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x3D, 0xD4, 0xAF, 0x37)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            button.Click += delegate { Open(note.Url, note.Title); };
            return button;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorProc callback, IntPtr data);

        private delegate bool MonitorProc(IntPtr monitor, IntPtr hdc, ref RECT rect, IntPtr data);

        private struct POINT
        {
            public int X;
            public int Y;
        }

        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private sealed class DimensionRow
        {
            public string Id { get; set; }

            public string Name { get; set; }

            public string Tag { get; set; }

            public string Detail { get; set; }

            public string StatusText { get; set; }

            public bool Selected { get; set; }

            public bool IsRebirth { get; set; }

            public Brush StatusBrush { get; set; }

            public string Players { get; set; }
        }
    }
}
