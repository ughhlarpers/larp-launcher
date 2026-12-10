# Windows 0.8.0 launcher guide

**Home** opens the last-played configuration. Choose a named preset in the bottom bar to switch builds, menus or controls. **Edit preset** shows the choices before you save. During play, save your progress, switch to the launcher with **Alt+Tab**, then choose **Close game** on Home. The launcher requests a normal exit. If the game is still open after eight seconds, you can choose whether to force it closed. **Return to game** brings the game window back to the front.

## First launch and upgrades

**Quick tour** walks through Home, Library and Settings. You can go straight to **Set up game** or **Play**. Choose **Skip** or **Done** to dismiss the tour for this portable profile. Open **Settings → Quick tour** to see it again.

![Quick tour on Home with the preset selector visible](screenshots/rc-080-quick-tour.png)

1. Extract or place the standalone Windows launcher in a writable folder.
2. Open **Set up game**. On **Game files**, choose the folder containing your own `game_scarlett_master.exe` and its `data` folder. When the launcher finds them, choose **Next**.
3. On **Choose a build**, check the graphics card and select a runtime. The launcher shows the available test evidence. You can also choose a supported runtime already on your PC. Choose **Next** to review.
4. On **Review and finish**, check the game folder, build and any download details. Choose **Finish setup** to return to Home, then **Play**. Keep each runtime and the portable `profile` folder beside the launcher.

If no build appears for your GPU, **Show builds with installation tests only** lists packages the launcher can install and check. Their gameplay performance on your hardware is still unverified.

![First launch with the game folder step open](screenshots/rc-080-game-setup.png)

**Optional graphics setup** is on the review screen. On NVIDIA, the launcher checks for Profile Inspector. If it finds a copy, choose **Next**. Otherwise, choose **Install Inspector** and wait for **Inspector found on this PC**, then **Next**. Review which applications the driver profile affects before choosing **Apply cnf profile**. Inspector displays the import result. Return to the launcher and choose **Done**. You can also choose **Skip** to continue game setup. Windows graphics preferences have their own optional button.

![Optional NVIDIA setup with Install Inspector and Skip available](screenshots/rc-080-nvidia-setup.png)

**Upgrade in place.** Save, close the game and launcher, then replace only `LarpLauncher.exe` in your existing portable launcher folder. Leave `profile`, runtimes, saves and mods in place. Open the replacement and check your last-played setup and presets. [Download the stable executable](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0/LarpLauncher.exe)

**Optional side-by-side test.** Copy your portable installation first and replace the executable in the copy. For isolated gameplay, select a separate save directory and shader cache before playing. Copied settings can still point at the originals.

## Builds, mods and artwork

- **Library** manages installed builds and reviewed downloads. Choose the target build before installing a mod. Presets can combine one trainer menu with compatible add-ons.
- **Import mod ZIP** checks the selected package against the mod publisher’s release metadata. It requires an internet connection for that check. The installer verifies the original bytes with SHA-256 before staging them. An unsupported or changed package gets an explanation.
- **Settings → Change artwork** accepts a built-in scene or a local PNG or JPEG. Drag to frame it, adjust zoom, then apply. The screenshot stays on the PC.

## Discord activity

Open **Settings → Manage activity**, turn on **Share game activity on Discord** and choose **Save settings**. The LARP badge appears with **Preparing shaders** during an explicit warm-up or offline preparation, and **Playing Grand Theft Auto VI** during play. The optional timer starts fresh when warm-up releases input to the game. With the game closed, **Share a 20-second test** sends a temporary card with the badge. Public visibility also depends on the player's Discord activity privacy settings. [Discord activity-sharing guide](https://support.discord.com/hc/en-us/articles/7931156448919-Activity-Sharing-on-Discord-FAQ)

## Playing co-op with Menyoo

Both players choose a preset with Menyoo enabled. In the game, the host opens Menyoo and creates a room under **Online**. The guest copies the host’s entire invite and pastes it into Menyoo. Discord activity can stay off. [Host and join instructions](native-social.md#host-or-join-a-menyoo-room)

## Validation

The Windows upgrade test compared three existing presets and last-played against the previous launcher using copied data. Runtime and mod executables, arguments, working directories and launch environment matched. Opening and closing the copy preserved the exact settings, presets, recent play and play-history files.

Five reviewed Windows packages installed into fresh test folders. A modified shader or mismatched package failed verification. On the test PC, LarpCity 1.3.0 started from Home at a requested 1920 × 1080. That run and the supported installation checks establish no cross-build FPS ranking. [Package receipts and evidence requirements](runtime-sources.md)

The real Discord desktop client acknowledged both the temporary activity and its removal. A second-account profile check, two-PC multiplayer playtest and comparative GPU benchmarks remain open.
