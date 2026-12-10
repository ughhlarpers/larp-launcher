# LARP Launcher

**Windows 0.7.2** · [Downloads](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.7.2) · [Release scan record](docs/SCAN-RESULTS-0.7.2.txt)

**Try the Windows 0.8.0 release candidate.** The redesigned launcher adds a three-step setup, automatic NVIDIA Profile Inspector discovery and opt-in Discord activity. To try it alongside 0.7.2, put the executable in a fresh writable folder or replace the executable in a **copy** of your portable installation. [Prerelease download](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.8.0-rc.1) · [Setup and upgrade guide](docs/black-glass-preview.md)

A Windows launcher for LARP. Use it to install a compatible runtime, launch your own game files, manage saves, prepare pipelines and inspect crashes. **You must supply the complete game folder yourself.** The launcher and runtime are separate downloads.

**LarpCity moved its releases.** LarpCity now publishes on its own server. The development launcher and script use the new source. The 0.7.2 downloads above still use the old feed. If you’re playing on a working installation, the host move alone requires no change to your files. [Official announcement](https://larpcity.xyz/) · [Current runtime releases](https://git.larpcity.xyz/larpcity/larp/releases)

[Start here](#first-launch-on-windows) · [Upgrade](#upgrading-an-existing-installation) · [PowerShell](#script-only-setup) · [Troubleshooting](#when-something-goes-wrong) · [Screenshots](#screen-guide) · [Security review](SECURITY-REVIEW.txt)

![Home with three editable presets and the last-used play configuration](docs/release-gallery/02-play.png)

## Players, mods and mouse controls

- **Settings → Players.** The original player uses your existing save location. Add a named player to start with a separate save and game-settings folder. Choose a picture, switch back to your original player, or archive and restore a player. **Settings → Saves** shows whose progress you are editing. Shader caches and installed builds remain shared according to your build preferences. The external Series X package script manages its own data and is available with the original player.
- **Preset mods.** Pair one trainer menu with optional add-ons. Download them from the preset editor or browse them individually under **Builds → Installed → Mod library**. [Step-by-step guide](#mix-a-trainer-menu-and-add-ons)
- **Settings → Mouse.** Optionally keep the pointer inside a focused game window after clicking. Choose shortcuts for cursor visibility and the normal close-game confirmation. The launcher releases the pointer and shortcuts when the game loses focus. These controls start off. The play session must be started by this launcher.
- New player and mouse control labels follow the Windows display language for English, German, Spanish, French, Italian, Polish, Portuguese, Russian and Turkish. The rest of the launcher retains its existing language.

We checked Windows installation and preset startup for all four listed builds. Each preset opened its selected runtime. Full gameplay and Radeon hardware testing are still pending.

## Why use this launcher?

Keep one preset for your working build and use another to try a fork. Each tile shows the build it will launch. Give the test build its own shader cache, then compare playtime and sampled FPS on your own PC. All three presets can share your progress. If you try a debug checkpoint, one button returns you to the saves you had before testing.

| I want to… | Open |
| --- | --- |
| Get playing for the first time | **guided setup** |
| Try a fork without rebuilding my working cache | **builds → installed → separate cache for this build** |
| Give a build its own home-screen button | Right-click a preset, name it, select the build and save |
| Back up progress or return from a debug checkpoint | **settings → saves** |
| See warm-up progress or compare builds | **show stats and warm-up** |
| Install or update Menyoo or Kerosene | [Builds → Installed](#mix-a-trainer-menu-and-add-ons) |

## First launch on Windows

1. Open the [0.7.2 release](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.7.2), review the scan details and download **LarpLauncher.exe**. Place it in a writable folder you intend to keep. Use Windows x64 with .NET Framework 4.8.
2. Open **LarpLauncher.exe** from that folder. Version **0.6.0** packages the interface, fonts and artwork inside a single executable. Its checkpoints download individually.
3. Click **set up game** (or **guided setup** on a configured installation), then **choose game folder**. Select the folder that directly contains your own `game_scarlett_master.exe` and its accompanying data.
4. Check **graphics card**, select **nvidia** or **amd** for the GPU you play on, and click **check setup**. Read the runtime name and destination. If the launcher flags incomplete game data, check the folder before continuing.
5. Click **finish setup** and wait for installation to finish. For a standard packaged runtime you can skip the optional tools. Use **← back** if needed to return home.
6. Click **preset 1** for a first run with recommended defaults. The three preset slots initially leave console, resolution and input choices to the runtime. After a successful launch, **Play** repeats the last launch configuration. The running-session row lets you bring the game back with **return to game**.
7. Save in the game and wait for saving to finish. Return to the launcher (Alt+Tab on Windows) and click **close game**. Confirm once to ask the game to exit normally. If it stays open, choose **No** to keep waiting or **Yes** to force it closed. Forcing it can discard unsaved progress.

## Upgrading an existing installation

### Keep your current Windows setup

1. Save in-game, close the game, then close LARP Launcher.
2. Open the folder containing the **LarpLauncher.exe you already use**. If you launch from a desktop shortcut, right-click it and choose **Open file location**.
3. Rename the old executable to **LarpLauncher-backup.exe**. Copy the new **LarpLauncher.exe** into that same folder. If the release comes as a ZIP, open it and copy just the launcher executable.
4. Open **LarpLauncher.exe**. Your existing shortcut also works when the folder and executable name stay the same. Check your three presets on Home, your runtimes under **Builds → Installed**, and your save location under **Storage**. A configured portable installation can skip guided setup.

Keep the existing **profile** and runtime folders in place. Replacing the executable preserves your presets, custom paths and installed mods. The game files and shader cache can stay where they are. To go back to the old launcher, close the new one and open **LarpLauncher-backup.exe**. If an update opens with **set up game** and empty presets, check whether you launched a copy inside Downloads before changing any settings.

## Project-listed Windows builds

Open **Builds → Download a build**. Choose a publisher to see what its build is for. A download’s byte count and SHA-256 identify exactly which package you received. LarpCity publishes checksums in its release records. GitHub supplies digests for supported assets from other publishers. For Defender results on the LarpCity Windows packages, see the [v1.3.0 runtime scan](docs/SCAN-RESULTS-larpcity-v1.3.0.txt).

| Build | Why choose it? |
| --- | --- |
| [LarpCity 1.3.0](https://git.larpcity.xyz/larpcity/larp/releases/tag/v1.3.0) | A starting point for NVIDIA and AMD. Its scoped shader cache lets compatible updates reuse shaders that have not changed. |
| [DILIH 1.2.4.2](https://github.com/RicerBoy/DropItLikeItsHot/releases/tag/v1.2.4.2) | Addresses DualSense controllers connected after startup, keyboard and mouse issues, and Skodar frame-generation selection on supported RTX 20/30 configurations. |
| [larp-amd 4.6.1](https://github.com/iceboerg00/larp-amd/releases/tag/amd-4.6.1) | A Radeon-focused choice for FSR frame-generation flicker, certain page-fault crashes, or ultrawide on Series S. Upstream says its Windows cache carries over from 4.6. |
| [DelusionFix 1.7.2](https://github.com/DelusionalWizard/DelusionFix/releases/tag/v1.7.2) | Targets unnecessary texture trimming and low-memory notices on 8 GB cards. The standard ZIP uses game defaults. For the 8 GB configuration, set Series S and 1920×1080 in a launcher preset; managed Play does not run the upstream wrapper. |

## Community Windows builds in the GUI

**Save a fork.** Open **builds → import & sources**, paste its public HTTPS repository URL into **source url** and click **save source**. The development build accepts GitHub, Codeberg, LarpCity’s official host and git.gtahub.st. On 0.7.2, use a GitHub source or a compatible local ZIP.

Choose the saved publisher under **release source**, then **check releases**. Pick the Windows ZIP for your GPU, read **release notes** and click **install build**. Prefer a **FULL** package for a first installation. A single release can also contain Linux, update-only and source archives. For future updates, select the same publisher. **Remove source** removes its dropdown entry and keeps installed builds.

**Already have a ZIP?** Choose **builds → import & sources → import zip**. A binary package can have a nested folder such as `d/bin/`. The importer looks for one `larp.exe`, checks its Windows x64 executable header, and validates the Direct3D core and replacement shaders. For a first install use a complete package. A compatible LARP Cargo workspace follows the separate source-build flow with confirmation. Ambiguous packages with several files named `larp.exe` should be split before import. Imported binary builds start directly through the launcher. Wrapper-specific scripts, environment presets, cache migrations and optional driver tools require their own setup if needed. Package checks verify layout and integrity; gameplay compatibility depends on the fork.

Open **builds → download a build**, select the DILIH source and click **check releases**. Choose a version, read **release notes**, then click **install build**. You can also paste the repository, releases page or a version link into **source url** and select **import url**. A version link selects that exact release for review. The fork publishes one Windows runtime ZIP. The launcher verifies its size and GitHub SHA-256 and installs it separately, for example as `1.2.3-dilih`. You can select that build under Builds → Installed or pin it to a preset. Guided setup and the standalone script continue to use official LARP releases. [Community release notes](https://github.com/RicerBoy/DropItLikeItsHot/releases/tag/v1.2.3)

### Radeon community fork (iceboerg00)

Choose **builds → download a build → iceboerg00/larp-amd**, then install a Windows package. The launcher verifies its size and GitHub SHA-256 and keeps the entire version in a separate folder. Use **builds → installed** to select it, or right-click a preset to pin that version. Automatic updates follow this fork only when its source and build are both selected. The official AMD test channel is a separate source.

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

3. For stable Radeon builds use `-Gpu amd`. To choose a Radeon preview, use `-AmdTest`. To launch when ready, repeat the same command with `-Play` at the end. To request a specific stable version, add a parameter such as `-Version 1.3.0`. The script checks the release feed even when reusing an installation. The development script requires a matching publisher checksum for the selected Windows FULL ZIP. If your device policy blocks the script, use your administrator's approved installation process.

## Ultrawide and runtime compatibility

- For ultrawide, right-click a preset and open **resolution**, choose **3440x1440**, and select **fullscreen** or **borderless**. Choose **custom size…** to enter another width and height. Each preset also has these choices. To use the saved game resolution, choose **Game setting** in Launch and set **3440x1440** in **game settings → picture**. Actual output depends on the runtime and title. [Upstream ultrawide support](https://git.larpcity.xyz/larpcity/larp/pulls/182)

  ![3440×1440 gameplay showing a player at the docks, with the minimap at the lower left and wanted stars at the upper right](https://github.com/user-attachments/assets/fc9f9f0d-67e2-4749-8acd-5cc76cc49c98)

  Screenshot by **rojoross**, playing in fullscreen with Launcher 0.5.3 and LarpCity 1.2.4. [See all six screenshots and their test notes in issue #2](https://github.com/ughhlarpers/larp-launcher/issues/2#issuecomment-7496241435).

- Each preset can pin a different installed runtime. Right-click a tile, choose its build and save. An **auto** tile follows the launcher. FPS sampling now recognizes LarpCity versioned titles and DILIH titles.
- In **builds**, choose **Windows test (AMD)** to see verified AMD preview ZIPs. Stable channels remain available. Before first launch of LarpCity 1.2.4, the launcher explains its shader rebuild and separate-cache option.
- Italian is available in game settings. On supported LarpCity builds, select a movement row in **input bindings** and choose **add alternate key**. **Assign key** replaces the binding.
- After you save and choose **close game**, the launcher checks that the process has exited before showing **game closed**, including after a confirmed force close.

## Presets, input and performance

**Try a fork with its own cache.** In **builds → installed**, select the build and check **separate cache for this build**. The next play or warm-up uses `profile/build-caches/<build>`. A preset pinned to that build uses the same preference. Pipeline preparation and storage actions use the selected build's cache. Existing installations default to the shared cache. Switching modes keeps both caches on disk, and a new separate cache starts cold. Save data continues to use the configured game-data folder. External package launch scripts can choose their own paths.

**Compare your builds.** Choose **show stats and warm-up** on the home screen to see the highest average sampled FPS and the longest completed session. The launcher counts regular Play and preset launches. It samples the runtime's window title once per second and requires at least 60 FPS readings for each of two builds before ranking them. Scenes, settings, loading screens and menus affect the results. Earlier sessions without a recorded build still contribute to lifetime playtime.

- **Left-click a preset to launch. Right-click to edit and save it.** Keyboard users can focus a slot and press Shift+F10. Its name appears on the tile above a short settings summary. Hover for the full summary. Leave **build for this preset** on **follow launcher**, or select an installed build for this slot. If that build is removed, edit the preset to choose another. Choose console, resolution, display mode and controls, then **save** or **save & launch**. For 1080p choose 1920×1080 in the slot. To return to recommended, reset the slot and save. A game's own previously saved options can still affect play.
- **Settings → Launch** selects the game folder and exposes play defaults. **Builds → Installed** manages runtimes and mods. The tools page contains the advanced overrides, picture editor, input bindings and crash reports. Use the picture editor for the next launch or F10 for supported live changes. For keyboard icons on larpcity 1.2.3, open **advanced settings**, set **LARP_PROMPTS** to **keys**, save, then restart. The runtime draws supported icons at startup. Animated prompts keep their original artwork, and some bindings have no displayable key label. Other forks can behave differently. [Runtime prompt implementation](https://git.larpcity.xyz/larpcity/larp/src/tag/v1.2.3/crates/larp-game/src/prompts.rs)
- **Warm up** starts the actual game. **Show** brings it forward. The progress display uses the runtime's queue counts and ready signal when available. **Prepare pipelines** uses recordings produced on your machine with a compatible runtime. New scenes can still introduce shaders, textures and stutter. Some runtimes support different sets of features.
- **Storage** lists cache locations and sizes. **Clear + warm up** removes recognized cached work after confirmation and starts a fresh session. Several builds can share a cache. Session time includes loading and menus. FPS highs and lows are window-title samples, so short frame-time spikes can fall between readings.
- **Import saves** accepts compatible LARP saves while the game is closed and keeps a backup when replacing them. **Debug saves** are optional community checkpoints for testing. See [save credits and license](saves/CREDITS.md).
- **Optional tools and driver setup** offers Windows Package Manager actions for building from source and optional NVIDIA setup. Rustup, the Visual Studio C++ tools and the Windows SDK shader compiler are for source builds. Open the [build tools guide](docs/source-build-tools.html) for installation and checks. Applying the optional NVIDIA profile changes driver settings for matching executable names across installations. See the [profile and removal instructions](optional/nvidia/README.md).

## Back up, restore, or try a checkpoint

Save and close the game, then open **settings → saves**. Choose **export saves** to save a ZIP backup of your current progress. To restore it, select **import saves → choose backup zip**. In 0.6.0, open **debug saves**, click a checkpoint name, and confirm. Only that ZIP is downloaded and checked against its pinned SHA-256 before your progress is backed up. A matching ZIP from an older portable install also works offline. To return to your own progress, choose **restore previous saves** and confirm. You can try several checkpoints and reopen the launcher. It remembers the progress you had before the first checkpoint and backs up the current checkpoint when restoring. For backups made before this feature, use **import saves**. When replacing existing saves, the launcher keeps the previous folder beside the active saves. All presets sharing this game-data location see the imported progress.

## When something goes wrong

| What you see | What to do |
| --- | --- |
| Guided setup finds a legacy `game_dir` in the package's `options.ini` | Review **remove invalid game_dir option** and confirm. This removes the unsupported entry and keeps a backup beside the file. For a standalone upstream wrapper, configure its game path using the wrapper's documented method. |
| Graphics database missing or wrong size | Choose the complete game folder. Check `data/ttdb/graphics/ttdb_graphics.ttpf` against your own matching copy. Upstream documents 34,411,776 bytes for the affected build. A size match alone cannot verify contents. |
| A session closes | Open **crash details** or **last crash**. The report shows the runtime's evidence and offers a targeted action for recognized signatures. Use **share crash logs** to create a local ZIP. Review its contents before posting it. |
| Stable versions differ on NVIDIA and AMD | The launcher looks for a matching stable Windows package for the chosen GPU. Prereleases and Linux packages can have higher version numbers. |
| Defender quarantines a file | Leave it quarantined. Look under **Windows Security → Virus & threat protection → Protection history** for the file, detection name and action. Compare your download's SHA-256 with the release manifest. Share the release version, file basename, hash and detection name through the issue tracker, omitting personal paths. |
| You need the previous stable launcher | [v0.5.0 downloads and scan records](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0). |

[Upstream troubleshooting](https://git.larpcity.xyz/larpcity/larp/src/tag/v1.2.3/docs/troubleshooting-and-crashes.md) · [Runtime releases](https://git.larpcity.xyz/larpcity/larp/releases) · [Launcher issues](https://github.com/ughhlarpers/larp-launcher/issues)

## Source, imports and verification

The release tag includes the WinForms source, build command, settings tables, assets and licenses. Run `build.cmd` in the Windows source checkout and look in `dist`. To audit a download, compare the following output with **SHA256SUMS.txt** on the release page.

```powershell
Get-FileHash .\LarpLauncher.exe -Algorithm SHA256
```

The GUI supports GitHub, Codeberg and compatible local ZIP imports. Building a runtime from source can execute third-party Cargo build scripts. Maintainers can review a Windows fork or add it to the dev catalog using the [runtime source guide](docs/runtime-sources.md). The standalone script supports LarpCity Windows packages. For Linux see the [Linux preview release](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0-linux-preview.1).

The 0.5.1 Windows ZIP was withdrawn after Defender detected Trojan:Script/Wacatac.B!ml. The triggering component remains unknown. Each release has its own scan report. Read the [security review](SECURITY-REVIEW.txt) for scan scope, optional privileged actions, limitations and the earlier Defender report. The stable 0.5.6 source is available at its [release tag](https://github.com/ughhlarpers/larp-launcher/tree/v0.5.6).

## Mix a trainer menu and add-ons

1. Close the game. Right-click a home-screen preset and choose the installed build you want.
2. Under **trainer menu**, pick **Menyoo**, **Kerosene** or **x3Vice**. Pick **no mod** for add-ons alone, or **use build setting** to follow that build’s default.
3. Tick the **optional add-ons** you want. For example, try **x3GPS** for waypoint routing and **Meritline** for achievements.
4. Click **download selected**. Review the source and version for each download, then choose **save** or **save & launch**. To play without any managed mods, choose **no mod** and clear all checkboxes.

![Preset editor with Menyoo selected and both x3GPS and Meritline checked](docs/release-gallery/preset-addons.png)

### In-game mod shortcuts

These are the upstream defaults. Hold the bumper while pressing the D-pad direction. A custom binding or an older mod version can differ.

| Mod | Keyboard | Controller |
| --- | --- | --- |
| [Menyoo](https://github.com/joeplenty/menyoo-dx12/tree/v3.4.1) | F7 | RB (Xbox) or R1 (PlayStation) + D-pad Down |
| [Kerosene](https://github.com/ACDevkit/Kerosene/tree/v0.10.0-alpha) | F5 on LARP | RB or R1 + D-pad Left |
| [x3Vice](https://github.com/Alexr03/x3Vice/tree/v0.4.1) | Page Down | — |
| [x3GPS](https://github.com/Alexr03/x3GPS/tree/v0.1.0) | Home | — |
| [Meritline](https://github.com/iamdopamine/Meritline/tree/v1.0.0) | Ctrl + Shift + F8 | Xbox Guide |
| [Modmee Character Editor](https://github.com/Modmee/modmee-character-editor/tree/v0.22.8) | F5 | — |
| [Protagonist Swap](https://github.com/Sweet-Victory/protagonist-swap-mod/tree/alpha-2.0) | F5 | RB + D-pad Right (Xbox) |
| Account Name and Window Title | Automatic when enabled | Automatic when enabled |

A dash means the linked instructions give no controller shortcut. Kerosene, Modmee and Protagonist Swap all default to F5 on LARP. If two respond together, change Kerosene’s menu key under **Menu Settings → Hotkeys**, or put the conflicting mods in separate presets. If Xbox Guide opens Game Bar, use Meritline’s keyboard shortcut.

To download or update one item, open **Builds → Installed**, choose your build, then use **Mod library** to browse **trainer menus** or **add-ons**. Combined presets use a separate runtime copy that takes extra disk space and is reused on later launches. If two packages require different versions of the same file, choose a different combination. Mods can still conflict in game even when their files install together.

Menu backgrounds use the loading-screen collection shared by @mnm345x. [Part one](https://x.com/mnm345x/status/2127394306294206635) · [Part two](https://x.com/mnm345x/status/2127394323335438377)


## If Chrome or Windows blocks a download

1. Open Chrome Downloads with **Ctrl+J** and read the exact warning. Chrome distinguishes unfamiliar downloads from dangerous files. If Chrome offers **Check for malware**, you can request that additional check. [Google’s explanation](https://support.google.com/chrome/answer/6261569)
2. If Windows reports a virus, leave the item quarantined. Open **Windows Security → Virus & threat protection → Protection history**. Record the filename and threat name. A downloaded copy’s SHA-256 can be compared with the matching version’s manifest. A matching hash identifies the file; it cannot decide whether the detection is correct.
3. Report the release tag, asset name, exact warning and hash if available. Omit account names and personal paths. Keep protections enabled while the report is investigated. [Launcher issues](https://github.com/ughhlarpers/larp-launcher/issues) · [Microsoft file review](https://www.microsoft.com/en-us/wdsi/filesubmission)

## Screen guide

These full-window screenshots use an example profile. Performance and session values are illustrative.

<details><summary>Play, presets and setup</summary>

![before setup](docs/release-gallery/01-before-setup.png)

![play](docs/release-gallery/02-play.png)

![preset editor](docs/release-gallery/04-preset-editor.png)

![guided setup](docs/release-gallery/05-guided-setup.png)

![optional setup](docs/release-gallery/06-optional-setup.png)

![stats and warm up](docs/release-gallery/03-stats-and-warm-up.png)

</details>

<details><summary>Builds, mods and downloads</summary>

![installed builds](docs/release-gallery/installed-builds.png)

![download build](docs/release-gallery/15-download-build.png)

![import and sources](docs/release-gallery/16-import-and-sources.png)

![radeon settings](docs/release-gallery/19-radeon-settings.png)

</details>

<details><summary>Settings, controls and picture</summary>

![launch settings](docs/release-gallery/07-launch-settings.png)

![custom resolution](docs/release-gallery/08-custom-resolution.png)

![tools](docs/release-gallery/09-tools.png)

![advanced settings](docs/release-gallery/10-advanced-settings.png)

![picture](docs/release-gallery/11-picture.png)

![untested](docs/release-gallery/11-untested.png)

![input bindings](docs/release-gallery/12-input-bindings.png)

![assign key](docs/release-gallery/13-assign-key.png)

</details>

<details><summary>Saves, storage and crash reports</summary>

![saves](docs/release-gallery/saves.png)

![storage](docs/release-gallery/17-storage.png)

![crash details](docs/release-gallery/18-crash-details.png)

</details>
