# larp launcher

A small Windows launcher for LARP. Pick a game executable, choose a preset, and press **play**. The launcher manages local runtime builds and passes your settings to the selected build.

**Bring your own game files.** The download contains the launcher and this guide. You supply a compatible game executable and the rest of its game directory. LARP is a separate project. This launcher does not supply games, download game assets, or make an unsupported title compatible.

![The launcher home screen with play and three resolution presets](docs/launcher.png)

## Getting started

1. Download **larp-launcher-windows.zip** from [Releases](https://github.com/ughhlarpers/larp-launcher/releases), extract it to a writable folder, and open **LarpLauncher.exe**. Windows x64 with .NET Framework 4.8 is recommended.
2. Open **updates**. Import a complete LARP runtime ZIP, or paste a trusted LARP source repository into **github url** and select **import github**. A source build requires Rust with the MSVC toolchain, Visual Studio C++ build tools, and the Windows SDK with the x64 DXC shader compiler. For an existing installation, the launcher also recognizes version folders such as `1.0.8\larp.exe` beside itself.
3. In **settings**, browse to your own game executable and choose an installed release. Return to the home screen and select **play**.

While that game is running, a live session row shows the active build and process ID. Choose **show** to bring its game window forward. A background session is labeled **no window**. Choose **end session** and confirm to terminate the selected process, then press **play** to start the currently selected build. Ending a session can discard unsaved progress.

### Warm up ahead of time

Choose **warm up** to start the actual game with the selected settings. You can leave the launcher or close its window. The background session monitor watches for LARP's startup pipeline queue to drain and menu input to unlock. Reopen the launcher to check the same session. **Ready to play** means the runtime reported that milestone. Choose **show** to switch to the game. A later scene can still require more pipelines. Forks that omit the readiness message can be checked in the game window.

**Storage** shows folder paths and logical file sizes for pipeline and shader caches, prepared images, DirectStorage data, title data and the selected runtime. Open a row to inspect it. **Clear caches** deletes recognized compiled shader and pipeline cache files, including the recorded pipeline lists. **Clear + warm up** then starts a fresh game session. Close all LARP games first. The confirmation shows the shared cache locations; resetting them can affect several titles and builds. The launcher leaves saves, game files, driver caches and other runtime data alone.

Windows shows one launcher window per sign-in session. Opening the launcher again focuses it. Keep **LarpSessionMonitor.exe** beside the launcher when extracting or updating. This helper monitors the game across launcher restarts.

### Optional NVIDIA setup

On an NVIDIA system, **settings → set up nvidia profile** downloads the checksum-pinned stable [NVIDIA Profile Inspector 3.0.2.1](https://github.com/Orbmu2k/nvidiaProfileInspector/releases/tag/v3.0.2.1) into Program Files (x86). Windows requests administrator approval. Inspector merges a **cnf** application profile for the game executable name and larp.exe with setting **0x001ABC0F = 0x80000000** (2 GiB shader heap). The launcher also sets Windows' high-performance preference for the two selected executable paths. These persistent preferences take effect on a subsequent game launch. Another executable with the same filename can match the NVIDIA profile. After installing a runtime in another folder, run setup again to apply the Windows path preference to that copy.

To undo your setup, review the **cnf** profile in Inspector and remove the setting or the dedicated profile. Reset the two applications to **Let Windows decide** in Windows Graphics settings.

### Presets and settings

| Home preset | Output resolution | Emulated console |
| --- | --- | --- |
| light | 1280 × 720 | Series S |
| balanced | 1920 × 1080 | Series X |
| quality | 2560 × 1440 | Series X |

Presets change resolution and console together. **Settings** also offers windowed, borderless or fullscreen output, automatic or explicit controller and keyboard/mouse input, and the game's saved resolution. **Advanced settings** lists 35 runtime overrides for frame rate, upscaling, frame generation, HDR, controller behavior, shader compilation, storage and other options. Leave a value blank for the runtime default. You can add a fork-specific `LARP_*` option on the last row. Availability depends on the selected build, hardware and game.

For options managed by the title, use **open title settings.ini** after its first launch. Settings and the selected game path are saved locally under `%LOCALAPPDATA%\LarpLauncher`. The game, saves and preferences stay on your machine.

### Keyboard, mouse and controller input

Open **settings → input bindings**. The top line checks all four Windows XInput slots and shows when a connected controller is sending button, trigger or stick input. If no slot appears, check whether Windows sees the controller or reports a device error. The runtime's automatic mode supports both keyboard and controller input.

Double-click a keyboard action, press a key, then choose **save bindings**. The editor starts from the controls file the selected runtime would load, preserves other ini entries, and writes the launcher's managed copy under `%LOCALAPPDATA%\LarpLauncher\controls.ini`. LARP reads it at the next launch. Enhanced builds supporting `LARP_CONTROLS_INI` are required.

Upstream LARP 1.0.10 hardcodes physical mouse buttons. For those controls, use **updates → install mouse-bindings runtime**. This optional build is based on upstream 1.0.10. In its bindings editor, choose a controller output for left click, right click, middle click, either side button, and each wheel direction. **none** disables that mouse control. Defaults match upstream. The optional runtime and its corresponding source are separate release assets.

### GitHub releases and ZIPs

- **Check github** lists releases from [gamingwithhomie/larp](https://github.com/gamingwithhomie/larp) for the selected channel. The launcher detects your GPU and suggests the NVIDIA stable or Radeon test channel. You can switch it yourself.
- **Install** downloads the selected release executable and checks its length and SHA-256 digest against GitHub's asset metadata. It reuses graphics runtime files from an installed package. On a fresh installation, the launcher offers to build the selected tag from source to obtain the runtime.
- **Import github** accepts a public GitHub repository URL (default branch), a branch or commit URL, a release tag, a GitHub source archive URL, or a release ZIP asset URL. Repository, branch, commit and tag URLs select **source**. Paste a release ZIP asset link to select the packaged runtime instead. Use a local ZIP for a private repository.
- **Import zip** accepts a package containing one `larp.exe`, or a Rust source tree with a root `Cargo.lock` and `apps/larp/Cargo.toml`. A complete binary ZIP has `D3D12\` and `shader-replace\` beside the executable. An executable-only package needs an existing compatible graphics runtime. A source build runs Cargo and compiles the shaders. For Agility SDK version 620, the launcher obtains Microsoft's pinned NuGet package and checks its SHA-256.
- Imports expect the LARP command line and runtime layout. Choose trusted sources. The launcher asks before running Cargo because dependency and project build scripts execute on your machine. A digest identifies the downloaded bytes; it does not establish the author's trustworthiness.
- Installations go into separate folders beside the launcher. Choose an earlier runtime from **installed release** to switch back. No game restart or upgrade takes place just because you checked GitHub.

### Share a crash report

After a matching session crashes, **crash details** shows the recorded reason and original evidence. **Settings → last crash** opens the latest available report with the title, time and PID. A log reporting a specific FSR4 output-size mismatch offers that resolution for the next launch. GPU device removal and unknown exceptions show what the runtime reported; an exception code alone cannot establish a root cause. For abnormal exits without a title crash report, the background monitor records the exit code and up to 18 recent stderr lines under `%LOCALAPPDATA%\LarpLauncher\reports`. **Show log** locates the file for review.

In **settings**, choose **share crash logs**, then choose where to save the ZIP. The launcher reads the most recent 1 MiB of each available per-title `crashes.log` under the effective `LARP_DATA_DIR` (normally `%LOCALAPPDATA%\larp\data`). It replaces matching Windows profile and selected game-directory paths, then opens File Explorer with the ZIP selected. Review its contents and attach it to the issue or message you choose. Exporting does not upload anything. If the runtime has not written a crash log there, the launcher tells you.

## Build the launcher

From a Windows checkout, run `build.cmd`. It uses the .NET Framework C# compiler and writes `dist\LarpLauncher.exe`. The launcher itself has no external NuGet dependencies. Rust and DXC are needed only for importing LARP **source**.

To report a launcher bug, use [launcher issues](https://github.com/ughhlarpers/larp-launcher/issues). For a runtime crash, include the selected LARP version and use that runtime's issue tracker.

### Importing saves

Close the game, then open **settings → import saves**. Choose a LARP `saves` folder from the same game, or its enclosing title folder. Extract zipped backups first. Check the source and destination before confirming. The launcher validates the manifests and numbered blobs before replacing your saves. It keeps the previous folder alongside the new one as `saves-backup-…`. To restore it, select that backup in the same dialog. Xbox cloud, WGS and saves from other platforms require conversion to LARP format.
