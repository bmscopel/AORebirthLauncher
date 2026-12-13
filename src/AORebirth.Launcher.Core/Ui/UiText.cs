using System;
using System.Collections.Generic;

namespace AORebirth.Launcher.Core.Ui
{
    public static class UiText
    {
        private static readonly Dictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal);

        static UiText()
        {
            Add("NavLauncher", "LAUNCHER");
            Add("NavPerformance", "PERFORMANCE");
            Add("NavCommunity", "COMMUNITY");
            Add("NavSettings", "SETTINGS");
            Add("Account", "Account");
            Add("Discord", "Discord");
            Add("Play", "PLAY  ›");
            Add("Preview", "PREVIEW  ›");
            Add("Launching", "Launching...");
            Add("Tagline", "A world of contrasts. A future worth fighting for.");
            Add("Ready", "Ready to launch Anarchy Online");
            Add("Starting", "Anarchy Online is starting.");
            Add("SelectDimension", "SELECT DIMENSION");
            Add("Refresh", "Refresh Servers");
            Add("News", "NEWS");
            Add("NewsOffline", "Offline. Live news could not be loaded.");
            Add("Guides", "Guides");
            Add("Database", "Database");
            Add("Forum", "Forum");
            Add("Support", "Support");
            Add("BriefingCap", "LEVEL CAP 220");
            Add("BriefingCapBody", "The private server keeps the classic cap.");
            Add("BriefingExp", "EXPANSIONS");
            Add("BriefingExpBody", "Notum Wars, Shadowlands, Alien Invasion, and Lost Eden.");
            Add("BriefingUpdate", "UPDATE 18.8");
            Add("BriefingUpdateBody", "New graphics client. Local build 18.8.62_EP2.");
            Add("Players", "{0} players");
            Add("Player", "1 player");
            Add("Offline", "Offline");
            Add("LocalServer", "Local");
            Add("NoStatus", "No status");
            Add("DxvkOn", "DXVK is active. Anarchy Online will render through Vulkan.");
            Add("DxvkOff", "DirectX 9. Install DXVK to render through Vulkan on this Radeon.");
            Add("GpuOn", "GPU: DXVK Active");
            Add("GpuOff", "DirectX 9");
            Add("DxvkTitle", "DXVK GPU RENDERER");
            Add("InstallDxvk", "Install / Enable DXVK");
            Add("RemoveDxvk", "Disable / Remove DXVK");
            Add("FpsCap", "FPS CAP");
            Add("Unlimited", "Unlimited");
            Add("Vsync", "VSync");
            Add("LowLatency", "Low latency");
            Add("Hud", "DXVK HUD");
            Add("HudOff", "Off");
            Add("HudFps", "FPS");
            Add("HudGpu", "GPU + FPS");
            Add("DedicatedGpu", "DEDICATED GPU");
            Add("GpuPref", "Force AnarchyOnline.exe onto the high-performance GPU");
            Add("DisplayTitle", "DISPLAY & RESOLUTION");
            Add("Resolution", "RESOLUTION");
            Add("DisplayMode", "DISPLAY MODE");
            Add("ModeBorderless", "Borderless Windowed");
            Add("ModeFullscreen", "Fullscreen");
            Add("ModeWindowed", "Windowed");
            Add("Fxaa", "FXAA");
            Add("FxaaOff", "Off (0)");
            Add("FxaaLow", "Low (1)");
            Add("FxaaMedium", "Medium (2)");
            Add("FxaaHigh", "High (3)");
            Add("Af", "ANISOTROPIC FILTERING");
            Add("AfOff", "Off (0)");
            Add("GuiSkin", "GUI SKIN");
            Add("SkipIntro", "Skip intro movie");
            Add("SaveDisplay", "Save Display Settings");
            Add("DisplaySaved", "Display settings saved.");
            Add("DisplayFailed", "Could not save display settings.");
            Add("RamTitle", "4 GB RAM");
            Add("EnableLaa", "Enable 4 GB Patch");
            Add("LaaEnabled", "Enabled (4 GB)");
            Add("LaaOff", "Not enabled. The 4 GB patch is available.");
            Add("LaaMissing", "AnarchyOnline.exe was not found.");
            Add("LaunchOpt", "LAUNCH OPTIMIZATION");
            Add("CpuPriority", "CPU PRIORITY");
            Add("PriorityNormal", "Normal");
            Add("PriorityAbove", "Above Normal");
            Add("PriorityHigh", "High");
            Add("BorderlessHelp", "Borderless window helper (opt in)");
            Add("BorderlessHint", "After Play, the game window loses its title bar when it is still windowed.");
            Add("CommunityTitle", "COMMUNITY");
            Add("CommunityLead", "AO Rebirth on the web. Each card opens in your browser.");
            Add("ClientFolder", "CLIENT FOLDER");
            Add("Browse", "Browse");
            Add("Executable", "EXECUTABLE");
            Add("LaunchOptions", "LAUNCH OPTIONS");
            Add("ExtraFlags", "EXTRA LAUNCH FLAGS");
            Add("DryRun", "Dry run (do not start the game)");
            Add("Minimize", "Minimize launcher after starting the game");
            Add("BackupPrefs", "Back up Prefs");
            Add("OpenBackups", "Open Backups Folder");
            Add("Isolation", "AnarchyPatcher.exe is permanently isolated.");
            Add("Integrity", "PATCH INTEGRITY");
            Add("Diagnostics", "DIAGNOSTICS");
            Add("SettingsSaved", "Settings saved.");
            Add("DxvkInstalled", "DXVK is installed. Play will use Vulkan.");
            Add("DxvkRemoved", "DXVK removed. The game is back on DirectX 9.");
            Add("DxvkFailed", "DXVK install failed.");
            Add("PrefsSaved", "Prefs saved.");
            Add("PrefsFailed", "Prefs backup failed.");
            Add("ChooseClient", "Choose the AORebirth client folder.");
            Add("TipFps", "Caps frames per second in dxvk.conf. Unlimited writes 0.");
            Add("TipVsync", "Turns DXVK vertical sync on or off.");
            Add("TipLatency", "Shortens the frame queue so clicks land sooner.");
            Add("TipHud", "Shows FPS or GPU stats over the game.");
            Add("TipGpu", "Asks Windows to use the high-performance GPU for this executable.");
            Add("TipResolution", "Writes DisplayWidth and DisplayHeight in Prefs.xml.");
            Add("TipMode", "Borderless window, fullscreen, or a normal window.");
            Add("TipFxaa", "Smooths edges. 0 is off, 3 is strongest.");
            Add("TipAf", "Keeps angled textures sharp. 16x is the maximum.");
            Add("TipSkin", "Skins from cd_image\\gui and the account Gui folder. A saved skin that is not in either list is kept.");
            Add("TipIntro", "Checked writes PlayIntro=0 and skips the opening movie.");
            Add("TipSaveDisplay", "Writes Prefs.xml now. Play also writes it when something changed.");
            Add("TipLaa", "Sets the 4 GB flag on the executable, keeping a .bak the first time.");
            Add("TipPriority", "Process priority after AnarchyOnline.exe starts.");
            Add("TipBorderless", "Optional. Strips the game window frame after launch.");
            Add("TipClient", "Folder that contains AnarchyOnline.exe.");
            Add("TipExecutable", "Executable file name inside the client folder.");
            Add("TipFlags", "Extra flags. If they include IA, IP, or DU, they replace the generated ones.");
            Add("TipDryRun", "Shows the command and does not start the game.");
            Add("TipMinimize", "Minimizes this window after a successful start.");
            Add("TipBackup", "Zips the Prefs folder, or the Funcom folder when the local one is missing.");
            Add("VersionWord", "VERSION");
            Add("Unchecked", "Unchecked");
            Add("Verified", "Verified");
            Add("Mismatch", "Mismatch");
            Add("Incomplete", "Incomplete");
            Add("Unverified", "Unverified");
            Add("NoClient", "No client");
            Add("GpuPrefOn", "Windows will prefer the high-performance GPU for AnarchyOnline.exe.");
            Add("GpuPrefOff", "Removed the dedicated GPU preference for AnarchyOnline.exe.");
            Add("LaaFailed", "4 GB patch failed.");
        }

        public static IReadOnlyCollection<string> Keys
        {
            get { return English.Keys; }
        }

        public static string Get(string key)
        {
            string value;
            if (key != null && English.TryGetValue(key, out value))
                return value;
            return key ?? "";
        }

        public static string Format(string key, string argument)
        {
            return Get(key).Replace("{0}", argument ?? "");
        }

        private static void Add(string key, string english)
        {
            English.Add(key, english);
        }
    }
}
