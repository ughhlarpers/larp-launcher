# LARP Launcher

LARP Launcher is a portable Windows app for playing your own game files with a LARP runtime. Keep three named presets so you can switch builds, mods or graphics settings and get back to your last setup with **Play**. **You supply the complete game folder.**

| Choose your download | What you get |
| --- | --- |
| [Windows stable · 0.7.2](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.7.2) | The stable launcher with preset tiles and mod hotkeys. [0.7.2 manual and screenshots](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/README.md) |
| [Windows prerelease · 0.8.0-rc.2](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.8.0-rc.2) | The new Home, Library and Settings screens, guided setup, optional quick tour, custom artwork and opt-in Discord activity. [Verification record](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0-rc.2/VERIFICATION.txt) |

![Home ready to play with the Weekend drive preset, LarpCity 1.3.0, Menyoo and x3GPS](docs/rc-080-gallery/home-ready.png)

[First launch](#first-launch-on-windows) · [Upgrade](#upgrading-an-existing-installation) · [Mods and hotkeys](#mix-a-trainer-menu-and-add-ons) · [Discord and co-op](#discord-activity-and-co-op) · [Screenshots](#screen-guide)

## First launch on Windows

These steps follow **0.8.0-rc.2** on Windows x64 with .NET Framework 4.8.

1. Download **LarpLauncher.exe** from the prerelease and put it in a writable folder you intend to keep.
2. Open it and choose **Set up game**. Select the folder that contains your own `game_scarlett_master.exe` and its `data` folder.
3. On **Choose a build**, check the GPU and select a runtime. If the list is empty, choose **Show builds with installation tests only**. These packages passed install checks. Gameplay performance on your particular card may still be untested.
4. On **Review and finish**, check the build and download size, then choose **Finish setup → Play**. NVIDIA users can open **Optional graphics setup** here. If you choose to install Profile Inspector, the launcher finds it after WinGet finishes and asks separately before applying the driver profile.
5. When you’re done playing, save in the game, press **Alt+Tab**, and choose **Close game** on Home. The launcher requests a normal exit. If the game is still running after eight seconds, it asks before forcing it closed.

The **Quick tour** takes you through the three main screens. Skip it whenever you like, or reopen it from **Settings → Quick tour**. [Illustrated setup guide](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.0-rc.2/docs/black-glass-preview.md)

## Upgrading an existing installation

Close the game and launcher. To try the prerelease alongside your working version, **copy your portable launcher folder and replace only `LarpLauncher.exe` in the copy**. Keep its `profile`, runtimes and mod folders. Open the copy and check the last-played setup and your three presets. To keep new gameplay progress and shaders isolated too, point the copy at a copy of your saves and a separate cache before you play. Copied settings can still refer to the originals.

We tested upgrades from **0.7.2** and **0.8.0-rc.1**. All three named presets and the last-played mod resolved to the same launch configurations. The 12 save files checked kept their contents and timestamps. [Public-download and upgrade tests](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0-rc.2/VERIFICATION.txt)

## Find it in the launcher

| I want to… | Where to go in rc.2 |
| --- | --- |
| Replay my last setup or change presets | **Home → Preset**. Choose **Last played** or one of your three named slots. **Edit preset** lets you pin a build and save its mod, controls and resolution. |
| Install a runtime or give it its own shader cache | **Library → Tested builds** for downloads or **Installed builds** for a build’s cache option. Guided Setup can also recognize a supported local runtime. |
| Install mods for a particular build | **Library → Mods**. Select the installed build first, then choose the mod. |
| Use my screenshot as the Home background | **Settings → Change artwork**. Choose an image, drag to frame it, adjust the zoom and apply. |
| Manage a player, save backup or debug checkpoint | **Settings → More settings → Players** or **Saves**. Choose the correct player before exporting, importing or restoring progress. |
| Warm up, inspect storage or share a crash log | **Settings → More settings → Tools**. Warm-up starts a game session. Offline pipeline preparation requires a compatible build and recordings. Review any crash archive before sharing it. |

The rc.2 catalog includes reviewed Windows packages from LarpCity, DILIH, larp-amd and DelusionFix. LarpCity publishes on its own server. Each catalog entry identifies the release, GPU family, file size and checksums. [Package list for rc.2](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.0-rc.2/TestedBuilds.tsv) · [Official LarpCity releases](https://git.larpcity.xyz/larpcity/larp/releases)

## Back up, restore, or try a checkpoint

Save and close the game. In **Settings → More settings → Saves**, check the active player, then choose **Export saves** to make a ZIP you can keep or **Import saves** to bring one back. **Debug saves** downloads an individual community checkpoint when you choose it. After trying checkpoints, use **Restore previous saves** to return to the progress the launcher set aside. [Saves screen](docs/rc-080-gallery/saves.png) · [Checkpoint credits and license](saves/CREDITS.md)

**More settings** also includes keyboard and mouse controls, player profiles and tools for advanced graphics settings. **Stats and warm-up** shows the pipeline counts a compatible runtime reports. Sampled FPS and session lengths are useful for comparing your own presets. New scenes can still introduce shader work.

## Mix a trainer menu and add-ons

1. Open **Library → Mods** and choose the build that will run the mod. Pick a trainer menu or add-on to see its description, default controls and download or update action.
2. For a supported ZIP you already have, choose **Import mod ZIP**. The launcher checks the file against the publisher’s release metadata. This check needs an internet connection.
3. On **Home**, pick a preset and choose **Edit preset**. Use one trainer menu, such as Menyoo, Kerosene or x3Vice, with compatible add-ons. To keep a clean preset, choose **no mod** and clear its add-ons. Save the preset.

### In-game mod shortcuts

| Menu | Keyboard | Xbox controller |
| --- | --- | --- |
| Menyoo | F7 | Hold RB and press D-pad Down |
| Kerosene | F5 | Hold RB and press D-pad Left |
| x3Vice | Page Down | Check the installed mod’s controls |

The mod page and preset editor also show add-on shortcuts. Custom bindings may differ. Some mods share F5 by default, so check the assignments if two menus open together. [Full shortcut table](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/README.md#in-game-mod-shortcuts)

## Discord activity and co-op

**Settings → Manage activity** lets you opt in to Discord Rich Presence, preview your card and choose whether to show elapsed time. The launcher can show the LARP badge with **Preparing shaders** or **Playing Grand Theft Auto VI**. A 20-second test is available with the game closed. Mission names, locations and room counts require reliable runtime data.

To try co-op, both players launch a preset with a compatible **Menyoo** version. The host creates a room in Menyoo’s **Online** menu and shares the full invite. The guest pastes it in the same menu. Discord sharing is optional. Two-PC gameplay and friend-visible Discord presentation are still awaiting independent confirmation. [Discord settings and version-specific co-op steps](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.0-rc.2/docs/native-social.md)

## Ultrawide and runtime compatibility

Choose **Home → Edit preset**, set the resolution to **3440×1440** or a supported custom size, and select fullscreen or borderless. Check the result in-game because runtime support varies.

![Ultrawide gameplay at the docks, shared by rojoross](https://github.com/user-attachments/assets/fc9f9f0d-67e2-4749-8acd-5cc76cc49c98)

Screenshot by **rojoross**, using Launcher 0.5.3 and LarpCity 1.2.4 in fullscreen. [All six screenshots and test notes in issue #2](https://github.com/ughhlarpers/larp-launcher/issues/2#issuecomment-7496241435)

## Screen guide

Browse the new Home, setup, preset, Library and Settings screens at full size. [0.8.0-rc.2 screenshot gallery](docs/rc-080-gallery/README.md) · [0.7.2 screen guide](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/README.md#screen-guide)

## Source, imports and verification

The Windows executable is unsigned. The anonymously downloaded rc.2 executable matched GitHub’s SHA-256 and Microsoft Defender reported **no threats** for that file on December 10, 2026. To check your own download, compare `Get-FileHash .\LarpLauncher.exe -Algorithm SHA256` with the checksum for the **same release**. If a security tool flags the file, keep the detection name and release version when reporting it. [rc.2 checksum](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0-rc.2/SHA256SUMS.txt) · [Scan scope and test results](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0-rc.2/VERIFICATION.txt) · [Security history](SECURITY-REVIEW.txt) · [Report an issue](https://github.com/ughhlarpers/larp-launcher/issues)

For the source that matches the prerelease, check out **v0.8.0-rc.2** and run `build.cmd`. The default branch also documents the stable release. [rc.2 source](https://github.com/ughhlarpers/larp-launcher/tree/v0.8.0-rc.2) · [Reviewed runtime sources](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.0-rc.2/docs/runtime-sources.md) · [PowerShell launcher at the rc.2 tag](https://github.com/ughhlarpers/larp-launcher/blob/v0.8.0-rc.2/Launch-Larp.ps1) · [Linux preview](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.5.0-linux-preview.1)

Community checkpoints include their own credits and license. Menu artwork comes from the loading-screen collection shared by **@mnm345x**. [Save credits](saves/CREDITS.md) · [Artwork collection, part one](https://x.com/mnm345x/status/2127394306294206635) · [Part two](https://x.com/mnm345x/status/2127394323335438377)
