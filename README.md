# larp launcher

A small Windows launcher for LARP. Pick a game executable, choose a preset, and press **play**. The launcher manages local runtime builds and passes your settings to the selected build.

**Bring your own game files.** The download contains the launcher and this guide. You supply a compatible game executable and the rest of its game directory. LARP is a separate project. This launcher does not supply games, download game assets, or make an unsupported title compatible.

![The launcher home screen with play and three resolution presets](docs/launcher.png)

## Getting started

1. Download **larp-launcher-windows.zip** from [Releases](https://github.com/ughhlarpers/larp-launcher/releases), extract it to a writable folder, and open **LarpLauncher.exe**. Windows x64 with .NET Framework 4.8 is recommended.
2. Open **updates**. Import a complete LARP runtime ZIP, or paste a trusted LARP source repository into **github url** and select **import github**. A source build requires Rust with the MSVC toolchain, Visual Studio C++ build tools, and the Windows SDK with the x64 DXC shader compiler. For an existing installation, the launcher also recognizes version folders such as `1.0.8\larp.exe` beside itself.
3. In **settings**, browse to your own game executable and choose an installed release. Return to the home screen and select **play**.

While that game is running, a live session row shows the active build and process ID. Choose **show** to bring its game window forward. A background session is labeled **no window**. Choose **end session** and confirm to terminate the selected process, then press **play** to start the currently selected build. Ending a session can discard unsaved progress.

### Presets and settings

| Home preset | Output resolution | Emulated console |
| --- | --- | --- |
| light | 1280 × 720 | Series S |
| balanced | 1920 × 1080 | Series X |
| quality | 2560 × 1440 | Series X |

Presets change resolution and console together. **Settings** also offers windowed, borderless or fullscreen output, automatic or explicit controller and keyboard/mouse input, and the game's saved resolution. **Advanced settings** lists 35 runtime overrides for frame rate, upscaling, frame generation, HDR, controller behavior, shader compilation, storage and other options. Leave a value blank for the runtime default. You can add a fork-specific `LARP_*` option on the last row. Availability depends on the selected build, hardware and game.

For options managed by the title, use **open title settings.ini** after its first launch. Settings and the selected game path are saved locally under `%LOCALAPPDATA%\LarpLauncher`. The game, saves and preferences stay on your machine.

### GitHub releases and ZIPs

- **Check github** lists releases from [gamingwithhomie/larp](https://github.com/gamingwithhomie/larp) for the selected channel. The launcher detects your GPU and suggests the NVIDIA stable or Radeon test channel. You can switch it yourself.
- **Install** downloads the selected release executable and checks its length and SHA-256 digest against GitHub's asset metadata. It reuses graphics runtime files from an installed package. On a fresh installation, the launcher offers to build the selected tag from source to obtain the runtime.
- **Import github** accepts a public GitHub repository URL (default branch), a branch or commit URL, a release tag, a GitHub source archive URL, or a release ZIP asset URL. Repository, branch, commit and tag URLs select **source**. Paste a release ZIP asset link to select the packaged runtime instead. Use a local ZIP for a private repository.
- **Import zip** accepts a package containing one `larp.exe`, or a Rust source tree with a root `Cargo.lock` and `apps/larp/Cargo.toml`. A complete binary ZIP has `D3D12\` and `shader-replace\` beside the executable. An executable-only package needs an existing compatible graphics runtime. A source build runs Cargo and compiles the shaders. For Agility SDK version 620, the launcher obtains Microsoft's pinned NuGet package and checks its SHA-256.
- Imports expect the LARP command line and runtime layout. Choose trusted sources. The launcher asks before running Cargo because dependency and project build scripts execute on your machine. A digest identifies the downloaded bytes; it does not establish the author's trustworthiness.
- Installations go into separate folders beside the launcher. Choose an earlier runtime from **installed release** to switch back. No game restart or upgrade takes place just because you checked GitHub.

### Share a crash report

In **settings**, choose **share crash logs**, then choose where to save the ZIP. The launcher reads the most recent 1 MiB of each available per-title `crashes.log` under the effective `LARP_DATA_DIR` (normally `%LOCALAPPDATA%\larp\data`). It replaces matching Windows profile and selected game-directory paths, then opens File Explorer with the ZIP selected. Review its contents and attach it to the issue or message you choose. Exporting does not upload anything. If the runtime has not written a crash log there, the launcher tells you.

## Build the launcher

From a Windows checkout, run `build.cmd`. It uses the .NET Framework C# compiler and writes `dist\LarpLauncher.exe`. The launcher itself has no external NuGet dependencies. Rust and DXC are needed only for importing LARP **source**.

To report a launcher bug, use [launcher issues](https://github.com/ughhlarpers/larp-launcher/issues). For a runtime crash, include the selected LARP version and use that runtime's issue tracker.
