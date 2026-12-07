# larp launcher

A Windows launcher for LARP. Use it to install a compatible runtime, launch your own game files, manage saves, prepare pipelines and inspect crashes. **You must supply the complete game folder yourself.** The launcher and runtime are separate downloads.

[Start here](#first-launch-on-windows) · [Upgrade](#upgrading-an-existing-installation) · [PowerShell](#script-only-setup) · [Troubleshooting](#when-something-goes-wrong) · [Screenshots](#screen-guide) · [Security review](SECURITY-REVIEW.txt)

![Launcher home with three editable presets and pipeline status](docs/screenshots/01-home.png)

## Why use this launcher?

Keep one preset for your working build and use another to try a fork. Each tile shows the build it will launch. Give the test build its own shader cache, then compare playtime and sampled FPS on your own PC. All three presets can share your progress. If you try a bundled checkpoint, one button returns you to the saves you had before testing.

| I want to… | Open |
| --- | --- |
| Get playing for the first time | **guided setup** |
| Try a fork without rebuilding my working cache | **builds**, then **settings → launch → separate cache for this build** |
| Give a build its own home-screen button | Right-click a preset, name it, select the build and save |
| Back up progress or return from a debug checkpoint | **settings → tools** |
| See warm-up progress or compare builds | **show stats and warm-up** |
| Enable or update the optional Menyoo menu | [Settings → Launch](#play-with-menyoo-dx12-on-windows) |

## First launch on Windows

1. Open the [v0.5.6 release](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.6). Under **Assets**, download **larp-launcher-windows.zip** for the graphical launcher. Use **Windows x64 with .NET Framework 4.8**.
2. Right-click the downloaded ZIP and choose **Extract All**. Pick a writable folder you intend to keep. Open that folder and double-click **LarpLauncher.exe**. Keep the files beside it.
3. Click **set up game** (or **guided setup** on a configured installation), then **choose game folder**. Select the folder that directly contains your own `game_scarlett_master.exe` and its accompanying data.
4. Check **graphics card**, select **nvidia** or **amd** for the GPU you play on, and click **check setup**. Read the runtime name and destination. If the launcher flags incomplete game data, check the folder before continuing.
5. Click **finish setup** and wait for installation to finish. For a standard packaged runtime you can skip the optional tools. Use **← back** if needed to return home.
6. Click **preset 1** for a first run with recommended defaults. The three preset slots initially leave console, resolution and input choices to the runtime. **Play** uses the selections in Settings. The running-session row lets you bring the game back with **return to game**.
7. Save in the game and wait for saving to finish. Return to the launcher (Alt+Tab on Windows) and click **close game**. Confirm once to ask the game to exit normally. If it stays open, choose **No** to keep waiting or **Yes** to force it closed. Forcing it can discard unsaved progress.

## Upgrading an existing installation

For quick access, open **settings → tools → create desktop shortcut**. The shortcut points to the extracted launcher. If you move the launcher later, remove the old shortcut and create one from its new location.

1. Save and exit the game. Wait for session logging to finish and close the launcher.
2. Back up your launcher folder and saves. In the old launcher, **storage** shows the active data and cache locations. Record any custom paths before moving anything.
3. Extract the new ZIP into a separate writable folder for an independent setup, or extract it over a backed-up launcher folder to retain its adjacent runtimes and portable profile. Extract the entire ZIP.
4. Open the new launcher and repeat **guided setup**. Check the selected runtime, game folder and storage locations before pressing **play**. Older versions can use a different default data location. If the expected save is missing, close the game and use **settings → tools → import saves** to select your backed-up LARP save folder.
5. For later runtime updates, open **builds**, choose a source and GPU channel, then **check releases → install**. Review the selected version in Settings. Launcher updates have a separate notice after play with a button to open the release page.

## Community Windows builds in the GUI

**Save your own GitHub source.** Open **builds → import & sources**, paste a public GitHub repository or release-page URL into **source url**, and click **save source**. The launcher saves the repository in your local profile and lists ZIP assets from its stable releases with published SHA-256 digests. Choose the Windows runtime ZIP by filename, review **release notes**, then click **install build**. For future updates select that repository in **release source** and click **check releases**. Choosing an asset is manual because a fork may publish separate Windows, Linux, debug and source ZIPs under the same tag. **Remove source** removes the dropdown entry and keeps installed builds.

**Already have a ZIP?** Choose **builds → import & sources → import zip**. A binary package can have a nested folder such as `d/bin/`. The importer looks for one `larp.exe`, checks its Windows x64 executable header, and validates the Direct3D core and replacement shaders. For a first install use a complete package. A compatible LARP Cargo workspace follows the separate source-build flow with confirmation. Ambiguous packages with several files named `larp.exe` should be split before import. Imported binary builds start directly through the launcher. Wrapper-specific scripts, environment presets, cache migrations and optional driver tools require their own setup if needed. Package checks verify layout and integrity; gameplay compatibility depends on the fork.

Open **builds → download a build → release source → GitHub · RicerBoy / DropItLikeItsHot → check releases**. Choose a version, read **release notes**, then click **install build**. You can also paste the repository, releases page or a version link into **source url** and select **import url**. A version link selects that exact release for review. The fork publishes one Windows runtime ZIP. The launcher verifies its size and GitHub SHA-256 and installs it separately, for example as `1.2.3-dilih`. You can select that build in Settings or pin it to a preset. Guided setup and the standalone script continue to use official LARP releases. [Community release notes](https://github.com/RicerBoy/DropItLikeItsHot/releases/tag/v1.2.3)

### Radeon community fork (iceboerg00)

Choose **builds → download a build → iceboerg00/larp-amd**, then install a Windows package. The launcher verifies its size and GitHub SHA-256 and keeps the entire version in a separate folder. Use **settings → launch** to select it, or right-click a preset to pin that version. Automatic updates follow this fork only when its source and build are both selected. The official AMD test channel is a separate source.

**AMD tools** beside the installed build opens its per-build option editor. Version 4.6 exposes 28 runtime options with validation, including shader wave width, heap workarounds, texture streaming budget, compile threads, pipeline waits, HUD-free frame generation, Anti-Lag 2, audio gain and key prompts. Read the package’s comments by selecting a row. Changes apply on the next managed Play or warm-up. Intel XeSS is optional: **install Intel XeSS** verifies Intel’s pinned SDK and installs its frame-generation libraries and license for this build.

**Open full AMD control panel** runs the panel shipped by the fork. Its Start, Graphics, Controls and Problems pages provide hardware recommendations, dependent frame-generation choices, Darner key bindings, reset-to-default troubleshooting, settings ZIP import/export with backup, and diagnostic log export. The upstream **Start game** uses its package-local data, cache and logs; the main launcher’s **Play** uses the launcher’s shared saves, selected cache and session monitoring. Managed Play reads the fork’s `options.ini` and starts beside its `bindings.ini`. Settings written by the panel to its own `data` folder apply to package-local sessions. For routine play, use one launch method consistently.

The package supplies its own Radeon shader and driver fixes. Availability and results depend on the installed version and hardware. [Fork and release notes](https://github.com/iceboerg00/larp-amd/releases)

## Script-only setup

Download **larp-launcher-script.zip** from the same release and extract it. This is a readable PowerShell client for official Windows runtimes. It uses its own adjacent `runtimes` and `profile` folders. The GUI provides the preset editor, cache controls and crash review.

1. Open PowerShell in the extracted folder. You can read **Launch-Larp.ps1** in a text editor first.
2. Replace the example path with the folder containing your game. Run the following to install or locate the runtime.

```powershell
.\Launch-Larp.ps1 -GameFolder 'X:\Games\MyTitle' -Gpu nvidia
```

3. For stable Radeon builds use `-Gpu amd`. To explicitly choose a Radeon test build, use `-AmdTest`. To launch when ready, repeat the same command with `-Play` at the end. To request a specific stable version, add a parameter such as `-Version 1.2.1`. The script checks GitHub even when reusing an installation. If your device policy blocks the script, use your administrator's approved installation process.

## Earlier changes in 0.5.3

- For ultrawide, open **settings → launch → resolution**, choose **3440x1440**, and select **fullscreen** or **borderless**. Choose **custom size…** to enter another width and height. Each preset also has these choices. To use the saved game resolution, choose **Game setting** in Launch and set **3440x1440** in **game settings → picture**. Actual output depends on the runtime and title. [Upstream ultrawide support](https://github.com/larpcity/larp/pull/182)

  ![3440×1440 gameplay showing a player at the docks, with the minimap at the lower left and wanted stars at the upper right](https://github.com/user-attachments/assets/fc9f9f0d-67e2-4749-8acd-5cc76cc49c98)

  Screenshot by **rojoross**, playing in fullscreen with Launcher 0.5.3 and LarpCity 1.2.4. [See all six screenshots and their test notes in issue #2](https://github.com/ughhlarpers/larp-launcher/issues/2#issuecomment-7496241435).

- Each preset can pin a different installed runtime. Right-click a tile, choose its build and save. An **auto** tile follows the launcher. FPS sampling now recognizes LarpCity versioned titles and DILIH titles.
- In **builds**, choose **Windows test (AMD)** to see verified AMD preview ZIPs. Stable channels remain available. Before first launch of LarpCity 1.2.4, the launcher explains its shader rebuild and separate-cache option.
- Italian is available in game settings. On supported LarpCity builds, select a movement row in **input bindings** and choose **add alternate key**. **Assign key** replaces the binding.
- After you save and choose **close game**, the launcher checks that the process has exited before showing **game closed**, including after a confirmed force close.

## Presets, input and performance

**Try a fork with its own cache.** In **settings → launch**, select the installed build and check **separate cache for this build**. The next play or warm-up uses `profile/build-caches/<build>`. A preset pinned to that build uses the same preference. Pipeline preparation and storage actions use the selected build's cache. Existing installations default to the shared cache. Switching modes keeps both caches on disk, and a new separate cache starts cold. Save data continues to use the configured game-data folder. External package launch scripts can choose their own paths.

**Compare your builds.** Choose **show stats and warm-up** on the home screen to see the highest average sampled FPS and the longest completed session. The launcher counts regular Play and preset launches. It samples the runtime's window title once per second and requires at least 60 FPS readings for each of two builds before ranking them. Scenes, settings, loading screens and menus affect the results. Earlier sessions without a recorded build still contribute to lifetime playtime.

- **Left-click a preset to launch. Right-click to edit and save it.** Keyboard users can focus a slot and press Shift+F10. Its name appears on the tile above a short settings summary. Hover for the full summary. Leave **build for this preset** on **follow launcher**, or select an installed build for this slot. If that build is removed, edit the preset to choose another. Choose console, resolution, display mode and controls, then **save** or **save & launch**. For 1080p choose 1920×1080 in the slot. To return to recommended, reset the slot and save. A game's own previously saved options can still affect play.
- **Settings** selects the game, installed runtime and launch options. The tools page contains the advanced overrides, picture editor, input bindings, save tools and crash reports. Use the picture editor for the next launch or F10 for supported live changes. For keyboard icons on larpcity 1.2.3, open **advanced settings**, set **LARP_PROMPTS** to **keys**, save, then restart. The runtime draws supported icons at startup. Animated prompts keep their original artwork, and some bindings have no displayable key label. Other forks can behave differently. [Runtime prompt implementation](https://github.com/larpcity/larp/blob/v1.2.3/crates/larp-game/src/prompts.rs)
- **Warm up** starts the actual game. **Show** brings it forward. The progress display uses the runtime's queue counts and ready signal when available. **Prepare pipelines** uses recordings produced on your machine with a compatible runtime. New scenes can still introduce shaders, textures and stutter. Some runtimes support different sets of features.
- **Storage** lists cache locations and sizes. **Clear + warm up** removes recognized cached work after confirmation and starts a fresh session. Several builds can share a cache. Session time includes loading and menus. FPS highs and lows are window-title samples, so short frame-time spikes can fall between readings.
- **Import saves** accepts compatible LARP saves while the game is closed and keeps a backup when replacing them. **Debug saves** are optional community checkpoints for testing. See [save credits and license](saves/CREDITS.md).
- **Optional tools and driver setup** offers Windows Package Manager actions for building from source and optional NVIDIA setup. Rustup, the Visual Studio C++ tools and the Windows SDK shader compiler are for source builds. Open the [build tools guide](docs/source-build-tools.html) for installation and checks. Applying the optional NVIDIA profile changes driver settings for matching executable names across installations. See the [profile and removal instructions](optional/nvidia/README.md).

## Back up, restore, or try a checkpoint

Save and close the game, then open **settings → tools**. Choose **export saves** to save a ZIP backup of your current progress. To restore it, select **import saves → choose backup zip**. For a bundled checkpoint, open **debug saves**, click its name, and confirm. To return to your own progress, choose **restore previous saves** and confirm. You can try several checkpoints and reopen the launcher. It remembers the progress you had before the first checkpoint and backs up the current checkpoint when restoring. For backups made before this feature, use **import saves**. When replacing existing saves, the launcher keeps the previous folder beside the active saves. All presets sharing this game-data location see the imported progress.

## When something goes wrong

| What you see | What to do |
| --- | --- |
| Guided setup finds a legacy `game_dir` in the package's `options.ini` | Review **remove invalid game_dir option** and confirm. This removes the unsupported entry and keeps a backup beside the file. For a standalone upstream wrapper, configure its game path using the wrapper's documented method. |
| Graphics database missing or wrong size | Choose the complete game folder. Check `data/ttdb/graphics/ttdb_graphics.ttpf` against your own matching copy. Upstream documents 34,411,776 bytes for the affected build. A size match alone cannot verify contents. |
| A session closes | Open **crash details** or **last crash**. The report shows the runtime's evidence and offers a targeted action for recognized signatures. Use **share crash logs** to create a local ZIP. Review its contents before posting it. |
| Stable versions differ on NVIDIA and AMD | The launcher looks for a matching stable Windows package for the chosen GPU. Prereleases and Linux packages can have higher version numbers. |
| Defender quarantines a file | Leave it quarantined. Look under **Windows Security → Virus & threat protection → Protection history** for the file, detection name and action. Compare your download's SHA-256 with the release manifest. Share the release version, file basename, hash and detection name through the issue tracker, omitting personal paths. |
| You need the previous stable launcher | [v0.5.0 downloads and scan records](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0). |

[Upstream troubleshooting](https://github.com/larpcity/larp/blob/v1.2.3/docs/troubleshooting-and-crashes.md) · [Runtime releases](https://github.com/larpcity/larp/releases) · [Launcher issues](https://github.com/ughhlarpers/larp-launcher/issues)

## Source, imports and verification

The release tag includes the WinForms source, build command, settings tables, assets and licenses. Run `build.cmd` in the Windows source checkout and look in `dist`. For the full portable layout, put the packaged documentation, optional profile and saves beside the executable. To audit a download, compare the following output with **SHA256SUMS.txt** on the release page.

```powershell
Get-FileHash .\larp-launcher-windows.zip -Algorithm SHA256
```

The GUI supports GitHub, Codeberg and compatible local ZIP imports. Review custom sources before importing. Building a runtime can execute third-party Cargo build scripts. The script-only download supports the official GitHub stable Windows packages. For the separate Linux preview see the [Linux preview release](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0-linux-preview.1).

The 0.5.1 Windows ZIP was withdrawn after Defender detected Trojan:Script/Wacatac.B!ml. The triggering component remains unknown. Each release has its own scan report. Read the [security review](SECURITY-REVIEW.txt) for scan scope, optional privileged actions, limitations and the earlier Defender report. For the launcher source that matches this release, use the [v0.5.6 tag](https://github.com/ughhlarpers/larp-launcher/tree/v0.5.6).

## Play with Menyoo DX12 on Windows

Open **Settings → Launch**, choose an installed build, and click **install Menyoo**. After installation, tick **play with Menyoo** and launch normally. Press **F7** in game to open the menu. Clear the checkbox to use the original runtime on the next launch. Each build remembers its own choice, including when a preset selects it.

**Check Menyoo update** checks the upstream stable Windows x64 release. Close the game before installing an update. The launcher verifies the ZIP size and SHA-256 and builds a separate runtime copy under `profile/menyoo`. Each installed mod version uses additional disk space. Updates carry forward custom Menyoo files. If Windows denies the final folder move, the launcher copies and verifies each file automatically. If the copy fails, close the game and retry the install or update. Warm-up and pipeline preparation use the ordinary runtime. The existing-package launch button follows the package’s own settings.

![Launch settings with Menyoo enabled for the selected build](docs/screenshots/24-menyoo-enabled.png)

## Screen guide

Full-window captures below use an example installation and sample session data. Select a group to open the screenshots.


<details><summary>home and presets</summary>

**home**

![home](docs/screenshots/01-home.png)

**edit preset**

![edit preset](docs/screenshots/02-edit-preset.png)

**custom resolution**

![Custom width and height](docs/screenshots/23-custom-resolution.png)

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

![import builds and save a source](docs/screenshots/imports.png)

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


![Bundled checkpoints](docs/screenshots/21-debug-saves.png)

![Save import options](docs/screenshots/22-import-saves.png)
