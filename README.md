# AO Rebirth Launcher

Unofficial community launcher for [Anarchy Online Rebirth](https://ao-rebirth.com/). It is a native Windows WPF app. It is not affiliated with Funcom, and it does not run Funcom's updater.

Drop `AORebirthLauncher.exe` in the folder that already contains `AnarchyOnline.exe`. The launcher reads that client, lets you pick a dimension, and starts the game with a direct login token for the server you selected.

## Features

- Borderless window you can resize and maximize. The layout fills the window, and UI scale (Auto, or 100% through 200%) enlarges text and controls. Size, position, maximized state, and UI scale are remembered.
- Dark and gold theme, English UI, live news from ao-rebirth.com, and a server status line.
- Login tokens built from the selected dimension. `IA` is the server IPv4 as a little-endian uint32, `IP` is the port, and `DU` continues to the login screen.
- Performance tools: 32-bit DXVK, a tuned `dxvk.conf`, dedicated-GPU preference, the 4 GB large-address flag, CPU priority, and an optional borderless helper for the game window.
- Optimize and Restore defaults for this PC. Graphics presets write only three `Prefs.xml` keys.
- Verify and repair from `aor-manifest.json` (or a manifest URL).
- Zip backup and restore of the Prefs tree.
- Crash-report zip when `AnarchyOnline.exe` exits with a non-zero code.
- Render scale for driver upscaling (AMD Radeon Super Resolution or NVIDIA Image Scaling).
- Discord Rich Presence stays off until you set an application id.

`AnarchyPatcher.exe` is refused as the executable, as a path, and inside launch arguments. That isolation cannot be turned off.

## Login token

| Dimension | Login server | Arguments |
| --- | --- | --- |
| AO Rebirth | `2.24.96.30:7500` | `IA509614082 IP7500 DU` |
| AO Rebirth local | `127.0.0.1:7500` | `IA16777343 IP7500 DU` |
| Rubi-Ka | `37.18.192.41:7505` | `IA700453413 IP7505 DU` |

`IA` is `a + (b << 8) + (c << 16) + (d << 24)` for IPv4 `a.b.c.d`. A hostname is resolved with DNS and the first IPv4 is used. Extra flags in Settings are appended, unless they already contain `IA`, `IP`, or `DU`, in which case they replace the generated flags.

## Game tweaks

These are what the launcher changes on the machine or in the client folder. The reference copies of the DXVK binary and config live in `game-tweaks/dxvk/`. No Anarchy Online game files are in this repository.

### DXVK 3.2.1

`game-tweaks/dxvk/d3d9.dll` is the official unmodified 32-bit `x32/d3d9.dll` from [DXVK 3.2.1](https://github.com/doitsujin/dxvk/releases/tag/v3.2.1). DXVK is zlib/libpng licensed; the notice is `game-tweaks/dxvk/LICENSE`. The launcher can also download the current DXVK release and install that same 32-bit DLL next to `AnarchyOnline.exe`.

`game-tweaks/dxvk/dxvk.conf` is the tuned config:

- `d3d9.textureMemory = 64` limits how much managed texture memory the 32-bit client tries to keep.
- `dxvk.trackPipelineLifetime = True` lets DXVK drop pipelines that are no longer used.
- `d3d9.maxAvailableMemory = 2048` reports a 2 GB video-memory budget, which matches the 32-bit process.
- `d3d9.maxFrameRate` is the FPS cap. `0` means unlimited. Optimize sets it to the monitor refresh rate, or 60 when the refresh rate cannot be read. A cap you typed yourself is kept when it is a different number. `d3d9.presentInterval` is VSync (`0` off, `1` on). `d3d9.maxFrameLatency = 1` is the low-latency queue.

`d3d9.evictManagedOnUnlock` is not written. Current DXVK no longer has that option.

### Optimize and Restore defaults

Optimize is per machine. It can install DXVK and the memory lines above, set the FPS cap, prefer the high-performance GPU, turn fullscreen optimizations off without removing other compatibility flags, turn on Windows Game Mode, and switch a Balanced or Power saver plan to Ultimate Performance when that plan exists, otherwise High performance. Defender exclusion is optional and off by default. Restore defaults puts back the snapshot saved in `optimize-state.txt`.

### Prefs.xml presets

Graphics presets write only these keys:

| Preset | DisplayStripMIPs | DisplayAnisotropicQuality | DisplayFXAAMode |
| --- | --- | --- | --- |
| Performance | 2 | 0 | 0 |
| Balanced | 1 | 8 | 1 |
| Quality | 0 | 16 | 2 |

The display editor writes the real `Prefs.xml` (the portable `client\Prefs\Prefs.xml` first, otherwise the newest Funcom account prefs). The first edit keeps `Prefs.xml.bak`. A `GUIName` that is not in the skin list is not replaced with `Default`.

### Verify and repair

Repair compares the client with a manifest URL, or with `aor-manifest.json` next to the launcher. Each entry is a path, size, and SHA-256. Prefs, logs, screenshots, `d3d9.dll`, `dxvk.conf`, ReShade files, the launcher, and `AnarchyPatcher*` are excluded. Settings can generate a manifest from the current client.

### Prefs backup and crash reports

Backup zips the client `Prefs` folder and `%LOCALAPPDATA%\Funcom\Anarchy Online` into `Backups\Prefs-<timestamp>.zip`. Restore unpacks a backup you choose. An optional backup on every launch keeps the last 10. If the game exits with a non-zero code, the launcher can zip a crash report onto the Desktop and offer the AO Rebirth Discord and forum links.

### Render scale

Render scale writes a lower `DisplayWidth` and `DisplayHeight` of the same aspect so the driver can upscale. 3440×1440 becomes 2580×1080, and 2560×1440 becomes 1920×1080. Other sizes use three quarters of each side, rounded to an even number. Native resolution writes the saved native size back.

### Discord Rich Presence

The toggle defaults to on, but nothing is sent until `discordAppId` is set. The client speaks the local Discord IPC pipe protocol. There is no bundled Discord application.

### ReShade

ReShade is not downloaded. While DXVK is active the button is blocked, because ReShade would replace `d3d9.dll`. With DXVK off, the launcher writes an `AORebirth.ini` CAS preset and opens reshade.me.

## Build

Install the .NET 8 SDK. From this folder:

```
dotnet test AORebirth.Launcher.sln
dotnet publish src/AORebirth.Launcher.Desktop/AORebirth.Launcher.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The executable is `bin/Release/net8.0-windows/win-x64/publish/AORebirthLauncher.exe` under the Desktop project. GitHub Actions runs the tests and that publish on `windows-latest`.

## Install

1. Build the exe, or use a release build.
2. Copy `AORebirthLauncher.exe` into the AO Rebirth folder, next to `AnarchyOnline.exe`.
3. Start the launcher and press Play.

Settings are stored at `%APPDATA%\AORebirthLauncher\settings.json`. Set `AOREBIRTH_LAUNCHER_SETTINGS` to use a different file.

## Layout

```
src/AORebirth.Launcher.Core/       shared C# (login, prefs, DXVK config, repair)
src/AORebirth.Launcher.Desktop/    WPF window
tests/                             xUnit tests
game-tweaks/dxvk/                  DXVK 3.2.1 x32 d3d9.dll, dxvk.conf, zlib license
.github/workflows/ci.yml           Windows build and tests
```

## License

The launcher is [MIT](LICENSE), copyright 2026 Bruno Scopel.

DXVK is a separate work under the zlib/libpng license in `game-tweaks/dxvk/LICENSE`. The `d3d9.dll` in that folder is an unmodified official build.
