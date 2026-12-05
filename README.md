# larp launcher

A small launcher for LARP on Windows, with an experimental x86-64 Linux edition. Pick a game executable, choose a preset, and press **play**. The launcher manages local runtime builds and passes your settings to the selected build.

**Bring your own game files.** The download contains the launcher, this guide and optional saves for debugging. You supply a compatible game executable and the rest of its game directory. LARP is a separate project. This launcher does not supply games, download game assets, or make an unsupported title compatible.

![The launcher home screen with play and three resolution presets](docs/launcher.png)

## Linux preview

Download **larp-launcher-linux-x86_64.tar.gz**, extract it and run **./larp-launcher.py**. The Linux GUI uses Proton through umu-run and includes a prebuilt runtime. [Linux setup, features and storage locations](linux/README.md).

![Linux launcher with game selection, presets and pipeline preparation](docs/linux-launcher.png)

## Getting started on Windows

1. Download the [v0.4.0 Windows launcher ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.4.0/larp-launcher-windows.zip), extract it to a writable folder, and open **LarpLauncher.exe**. Windows x64 with .NET Framework 4.8 is recommended.
2. Open **updates**. Import a complete LARP runtime ZIP, or paste a trusted LARP source repository into **github url** and select **import github**. For source builds, install the tools below first. For an existing installation, the launcher also recognizes version folders such as `1.0.8\larp.exe` beside itself.
3. In **settings**, browse to your own game executable and choose an installed release. Return to the home screen and select **play**.

While that game is running, a live session row shows the active build and process ID. Choose **show** to bring its game window forward. A background session is labeled **no window**. Choose **end session** and confirm to terminate the selected process, then press **play** to start the currently selected build. Ending a session can discard unsaved progress.

### Importing a packaged Windows runtime

For a pack such as **Gimzzy-Larp.zip**, open **updates → import zip** and select the original archive. The launcher finds the single nested `bin/larp.exe` and installs everything beside it, including D3D12, DLSS, FSR and replacement shaders. A complete binary pack can be imported into a fresh launcher folder without installing source build tools.

Choose the imported ZIP by name under **settings → installed release**, select your own game executable, and press **play**. The launcher starts the imported runtime directly. The pack’s outer CMD menus, PowerShell startup scripts and top-level `options.ini` belong to its standalone launch flow. For the example pack’s 60 fps cap, set `LARP_FRAME_RATE` to `60` in **advanced settings**. Advanced overrides are shared across selected runtimes. Offline **prepare pipelines** requires a runtime that implements that command.

### Windows source build tools

If you want to play with the prebuilt runtime, open **updates → install prewarm + mouse runtime** and skip this guide. Follow the steps below when importing LARP source code on x64 Windows.

1. **Install the C++ tools.** Open the [Visual Studio 2022 Build Tools installer](https://aka.ms/vs/17/release/vs_buildtools.exe). If Build Tools 2022 is already installed, choose **Modify** in Visual Studio Installer. Select **Desktop development with C++**. In the installation details, include **MSVC v143 x64/x86 build tools** and a **Windows 10 or 11 SDK**, then apply the changes. MSVC supplies the compiler and linker used by the Windows build.

2. **Check the shader compiler.** In File Explorer, paste `%ProgramFiles(x86)%\Windows Kits\10\bin` into the address bar. Open a version-numbered folder, then **x64**, and look for **dxc.exe**. LARP uses it to compile replacement shaders. If it is missing, install the [Windows SDK](https://developer.microsoft.com/en-us/windows/downloads/windows-sdk/) and check again. LARP searches this SDK location directly.

3. **Install Rust.** Download and run **rustup-init.exe (x64)** from the [official Rust install page](https://rust-lang.org/tools/install/). For a new installation, accept the default stable MSVC toolchain. Rustup supplies the Rust compiler and Cargo builds the runtime.

4. **Verify the tools.** Open a new **x64 Native Tools Command Prompt for VS 2022** from the Start menu. Run `cl` and look for the Microsoft compiler banner for x64. Run `rustc -vV` and check for `host: x86_64-pc-windows-msvc`, then run `cargo --version` and check for a version number. If a tool is missing, revisit its install step and open a new prompt before checking again.

5. **Build your runtime.** Reopen the launcher so it picks up the new environment. In **updates**, choose **import zip** for a source ZIP, or enter the trusted repository URL and select **import github**. Review the build prompt and confirm. When the launcher reports **runtime ready**, select your own game executable in **settings** and press **play**.

**Why the setup is manual.** Microsoft Defender flagged the published v0.4.1 Windows ZIP. Its alert identified the archive as a whole. We could not confirm which component triggered it. We withdrew that download and restored the original v0.4.0 ZIP. Hosting this guide separately keeps that release verifiable against its published checksum and lets source builders install each tool directly from its publisher. Keep antivirus protection enabled.

For a separate window with these links, download and open the [build tools guide](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.4.0/source-build-tools.html).

### Which download do I need?

Download **larp-launcher-windows.zip** for the launcher. For optional mouse remapping, choose **updates → install prewarm + mouse runtime**. That button downloads the compiled runtime. The separate **mouse-bindings-source.zip** is for inspecting or building its code.

### Windows warnings and antivirus reports

The launcher is unsigned. Windows SmartScreen may display an unknown-publisher or reputation warning. To verify your download, run `Get-FileHash .\larp-launcher-windows.zip -Algorithm SHA256` in PowerShell and compare the result with the SHA-256 digest beside that asset on the GitHub release page. A match confirms you downloaded the same file that was published.

If antivirus names a threat or quarantines a file, leave it quarantined and report the detection name, product, affected filename, hash and release version in a GitHub issue. Keep protection enabled. Third-party runtimes and source builds contain their own executable code.

### Updating during play

Close the launcher window, extract the new release to a temporary folder, copy **LarpLauncher.exe** over your installed launcher, and reopen it. The running game continues. If the session monitor is in use, replace **LarpSessionMonitor.exe** after the game exits. The updates tab installs runtimes, which are selected for the next game launch.

### Prepare pipelines before starting the game

Choose **updates → install prewarm + mouse runtime**, then **prepare pipelines** on the home screen after closing the game. This uses your own recorded pipelines, shader containers and observed variants to create or reuse D3D12 cache entries on your GPU. Play once to collect recordings and repeat after exploring new areas. The command reports completed jobs, ready or reused pipelines, and skipped records. The cache is shared by builds using the same cache directory. Textures and world geometry still stream during play.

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

Open **settings → game settings** to edit the F10 picture options and untested settings. The editor shows saved values and launch overrides side by side. Launcher edits apply at the next game start. Use F10 for changes during play. Later F10 edits can overwrite pending file changes. Settings and the selected game path are saved locally under `%LOCALAPPDATA%\LarpLauncher`. The game, saves and preferences stay on your machine.

### Keyboard, mouse and controller input

Open **settings → input bindings**. The top line checks all four Windows XInput slots and shows when a connected controller is sending button, trigger or stick input. If no slot appears, check whether Windows sees the controller or reports a device error. The runtime's automatic mode supports both keyboard and controller input.

Double-click a keyboard action, press a key, then choose **save bindings**. The editor starts from the controls file the selected runtime would load, preserves other ini entries, and writes the launcher's managed copy under `%LOCALAPPDATA%\LarpLauncher\controls.ini`. LARP reads it at the next launch. Enhanced builds supporting `LARP_CONTROLS_INI` are required.

Upstream LARP 1.0.10 hardcodes physical mouse buttons. For those controls, use **updates → install prewarm + mouse runtime**. This optional build is based on upstream 1.0.10. In its bindings editor, choose a controller output for left click, right click, middle click, either side button, and each wheel direction. **none** disables that mouse control. Defaults match upstream. The optional runtime and its corresponding source are separate release assets.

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

## Screenshot gallery

The [home screen](docs/launcher.png) is pictured above. These screenshots use an example installation. Select an image to view it at full size.

| Screen | Preview |
| --- | --- |
| Settings — choose the game, display mode, input and runtime | ![Settings screen](docs/settings.png) |
| Updates — install a runtime from GitHub or a ZIP | ![Runtime updates and imports](docs/updates.png) |
| Game settings — picture options and launch overrides | ![Picture options with dropdowns](docs/picture.png) |
| Game settings — untested options | ![Untested settings tab](docs/untested.png) |
| Input bindings — controller status and keyboard actions | ![Controller status and keyboard mappings](docs/input.png) |
| Input bindings — mouse buttons and scroll wheel | ![Mouse bindings](docs/mouse.png) |
| Assign key — capture a replacement key | ![Assign key dialog](docs/assign-key.png) |
| Advanced settings — runtime environment overrides | ![Advanced settings editor](docs/advanced.png) |
| Storage — cache sizes and locations | ![Storage window](docs/storage.png) |
| Crash details — explanation and suggested resolution for an example crash | ![Example resolution mismatch](docs/crash.png) |

Save imports, crash-log exports and file browsing use standard Windows pickers. Warm-up and session controls appear on the home screen.

### Bundled saves for debugging

The Windows ZIP includes all 11 AmericasLauncher save archives for reproducing issues at different story milestones. Close the game and choose **settings → debug saves** to select one. The launcher validates the archive and backs up the current saves before applying it. Extract the entire launcher ZIP so the saves folder is beside the executable. See [collection credits](saves/CREDITS.md).
