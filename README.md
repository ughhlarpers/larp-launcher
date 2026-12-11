# LARP Launcher

Keep one preset for the game as you like it and another for trying a new build or trainer. **Play** takes you back to the last setup you used. LARP Launcher is a single portable Windows executable. You supply your own complete game folder.

[Find LARP Launcher on PortWatch](https://portwatch-vi.xyz/mods/#larp-launcher)

| Choose your download | What you get |
| --- | --- |
| [Download LarpLauncher.exe for Windows](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/LarpLauncher.exe) | **Stable 0.8.10** for Windows x64. Start here for the Home, Library and Settings screens, guided setup, presets and mods. |
| [0.8.10 release notes](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.8.10) | [Checksums](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/SHA256SUMS.txt) · [Verification and test results](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/VERIFICATION.txt) · [Release source](https://github.com/ughhlarpers/larp-launcher/tree/v0.8.10) |
| [PowerShell launcher ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/larp-launcher-script.zip) | Optional command-line setup for LarpCity. The Windows GUI runs independently. |
| [Linux x86-64 preview](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.2/larp-launcher-linux-x86_64.tar.gz) | Linux preview 0.8.2, the separate Python/Tk launcher. Use LARP through Proton or open an installed VIctory-xmem Flatpak. [Linux setup](linux/README.md) |
| [NVIDIA profile ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/nvidia-profile.zip) | Optional manual driver-profile import. Guided Setup can handle this in the GUI. [Profile details](optional/nvidia/README.md) |

**New in 0.8.10**

**Shortcut recovery.** If you upgraded from a Preview and its Desktop shortcut is gone, use **Settings → Appearance → Desktop & taskbar shortcut** to create a fresh matching shortcut. Existing taskbar pins are not modified.

**New in 0.8.9**

**LarpCity is back on GitHub.** The Windows launcher and PowerShell installer now check its official GitHub releases. The launcher keeps separate NVIDIA and AMD Windows choices and does not pick an UPDATE ZIP as a fresh install.

**Highlights from 0.8.8**

**One place for your builds.** Library now puts Installed builds, Downloads and Mods together, and Settings opens as a card launcher. Home starts blank until you choose artwork, and the launcher uses the native Windows title bar.

**Verified upgrades, less disk clutter.** Moving to a reviewed runtime can carry over compatible shader pipelines, and Storage can recycle older verified build folders. Recycling is off by default, keeps the last two builds and keeps their pipelines unless you opt out. Build and mod downloads keep their checksum checks and consent prompts.

**Appearance and shortcuts.** An optional accent colour can match the launcher badge, a managed game window and a desktop shortcut. Choose from 37 named backgrounds or import your own. Edited or unrelated shortcuts are left alone.

**Controller Prompts and keybindings.** For the exact VODKA 0.5.5 and game 1.0.2.1 setup, choose a controller prompt pack or edit bindings in a launcher-owned copy. The pack is downloaded from its publisher only when you choose it and is checked by size and SHA-256; the original bindings file is not edited. Other builds are refused.

![Home ready to play with the Weekend drive preset, LarpCity 1.3.0, Menyoo and x3GPS](docs/rc-080-gallery/home-ready.png)

[First launch](#first-launch-on-windows) · [Upgrade](#upgrading-an-existing-installation) · [Choose a build](#choose-a-build) · [Check build updates](#check-build-updates) · [Mods and hotkeys](#mix-a-trainer-menu-and-add-ons) · [Discord and co-op](#discord-activity-and-co-op) · [Screenshots](#screen-guide)

## First launch on Windows

Use Windows x64 with .NET Framework 4.8.

1. Download the [Windows launcher](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/LarpLauncher.exe) and place it in a writable folder you intend to keep.
2. Open it and choose **Set up game**. Select the folder that contains your own `game_scarlett_master.exe` and its `data` folder.
3. On **Choose a build**, check the GPU and select a runtime. If the list is empty, choose **Show builds with installation tests only**. These packages passed install checks. Gameplay performance on your particular card may still be untested.
4. On **Review and finish**, check the build and download size, then choose **Finish setup → Play**. NVIDIA users can open **Optional graphics setup** here. If you choose to install Profile Inspector, the launcher finds it after WinGet finishes and asks separately before applying the driver profile.
5. When you’re done playing, save in the game, press **Alt+Tab**, and choose **Close game** on Home. The launcher requests a normal exit. If the game is still running after eight seconds, it asks before forcing it closed.

The **Quick tour** takes you through the three main screens. Skip it whenever you like, or reopen it from **Settings → Quick tour**. [Illustrated setup guide](docs/black-glass-preview.md)

## Upgrading an existing installation

1. Save your progress and close the game and launcher.
2. Open the folder you launch from today. Replace **only** `LarpLauncher.exe` with the [0.8.10 executable](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/LarpLauncher.exe). Keep `profile`, installed runtimes, mods and other folders in place.
3. Open the replacement. Your last-played configuration and named presets appear on Home.

To try 0.8.10 side by side, copy your portable launcher folder first, then replace the executable in that copy. For isolated gameplay, also select a copy of your saves and a separate shader cache. Copied settings can still refer to the originals.

For the exact test scope, see the [0.8.10 verification record](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/VERIFICATION.txt).

## Find it in the launcher

| I want to… | Where to go in 0.8.10 |
| --- | --- |
| Replay my last setup or change presets | **Home → Preset**. Choose **Last played** or one of your three named slots. **Edit preset** lets you pin a build and save its mod, controls and resolution. |
| Install a runtime or give it its own shader cache | **Library → Download builds** for downloads or **Installed builds** for a build’s cache option. Guided Setup can also recognize a supported local runtime. |
| Check for new or replaced builds | **Library → Publisher updates**. Select a build family to see its version and release notes. |
| Install mods for a particular build | **Library → Mods**. Select the installed build first, then choose the mod. |
| Use my screenshot as the Home background | **Settings → Appearance → Change Home artwork**. Choose an image, drag to frame it, adjust the zoom and apply. |
| Manage a player, save backup or debug checkpoint | **Settings → Saves**. Existing separate save profiles are under **Manage save profiles**. |
| Warm up, inspect storage or share a crash log | **Settings → Tools & diagnostics** or **Settings → Storage**. Warm-up starts a game session. Offline pipeline preparation requires a compatible build and recordings. Review any crash archive before sharing it. |

## Choose a build

1. Open **Library → Download builds**. Choose a **Build family**, select the GPU channel if offered, and choose a release.
2. Click **Install build**. Once it’s available, open **Home → Edit preset**, select the installed build, and save the preset. A spare preset lets you try it while keeping your usual setup.
3. For an independent shader cache, open **Library → Installed builds** and enable the cache option for that build. Leonida already gives each engine its own cache.

**Install tested only** means we checked the package and installed it in a separate launcher folder. A hardware recommendation requires a recorded gameplay test on a matching system and resolution. [Package versions and SHA-256 hashes](TestedBuilds.tsv) · [Gameplay records](RuntimeTrials.tsv)

| Windows publisher | What the catalog offers |
| --- | --- |
| [LarpCity](https://github.com/larpcity/larp/releases) | Official NVIDIA and AMD Windows packages. Intel Arc and Linux are listed upstream, not auto-installed by this launcher. |
| [DILIH (RicerBoy)](https://github.com/RicerBoy/DropItLikeItsHot) | An NVIDIA fork with controller, keyboard and mouse changes. Choose 1.3.1, 1.3 or 1.2.4.2. |
| [larp-amd (iceboerg)](https://github.com/iceboerg00/larp-amd) | Radeon builds with AMD-specific graphics settings. |
| [DelusionFix](https://github.com/DelusionalWizard/Delusion) | A fork with graphics settings for lower-memory cards. |
| [MiniXS 2.1.1](https://github.com/Androtim/MiniXS) | A Windows runtime focused on memory use and frame pacing on NVIDIA and AMD. |
| [VODKA 0.5.2](https://github.com/skuza-oss/vodka) | A GeForce RTX runtime with its own replacement shaders. The install includes Direct3D and SDL controller support. |
| [Leonida 1.3](https://git.gtahub.st/LeonidaLarpCity/Leonida-Larp-City-Launcher) | Install the NVIDIA or AMD engine from the all-in-one package. Each has its own cache and can be pinned to a preset. |

[![Download builds with the Leonida All-in-One NVIDIA package selected](docs/release-083-gallery/download-builds.png)](docs/release-083-gallery/download-builds.png)

On Linux, the separate preview can open an installed **VIctory-xmem** Flatpak and launch its saved setup. Its launch commands were tested with a stand-in. Native gameplay remains unverified. [Linux setup](linux/README.md)

## Check build updates

While the Windows launcher is open and the game is closed, it checks all seven publishers at startup and every six hours. Click **Build updates available** on Home, or open **Library → Publisher updates**. **Refresh publishers** checks again immediately.

| What you see | What to do |
| --- | --- |
| **Reviewed upgrade** | Select the row and click **Browse reviewed builds** to install it. A preset pinned to an older build keeps that selection. |
| **New upstream release** | Choose Install when the update page offers a supported package and matching checksum. Otherwise open the publisher release notes or wait for a reviewed download. |
| **Publisher replaced the download** | The publisher changed an attachment under an existing version. Your installed copy can still be used. The launcher checks replacement files before offering them for download. |
| **Check failed** or **last known** | The launcher will retry. You can keep using an installed build or choose **Refresh publishers** later. |

**Automatically update runtime** permits an upgrade of the selected runtime within its own build family and GPU channel when the newer build has a gameplay test record. Publisher notices work with this setting off. The separate **launcher update available** button opens the latest stable launcher release on GitHub.

[![Publisher updates showing a reviewed DILIH upgrade and current release information across the catalog](docs/release-083-gallery/publisher-updates.png)](docs/release-083-gallery/publisher-updates.png)

## Back up, restore, or try a checkpoint

Save and close the game. In **Settings → Saves**, check the active player, then choose **Export saves** to make a ZIP you can keep or **Import saves** to bring one back. **Debug saves** downloads an individual community checkpoint when you choose it. After trying checkpoints, use **Restore previous saves** to return to the progress the launcher set aside. [Saves screen](docs/rc-080-gallery/saves.png) · [Checkpoint credits and license](saves/CREDITS.md)

**Settings** groups controls, players and advanced options into separate cards. Named presets and game setup are kept out of Settings. **Stats and warm-up** shows the pipeline counts a compatible runtime reports. Sampled FPS and session lengths are useful for comparing your own presets. New scenes can still introduce shader work.

## Mix a trainer menu and add-ons

1. Open **Library → Mods** and choose the build that will run the mod. Pick a trainer menu or add-on to see its description, default controls and download or update action.
2. For a supported ZIP you already have, choose **Import mod ZIP**. The launcher checks the file against the publisher’s release metadata. Most imports need an internet connection. The reviewed Windows VISE Menu ZIP can be checked offline.
3. On **Home**, pick a preset and choose **Edit preset**. Use one trainer menu, such as Menyoo, Kerosene, x3Vice or VISE Menu, with compatible add-ons. To keep a clean preset, choose **no mod** and clear its add-ons. Save the preset.

**Want the trainer itself?** In **Library → Mods → Trainer menus**, choose **VISE Menu** and click **Download**. You can also import the reviewed Windows player ZIP offline. In **Home → Edit preset**, select **VISE Menu** as the trainer and save. The menu can switch protagonists, spawn vehicles and teleport in single-player. [VISE Menu controls and features](https://github.com/letilav0/VISE/blob/v0.3.2/plugins/vise-menu/README.md)

**Does my mod need VISE?** Choose a build and add-on under **Library → Mods**. If the description says **Includes VISE**, Download adds the loader to that mod's private runtime copy. This applies to Modmee Character Editor, Account Name and Window Title. x3GPS and Meritline use the build’s own mod folder when it supports one. On other builds they use VISE with a DLL bridge. VISE targets single-player game version 1.0.2.1. If an add-on shows **Includes VISE**, keep it in a separate preset from Kerosene. Both supply a file named `xinput1_4.dll`. [VISE player release](https://github.com/letilav0/VISE/releases/tag/v0.3.2)

| Download VISE Menu in Library | Select it in a preset |
| --- | --- |
| [![VISE Menu download and default controls](docs/release-082-gallery/vise-menu.png)](docs/release-082-gallery/vise-menu.png) | [![Preset with VISE Menu and the Window Title add-on](docs/release-082-gallery/vise-preset.png)](docs/release-082-gallery/vise-preset.png) |

### In-game mod shortcuts

| Menu | Keyboard | Xbox controller |
| --- | --- | --- |
| Menyoo | F7 | Hold RB and press D-pad Down |
| Kerosene | F5 | Hold RB and press D-pad Left |
| VISE Menu | F4 or Insert | Hold RB and press D-pad Left |
| x3Vice | Page Down | Check the installed mod’s controls |

The mod page and preset editor also show add-on shortcuts. Custom bindings may differ. Some mods share F5 by default, so check the assignments if two menus open together. [Full shortcut table](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/README.md#in-game-mod-shortcuts)

## Discord activity and co-op

On builds with Discord activity configured, **Settings → Manage activity** lets you opt in to Discord Rich Presence, preview your card and choose whether to show elapsed time. The launcher can show the LARP badge with **Preparing shaders** or **Playing Grand Theft Auto VI**. A 20-second test is available with the game closed. Mission names, locations and room counts require reliable runtime data.

To try co-op, both players launch a preset with a compatible **Menyoo** version. The host creates a room in Menyoo’s **Online** menu and shares the full invite. The guest pastes it in the same menu. Discord sharing is optional. Two-PC gameplay and friend-visible Discord presentation are still awaiting independent confirmation. [Discord settings and version-specific co-op steps](docs/native-social.md)

## Ultrawide and runtime compatibility

To play at **1280×720**, select a named preset on **Home**, open **Edit preset**, choose **1280x720**, then **Save & launch**. Resolution takes effect when the game starts. **Last played** recalls the settings used for the previous launch. In borderless mode Windows can continue to show your desktop resolution. On LarpCity the runtime output lists the game’s swap-chain size and the monitor size separately.

Choose **Home → Edit preset**, set the resolution to **3440×1440** or a supported custom size, and select fullscreen or borderless. Check the result in-game because runtime support varies.

![Ultrawide gameplay at the docks, shared by rojoross](https://github.com/user-attachments/assets/fc9f9f0d-67e2-4749-8acd-5cc76cc49c98)

Screenshot by **rojoross**, using Launcher 0.5.3 and LarpCity 1.2.4 in fullscreen. [All six screenshots and test notes in issue #2](https://github.com/ughhlarpers/larp-launcher/issues/2#issuecomment-7496241435)

## Screen guide

See [Publisher updates](docs/release-083-gallery/publisher-updates.png) and [Download builds](docs/release-083-gallery/download-builds.png) in 0.8.3. The earlier gallery shows the [VISE Menu download](docs/release-082-gallery/vise-menu.png) and [preset editor](docs/release-082-gallery/vise-preset.png). [Home, setup and settings gallery from 0.8.0–0.8.1](docs/rc-080-gallery/README.md) · [Historical 0.7.2 screen guide](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/README.md#screen-guide)

## Source, imports and verification

The Windows executable is unsigned. The release publishes the source, SHA-256 checksums and a record of what was scanned or tested. In PowerShell, run `Get-FileHash .\LarpLauncher.exe -Algorithm SHA256` from the download folder and compare the result with the entry for `LarpLauncher.exe`. A match confirms you have the published file. Defender results apply to the exact files and definitions tested. If you see a warning, keep it in place and report the version, filename and detection name so it can be compared with that record. [0.8.10 checksums](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/SHA256SUMS.txt) · [0.8.10 verification](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.10/VERIFICATION.txt) · [Security history](SECURITY-REVIEW.txt) · [Report an issue](https://github.com/ughhlarpers/larp-launcher/issues)

To build the Windows launcher yourself, check out **v0.8.10** and run `build.cmd`. The tagged source includes the standalone PowerShell launcher, the optional NVIDIA profile and its manual instructions. [0.8.10 source](https://github.com/ughhlarpers/larp-launcher/tree/v0.8.10) · [Reviewed runtime sources](docs/runtime-sources.md) · [PowerShell source](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.10/Launch-Larp.ps1) · [NVIDIA profile guide](optional/nvidia/README.md) · [Linux preview setup](linux/README.md)

Community checkpoints include their own credits and license. Menu artwork comes from the loading-screen collection shared by **@mnm345x**. [Save credits](saves/CREDITS.md) · [Artwork collection, part one](https://x.com/mnm345x/status/2127394306294206635) · [Part two](https://x.com/mnm345x/status/2127394323335438377)

The Home gallery includes 37 named backgrounds. The original gallery source and the additional Retro Cocktail image are credited in [the artwork notes](docs/home-artwork-credits.md).
