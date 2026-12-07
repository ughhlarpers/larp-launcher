# larp launcher

A Windows launcher for LARP. Use it to install a compatible runtime, launch your own game files, manage saves, prepare pipelines and inspect crashes. **You must supply the complete game folder yourself.** The launcher and runtime are separate downloads.

[Start here](#first-launch-on-windows) · [Upgrade](#upgrading-an-existing-installation) · [PowerShell](#script-only-setup) · [Troubleshooting](#when-something-goes-wrong) · [Screenshots](#screen-guide) · [Security review](SECURITY-REVIEW.txt)

![Launcher home with three editable presets and pipeline status](docs/screenshots/01-home.png)

## First launch on Windows

1. Open the [v0.5.0 release](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0). Under **Assets**, download **larp-launcher-windows.zip** for the graphical launcher. Use **Windows x64 with .NET Framework 4.8**.
2. Right-click the downloaded ZIP and choose **Extract All**. Pick a writable folder you intend to keep. Open that folder and double-click **LarpLauncher.exe**. Keep the files beside it.
3. Click **guided setup** underneath **play**, then **choose game folder**. Select the folder that directly contains your own `game_scarlett_master.exe` and its accompanying data.
4. Check **graphics card**, select **nvidia** or **amd** for the GPU you play on, and click **check setup**. Read the runtime name and destination. If the launcher flags incomplete game data, check the folder before continuing.
5. Click **finish setup** and wait for installation to finish. For a standard packaged runtime you can skip the optional tools. Use **← back** if needed to return home.
6. Click **preset 1** for a first run with recommended defaults. The three preset slots initially leave console, resolution and input choices to the runtime. **Play** uses the selections in Settings. The running-session row lets you bring the game back with **show**.
7. Save your progress and exit through the game. Use **end session** only if you need to force it closed. That can discard unsaved progress.

## Upgrading an existing installation

1. Save and exit the game. Wait for session logging to finish and close the launcher.
2. Back up your launcher folder and saves. In the old launcher, **storage** shows the active data and cache locations. Record any custom paths before moving anything.
3. Extract the new ZIP into a separate writable folder for an independent setup, or extract it over a backed-up launcher folder to retain its adjacent runtimes and portable profile. Extract the entire ZIP.
4. Open the new launcher and repeat **guided setup**. Check the selected runtime, game folder and storage locations before pressing **play**. Older versions can use a different default data location. If the expected save is missing, close the game and use **settings → tools → import saves** to select your backed-up LARP save folder.
5. For later runtime updates, open **updates**, choose a source and GPU channel, then **check releases → install**. Review the selected version in Settings. Launcher updates have a separate notice after play with a button to open the release page.

## Script-only setup

Download **larp-launcher-script.zip** from the same release and extract it. This is a readable PowerShell client for official stable Windows runtimes. It uses its own adjacent `runtimes` and `profile` folders. The GUI provides the preset editor, cache controls and crash review.

1. Open PowerShell in the extracted folder. You can read **Launch-Larp.ps1** in a text editor first.
2. Replace the example path with the folder containing your game. Run the following to install or locate the runtime.

```powershell
.\Launch-Larp.ps1 -GameFolder 'X:\Games\MyTitle' -Gpu nvidia
```

3. For Radeon use `-Gpu amd`. To launch when ready, repeat the same command with `-Play` at the end. To request a specific stable version, add a parameter such as `-Version 1.2.1`. The script checks GitHub even when reusing an installation. If your device policy blocks the script, use your administrator's approved installation process.

## Presets, input and performance

- **Left-click a preset to launch. Right-click to edit and save it.** Keyboard users can focus a slot and press Shift+F10. Give it a name, choose console, resolution, display mode and controls, then **save** or **save & launch**. For 1080p choose 1920×1080 in the slot. To return to recommended, reset the slot and save. A game's own previously saved options can still affect play.
- **Settings** selects the game, installed runtime and launch options. The tools page contains the advanced overrides, picture editor, input bindings, save tools and crash reports. Use the picture editor for the next launch or F10 for supported live changes. Remapped actions can still show controller glyphs when the title supplies those prompts.
- **Warm up** starts the actual game. **Show** brings it forward. The progress display uses the runtime's queue counts and ready signal when available. **Prepare pipelines** uses recordings produced on your machine with a compatible runtime. New scenes can still introduce shaders, textures and stutter. Some runtimes support different sets of features.
- **Storage** lists cache locations and sizes. **Clear + warm up** removes recognized cached work after confirmation and starts a fresh session. Several builds can share a cache. Session time includes loading and menus. FPS highs and lows are window-title samples, so short frame-time spikes can fall between readings.
- **Import saves** accepts compatible LARP saves while the game is closed and keeps a backup when replacing them. **Debug saves** are optional community checkpoints for testing. See [save credits and license](saves/CREDITS.md).
- **Optional tools and driver setup** offers Windows Package Manager actions for building from source and optional NVIDIA setup. Rustup, the Visual Studio C++ tools and the Windows SDK shader compiler are for source builds. Open the [build tools guide](docs/source-build-tools.html) for installation and checks. Applying the optional NVIDIA profile changes driver settings for matching executable names across installations. See the [profile and removal instructions](optional/nvidia/README.md).

## When something goes wrong

| What you see | What to do |
| --- | --- |
| Guided setup finds a legacy `game_dir` in the package's `options.ini` | Review **remove invalid game_dir option** and confirm. This removes the unsupported entry and keeps a backup beside the file. For a standalone upstream wrapper, configure its game path using the wrapper's documented method. |
| Graphics database missing or wrong size | Choose the complete game folder. Check `data/ttdb/graphics/ttdb_graphics.ttpf` against your own matching copy. Upstream documents 34,411,776 bytes for the affected build. A size match alone cannot verify contents. |
| A session closes | Open **crash details** or **last crash**. The report shows the runtime's evidence and offers a targeted action for recognized signatures. Use **share crash logs** to create a local ZIP. Review its contents before posting it. |
| Stable versions differ on NVIDIA and AMD | The launcher looks for a matching stable Windows package for the chosen GPU. Prereleases and Linux packages can have higher version numbers. |
| Defender quarantines a file | Leave it quarantined. Look under **Windows Security → Virus & threat protection → Protection history** for the file, detection name and action. Compare your download's SHA-256 with the release manifest. Share the release version, file basename, hash and detection name through the issue tracker, omitting personal paths. |
| You need the previous launcher | [v0.4.15](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.4.15) is the previous stable Windows option. Its Windows ZIP returned no threats in the scan documented for this release. Security products and definitions change over time. |

[Upstream troubleshooting](https://github.com/larpcity/larp/blob/v1.2.3/docs/troubleshooting-and-crashes.md) · [Runtime releases](https://github.com/larpcity/larp/releases) · [Launcher issues](https://github.com/ughhlarpers/larp-launcher/issues)

## Source, imports and verification

The release tag includes the WinForms source, build command, settings tables, assets and licenses. Run `build.cmd` in the Windows source checkout and look in `dist`. For the full portable layout, put the packaged documentation, optional profile and saves beside the executable. To audit a download, compare the following output with **SHA256SUMS.txt** on the release page.

```powershell
Get-FileHash .\larp-launcher-windows.zip -Algorithm SHA256
```

The GUI supports GitHub, Codeberg and compatible local ZIP imports. Review custom sources before importing. Building a runtime can execute third-party Cargo build scripts. The script-only download supports the official GitHub stable Windows packages. For the separate Linux preview see the [Linux preview release](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0-linux-preview.1).

Read the [security review](SECURITY-REVIEW.txt) for scan scope, optional privileged actions, limitations and the earlier Defender report. For the launcher source that matches this release, use the [v0.5.0 tag](https://github.com/ughhlarpers/larp-launcher/tree/v0.5.0).

## Screen guide

Full-window captures below use an example installation and sample session data. Select a group to open the screenshots.


<details><summary>home and presets</summary>

**home**

![home](docs/screenshots/01-home.png)

**edit preset**

![edit preset](docs/screenshots/02-edit-preset.png)

</details>

<details><summary>guided setup</summary>

**guided setup**

![guided setup](docs/screenshots/03-guided-setup.png)

**runtime review**

![runtime review](docs/screenshots/04-runtime-review.png)

**optional tools**

![optional tools](docs/screenshots/05-optional-tools.png)

</details>

<details><summary>settings and controls</summary>

**launch settings**

![launch settings](docs/screenshots/06-launch-settings.png)

**tools**

![tools](docs/screenshots/07-tools.png)

**advanced settings**

![advanced settings](docs/screenshots/08-advanced-settings.png)

**picture settings**

![picture settings](docs/screenshots/09-picture-settings.png)

**untested settings**

![untested settings](docs/screenshots/10-untested-settings.png)

**input bindings**

![input bindings](docs/screenshots/11-input-bindings.png)

**assign key**

![assign key](docs/screenshots/12-assign-key.png)

</details>

<details><summary>updates, storage and crashes</summary>

**runtime updates**

![runtime updates](docs/screenshots/13-runtime-updates.png)

**storage**

![storage](docs/screenshots/14-storage.png)

**crash details**

![crash details](docs/screenshots/15-crash-details.png)

</details>

<details><summary>pipeline and warm-up states</summary>

**pipeline progress**

![pipeline progress](docs/screenshots/16-pipeline-progress.png)

**warm up**

![warm up](docs/screenshots/17-warm-up.png)

**warm up ready**

![warm up ready](docs/screenshots/18-warm-up-ready.png)

</details>

<details><summary>setup checks</summary>

**before setup**

![before setup](docs/screenshots/19-before-setup.png)

**detected package issue**

![detected package issue](docs/screenshots/20-detected-package-issue.png)

</details>

