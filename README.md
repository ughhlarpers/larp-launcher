# larp launcher

A small Windows launcher for LARP. Pick a game executable, choose a preset, and press **play**. The launcher manages local runtime builds and passes your settings to the selected build.

**Bring your own game files.** The download contains the launcher, this guide and optional saves for debugging. You supply a compatible game executable and the rest of its game directory. LARP is a separate project. This launcher does not supply games, download game assets, or make an unsupported title compatible.

![The launcher home screen with play and three resolution presets](docs/launcher.png)

## Getting started

1. Download **larp-launcher-windows.zip** from [Releases](https://github.com/ughhlarpers/larp-launcher/releases), extract it to a writable folder, and open **LarpLauncher.exe**. Windows x64 with .NET Framework 4.8 is recommended.
2. Open **updates**. Choose **GitHub** or **Codeberg** under **release source**, select your GPU channel, then choose **check releases** and **install**. You can also import a local ZIP or paste a trusted GitHub or Codeberg repository, branch, tag, commit, or release ZIP into **source url** and select **import url**. A repository link imports source. For the prebuilt runtime, use the release selector. A source build requires Rust with the MSVC toolchain, Visual Studio C++ build tools, and the Windows SDK with the x64 DXC shader compiler. For an existing installation, the launcher also recognizes version folders such as `1.0.8\larp.exe` beside itself.
3. In **settings**, browse to your own game executable and choose an installed release. Return to the home screen and select **play**.

While that game is running, a live session row shows the active build and process ID. Choose **show** to bring its game window forward. A background session is labeled **no window**. Choose **end session** and confirm to terminate the selected process, then press **play** to start the currently selected build. Ending a session can discard unsaved progress.

For source builds, follow the [Windows build tools installation guide](docs/source-build-tools.html).

### Build or update from a Fluxer source ZIP

In **updates → source url**, paste the complete Fluxer attachment link, including the text after the question mark. Choose **import url** and review the source-build prompt. Install the [Windows source build tools](docs/source-build-tools.html) first. The launcher builds the runtime, stages the graphics runtime and replacement shaders, then selects the finished build. You still supply your own game files.

Each Fluxer attachment represents one upload. Paste the new link to update when another archive is posted. Identical archive bytes reuse the installed build. Changed bytes install to a separate folder so you can switch back under **settings → installed release**. If the link expires, copy a fresh one or use **import zip** with your downloaded file.

### Play an existing Series X package

Place LarpLauncher.exe beside the working series-x.cmd and open the launcher. Choose **play existing series x** on the home screen. This opens that command file in its package folder, so its own script chooses the game from game-dir.txt and uses the same options.ini, graphics libraries, saves, cache, and logs as a double-click. The package writes logs/play.log. Close its command window after the game exits. The regular **play** and **warm up** buttons use your selected launcher runtime and presets.

### Which download do I need?

Download **larp-launcher-windows.zip** for the launcher. For optional mouse remapping, choose **updates → install prewarm + mouse runtime**. That button downloads the compiled runtime. The separate **mouse-bindings-source.zip** is for inspecting or building its code.

### Windows warnings and antivirus reports

Defender quarantined the previous Windows launcher as `Trojan:Script/Wacatac.H!ml` on a test PC. Version 0.4.13 removes automatic NVIDIA setup and its embedded administrator PowerShell script. The detection record did not identify which feature triggered it.

The launcher is unsigned. Windows SmartScreen may display an unknown-publisher or reputation warning. To verify your download, run `Get-FileHash .\larp-launcher-windows.zip -Algorithm SHA256` in PowerShell and compare the result with the SHA-256 digest beside that asset on the GitHub release page. A match confirms you downloaded the same file that was published.

If antivirus names a threat or quarantines a file, leave it quarantined and report the detection name, product, affected filename, hash and release version in a GitHub issue. Keep protection enabled. Third-party runtimes and source builds contain their own executable code.

### Automatic runtime updates

With **settings → automatically update runtime** enabled, Play uses the newest installed numbered release for your GPU channel. When opened with an installed runtime and no game running, the launcher also checks the selected release source and installs a newer verified package. Choosing an installed release manually pins it. Importing custom source selects that build for play. **Prepare pipelines** can use a separately installed offline warm-up build.

### Updating after play

When a newer stable launcher is available, **view release** opens the latest official GitHub release in your browser. The notice appears while idle and is hidden during gameplay. If you close the launcher window during a monitored game, it reopens after play when there is an update to show. Updating the launcher executable is manual.

Exit the game and close the launcher window before replacing LarpLauncher.exe. If you already closed the window during play, the launcher exits automatically after it finishes saving the session log.

### Prepare pipelines before starting the game

Choose **updates → install prewarm + mouse runtime**, then **prepare pipelines** on the home screen after closing the game. This uses your own recorded pipelines, shader containers and observed variants to create or reuse D3D12 cache entries on your GPU. Play once to collect recordings and repeat after exploring new areas. The command reports completed jobs, ready or reused pipelines, and skipped records. The cache is shared by builds using the same cache directory. Textures and world geometry still stream during play.

### Warm up ahead of time

Choose **warm up** to start the actual game with the selected settings. You can leave the launcher or close its window. The launcher watches for LARP's startup pipeline queue to drain and menu input to unlock. Reopen the launcher to check the same session. **Ready to play** means the runtime reported that milestone. Choose **show** to switch to the game. A later scene can still require more pipelines. Forks that omit the readiness message can be checked in the game window.

**Storage** shows folder paths and logical file sizes for pipeline and shader caches, prepared images, DirectStorage data, title data and the selected runtime. Open a row to inspect it. **Clear caches** deletes recognized compiled shader and pipeline cache files, including the recorded pipeline lists. **Clear + warm up** then starts a fresh game session. Close all LARP games first. The confirmation shows the shared cache locations; resetting them can affect several titles and builds. The launcher leaves saves, game files, driver caches and other runtime data alone.

Opening the launcher again shows the existing session. Closing its window during play keeps that same process running in the background to track warm-up readiness and record crashes.

### Optional NVIDIA setup

On NVIDIA systems, **settings → nvidia setup guide** links to the separate [optional NVIDIA profile ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.4.15/nvidia-profile.zip) for runtimes that call for cnf. Extract it and follow the included import and removal guide. Download [NVIDIA Profile Inspector from its official releases page](https://github.com/Orbmu2k/nvidiaProfileInspector/releases). Changes you apply in Inspector persist across launches and apply to matching executable names. Windows graphics preferences apply to the executable paths you select.

To undo your setup, review the **cnf** profile in Inspector and remove the setting or the dedicated profile. Reset the two applications to **Let Windows decide** in Windows Graphics settings.

### Presets and settings

| Home preset | Output resolution | Emulated console |
| --- | --- | --- |
| light | 1280 × 720 | Series S |
| balanced | native 1920 × 1080 (game setting) | Series S |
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

After a matching session crashes, **crash details** shows the recorded reason and original evidence. **Settings → last crash** opens the latest available report with the title, time and PID. For a startup breakpoint at `larp-image-…dll+0x247af2d`, choose **reset both resolution settings**. This sets the launcher to **Game setting**, clears its resolution override, and removes the saved output resolution for the affected title. Press **play** to retry using the console default. A log reporting a specific FSR4 output-size mismatch offers that resolution for the next launch. GPU device removal and unknown exceptions show what the runtime reported; an exception code alone cannot establish a root cause. For abnormal exits without a title crash report, the launcher records the exit code and up to 18 recent stderr lines under `%LOCALAPPDATA%\LarpLauncher\reports`. **Show log** locates the file for review.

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
