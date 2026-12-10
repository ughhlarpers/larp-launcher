# Guided Setup for Windows 0.8.0

## First launch

1. Put [LarpLauncher.exe](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0/LarpLauncher.exe) in its own writable folder and open it. The optional **Quick tour** shows where to find presets, mods and settings.
2. Choose **Set up game → Choose game folder**. Select your own game folder containing `game_scarlett_master.exe` and its `data` folder. Choose **Next**.
3. Under **Choose a build**, confirm your graphics card and choose a runtime. If the list is empty, select **Show builds with installation tests only** to see reviewed packages for your GPU. Choose **Next**.
4. Review the build and download size, then choose **Finish setup**. Choose **Play** on Home when you’re ready. To revisit setup, open **Settings → Review setup**. [Illustrated walkthrough](docs/black-glass-preview.md#first-launch-and-upgrades)

## Optional NVIDIA profile

On **Review and finish**, choose **Optional graphics setup**. The launcher checks for NVIDIA Profile Inspector. If needed, choose **Install Inspector** and wait for **Inspector found on this PC**, then **Next**. Review the affected applications and choose **Apply cnf profile** only if you want that driver setting. Inspector shows the import result. **Skip** returns to game setup. You can also import the optional ZIP manually. [Profile details and removal](optional/nvidia/README.md) · [Manual NVIDIA ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0/nvidia-profile.zip)

## Upgrade

Save and close the game, then close the launcher. Replace only `LarpLauncher.exe` in the folder containing your working launcher. Keep the existing `profile` and installed build and mod folders. Open the new executable and select your preset on Home. For an optional side-by-side install, copy that folder first and replace the executable in the copy. Separate save and shader-cache paths before testing gameplay in isolation.

## Other versions and downloads

The optional PowerShell ZIP supports command-line setup. The stable release page includes hashes and verification for the published files. For an older launcher, use the guide tagged for that version. [0.8.0 release](https://github.com/ughhlarpers/larp-launcher/releases/tag/v0.8.0) · [PowerShell ZIP](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0/larp-launcher-script.zip) · [Checksums](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0/SHA256SUMS.txt) · [Verification](https://github.com/ughhlarpers/larp-launcher/releases/download/v0.8.0/VERIFICATION.txt) · [Historical 0.7.2 guide](https://github.com/ughhlarpers/larp-launcher/blob/v0.7.2/GUIDED-SETUP.md)

