# Linux quick start

Extract **larp-launcher-linux-x86_64.tar.gz** to a folder you own and run `./larp-launcher.py` inside it. The archive includes the launcher, the LARP 1.0.10 prewarm runtime and 11 optional saves for debugging. Supply your own compatible game files.

You need an x86-64 Linux desktop with working Vulkan graphics and Python 3 with Tk (often packaged as `python3-tk` or `python3-tkinter`). Run from a terminal if the desktop opens the Python file as text. Choose the runtime under **launch with**.

## LARP via Proton

This is the default for existing installations. Install [umu-launcher](https://github.com/Open-Wine-Components/umu-launcher) with `umu-run` on PATH. The first launch needs internet so umu can provision Proton and its Steam runtime.

1. Browse to your game executable. The runtime field defaults to the bundled `runtime/larp.exe`. You can select a different extracted LARP runtime.
2. Choose the resolution and window mode and select **play**. **Warm up** starts the game early and watches its startup pipeline queue. **Prepare pipelines** replays previous recordings with the bundled runtime without starting the title.
3. **Open session log** shows the latest run. Closing the launcher leaves the game running. Close the game before replaying pipelines or importing saves.
4. **Debug saves** imports a bundled save for title 7952987A and backs up the current saves alongside it.

Default locations are `~/.local/share/larp-launcher` for the Proton prefix, saves and session log, `~/.cache/larp-launcher` for compiled data and `~/.config/larp-launcher/settings.json` for preferences. The launcher respects the corresponding XDG directory overrides. The underlying Windows runtime runs through Proton. Graphics and title compatibility depend on the GPU, driver and Proton version. This Linux preview covers the features above. The Windows launcher contains the advanced editors, build installer and runtime download manager.

## VIctory-xmem

1. Choose **VIctory-xmem**. If this is your first time, click **install guide** for the project's instructions. Install Flatpak and follow the instructions from your VIctory checkout to install Xmemlauncher for your Linux user. The installer checks the published bundle against its SHA-256. [Official install guide](https://github.com/lobomfz/VIctory-xmem/blob/HEAD/launcher/README.md) · [Official Flatpak release](https://github.com/lobomfz/VIctory-xmem/releases/tag/xmemlauncher-latest)
2. Click **open Xmemlauncher** to configure the checkout, build and game files. Once setup is complete, close that window and click **play** here. This uses the upstream shortcut `flatpak run --user io.github.tim_van_oudheusden.Xmemlauncher --play`. It uses Xmemlauncher's saved repository, Nix and Gamescope choices.
3. VIctory keeps its own progress under `local/data/` in its checkout by default. Switching back to **LARP via Proton** brings back that runtime's resolution, cache and save controls. You can check **open session log** after a launch with either runtime. [VIctory save locations](https://github.com/lobomfz/VIctory-xmem/blob/HEAD/tools/backup-saves.sh)

[Corresponding source for the bundled runtime](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.4.0/larp-1.0.10-prewarm-source.zip). See `runtime/LICENSE` and `saves/CREDITS.md` for upstream notices.
