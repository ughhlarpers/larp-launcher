# LARP Launcher

LARP Launcher is a portable Windows app for playing your own game files with a LARP runtime. Keep three named presets so you can switch builds, mods or graphics settings and get back to your last setup with **Play**. **You supply the complete game folder.**

| Choose your download | What you get |
| --- | --- |
| [Download LarpLauncher.exe for Windows](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/LarpLauncher.exe) | **Stable 0.8.1** for Windows x64. Start here for the Home, Library and Settings screens, guided setup, presets and mods. |
| [0.8.1 release notes](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.8.1) | [Checksums](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/SHA256SUMS.txt) · [Verification and test results](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/VERIFICATION.txt) · [Release source](https://github.com/ughhlarpers/larp-launcher/tree/v0.8.1) |
| [PowerShell launcher ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/larp-launcher-script.zip) | Optional command-line setup for LarpCity. The Windows GUI runs independently. |
| [NVIDIA profile ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/nvidia-profile.zip) | Optional manual driver-profile import. Guided Setup can handle this in the GUI. [Profile details](optional/nvidia/README.md) |

![Home ready to play with the Weekend drive preset, LarpCity 1.3.0, Menyoo and x3GPS](docs/rc-080-gallery/home-ready.png)

[First launch](#first-launch-on-windows) · [Upgrade](#upgrading-an-existing-installation) · [Mods and hotkeys](#mix-a-trainer-menu-and-add-ons) · [Discord and co-op](#discord-activity-and-co-op) · [Screenshots](#screen-guide)

## First launch on Windows

Use Windows x64 with .NET Framework 4.8.

1. Download the [Windows launcher](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/LarpLauncher.exe) and place it in a writable folder you intend to keep.
2. Open it and choose **Set up game**. Select the folder that contains your own `game_scarlett_master.exe` and its `data` folder.
3. On **Choose a build**, check the GPU and select a runtime. If the list is empty, choose **Show builds with installation tests only**. These packages passed install checks. Gameplay performance on your particular card may still be untested.
4. On **Review and finish**, check the build and download size, then choose **Finish setup → Play**. NVIDIA users can open **Optional graphics setup** here. If you choose to install Profile Inspector, the launcher finds it after WinGet finishes and asks separately before applying the driver profile.
5. When you’re done playing, save in the game, press **Alt+Tab**, and choose **Close game** on Home. The launcher requests a normal exit. If the game is still running after eight seconds, it asks before forcing it closed.

The **Quick tour** takes you through the three main screens. Skip it whenever you like, or reopen it from **Settings → Quick tour**. [Illustrated setup guide](docs/black-glass-preview.md)

## Upgrading an existing installation

1. Save your progress and close the game and launcher.
2. Open the folder you launch from today. Replace **only** `LarpLauncher.exe` with the [0.8.1 executable](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/LarpLauncher.exe). Keep `profile`, installed runtimes, mods and other folders in place.
3. Open the replacement. Your last-played configuration and named presets appear on Home.

To try 0.8.1 side by side, copy your portable launcher folder first, then replace the executable in that copy. For isolated gameplay, also select a copy of your saves and a separate shader cache. Copied settings can still refer to the originals.

For exact upgrade, restart and file-preservation checks, see the [0.8.1 verification record](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/VERIFICATION.txt).

## Find it in the launcher

| I want to… | Where to go in 0.8.1 |
| --- | --- |
| Replay my last setup or change presets | **Home → Preset**. Choose **Last played** or one of your three named slots. **Edit preset** lets you pin a build and save its mod, controls and resolution. |
| Install a runtime or give it its own shader cache | **Library → Tested builds** for downloads or **Installed builds** for a build’s cache option. Guided Setup can also recognize a supported local runtime. |
| Install mods for a particular build | **Library → Mods**. Select the installed build first, then choose the mod. |
| Use my screenshot as the Home background | **Settings → Change artwork**. Choose an image, drag to frame it, adjust the zoom and apply. |
| Manage a player, save backup or debug checkpoint | **Settings → More settings → Players** or **Saves**. Choose the correct player before exporting, importing or restoring progress. |
| Warm up, inspect storage or share a crash log | **Settings → More settings → Tools**. Warm-up starts a game session. Offline pipeline preparation requires a compatible build and recordings. Review any crash archive before sharing it. |

In this development build, open **Library → Tested builds**, choose a publisher, select a version and click **Install build**. Pick the installed build when editing a preset. You can keep several builds side by side. Versions marked **install tested only** are available by choice. A hardware recommendation requires a recorded gameplay test.

| Windows publisher | What the catalog offers |
| --- | --- |
| LarpCity | Official NVIDIA and AMD packages from LarpCity's own server. |
| DILIH (RicerBoy) | An NVIDIA fork with controller, keyboard and mouse changes. |
| larp-amd (iceboerg) | Radeon builds with AMD-specific graphics settings. |
| DelusionFix | A fork with graphics settings for lower-memory cards. |
| MiniXS | A Windows runtime focused on memory use and frame pacing on NVIDIA and AMD. |
| VODKA | A GeForce RTX runtime with its own replacement shaders. The install includes Direct3D and SDL controller support. |
| Leonida | A separate NVIDIA or AMD engine from the publisher's all-in-one package. Each can be pinned to its own preset. |

Linux users can choose **VIctory-xmem** to open or play through its own Flatpak profile. [Linux setup](linux/README.md) · [Development catalog and checksums](TestedBuilds.tsv) · [Stable 0.8.1 catalog](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.1/TestedBuilds.tsv)

## Back up, restore, or try a checkpoint

Save and close the game. In **Settings → More settings → Saves**, check the active player, then choose **Export saves** to make a ZIP you can keep or **Import saves** to bring one back. **Debug saves** downloads an individual community checkpoint when you choose it. After trying checkpoints, use **Restore previous saves** to return to the progress the launcher set aside. [Saves screen](docs/rc-080-gallery/saves.png) · [Checkpoint credits and license](saves/CREDITS.md)

**More settings** also includes keyboard and mouse controls, player profiles and tools for advanced graphics settings. **Stats and warm-up** shows the pipeline counts a compatible runtime reports. Sampled FPS and session lengths are useful for comparing your own presets. New scenes can still introduce shader work.

## Mix a trainer menu and add-ons

1. Open **Library → Mods** and choose the build that will run the mod. Pick a trainer menu or add-on to see its description, default controls and download or update action.
2. For a supported ZIP you already have, choose **Import mod ZIP**. The launcher checks the file against the publisher’s release metadata. Most imports need an internet connection. The reviewed Windows VISE Menu ZIP can be checked offline.
3. On **Home**, pick a preset and choose **Edit preset**. Use one trainer menu, such as Menyoo, Kerosene, x3Vice or VISE Menu, with compatible add-ons. To keep a clean preset, choose **no mod** and clear its add-ons. Save the preset.

**Want the trainer itself?** In **Library → Mods → Trainer menus**, choose **VISE Menu** and click **Download**. You can also import the reviewed Windows player ZIP offline. In **Home → Edit preset**, select **VISE Menu** as the trainer and save. The menu can switch protagonists, spawn vehicles and teleport in single-player. [VISE Menu controls and features](https://github.com/letilav0/VISE/blob/v0.3.2/plugins/vise-menu/README.md)

**Does my mod need VISE?** Choose a build and add-on under **Library → Mods**. If the description says **Includes VISE**, Download adds the loader to that mod's private runtime copy. This applies to Modmee Character Editor, Account Name and Window Title. x3GPS and Meritline use VISE and a DLL bridge on the launcher's fallback path. VISE targets single-player game version 1.0.2.1. Use a separate preset for Kerosene and any add-on marked VISE, since both loaders need the same filename. [VISE player release](https://github.com/letilav0/VISE/releases/tag/v0.3.2)

### In-game mod shortcuts

| Menu | Keyboard | Xbox controller |
| --- | --- | --- |
| Menyoo | F7 | Hold RB and press D-pad Down |
| Kerosene | F5 | Hold RB and press D-pad Left |
| VISE Menu | F4 or Insert | Hold RB and press D-pad Left |
| x3Vice | Page Down | Check the installed mod’s controls |

The mod page and preset editor also show add-on shortcuts. Custom bindings may differ. Some mods share F5 by default, so check the assignments if two menus open together. [Full shortcut table](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/README.md#in-game-mod-shortcuts)

## Discord activity and co-op

**Settings → Manage activity** lets you opt in to Discord Rich Presence, preview your card and choose whether to show elapsed time. The launcher can show the LARP badge with **Preparing shaders** or **Playing Grand Theft Auto VI**. A 20-second test is available with the game closed. Mission names, locations and room counts require reliable runtime data.

To try co-op, both players launch a preset with a compatible **Menyoo** version. The host creates a room in Menyoo’s **Online** menu and shares the full invite. The guest pastes it in the same menu. Discord sharing is optional. Two-PC gameplay and friend-visible Discord presentation are still awaiting independent confirmation. [Discord settings and version-specific co-op steps](docs/native-social.md)

## Ultrawide and runtime compatibility

To play at **1280×720**, select a named preset on **Home**, open **Edit preset**, choose **1280x720**, then **Save & launch**. Resolution takes effect when the game starts. **Last played** recalls the settings used for the previous launch. In borderless mode Windows can continue to show your desktop resolution. On LarpCity the runtime output lists the game’s swap-chain size and the monitor size separately.

Choose **Home → Edit preset**, set the resolution to **3440×1440** or a supported custom size, and select fullscreen or borderless. Check the result in-game because runtime support varies.

![Ultrawide gameplay at the docks, shared by rojoross](https://github.com/user-attachments/assets/fc9f9f0d-67e2-4749-8acd-5cc76cc49c98)

Screenshot by **rojoross**, using Launcher 0.5.3 and LarpCity 1.2.4 in fullscreen. [All six screenshots and test notes in issue #2](https://github.com/ughhlarpers/larp-launcher/issues/2#issuecomment-7496241435)

## Screen guide

Browse the Home, setup, preset, Library and Settings screens at full size. [Windows 0.8.1 gallery](docs/rc-080-gallery/README.md) · [Historical 0.7.2 screen guide](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/README.md#screen-guide)

## Source, imports and verification

The Windows executable is unsigned. To check a download, compare `Get-FileHash .\LarpLauncher.exe -Algorithm SHA256` with the checksum for the same release. The verification record identifies the exact files and scan results. If security software flags a file, include its filename, detection name and release version when reporting it. [0.8.1 checksums](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/SHA256SUMS.txt) · [0.8.1 verification](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.1/VERIFICATION.txt) · [Security history](SECURITY-REVIEW.txt) · [Report an issue](https://github.com/ughhlarpers/larp-launcher/issues)

To build the Windows launcher yourself, check out **v0.8.1** and run `build.cmd`. The tagged source includes the standalone PowerShell launcher, the optional NVIDIA profile and its manual instructions. [0.8.1 source](https://github.com/ughhlarpers/larp-launcher/tree/v0.8.1) · [Reviewed runtime sources](docs/runtime-sources.md) · [PowerShell source](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.1/Launch-Larp.ps1) · [NVIDIA profile guide](optional/nvidia/README.md) · [Linux preview](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0-linux-preview.1)

Community checkpoints include their own credits and license. Menu artwork comes from the loading-screen collection shared by **@mnm345x**. [Save credits](saves/CREDITS.md) · [Artwork collection, part one](https://x.com/mnm345x/status/2127394306294206635) · [Part two](https://x.com/mnm345x/status/2127394323335438377)
