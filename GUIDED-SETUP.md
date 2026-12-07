# Guided setup for Windows
Extract the full ZIP into its own writable folder and open LarpLauncher.exe. Choose **guided setup**, pick the folder containing your own game_scarlett_master.exe, confirm the graphics card, and select **check setup**. Review the download and click **finish setup**, then **play**. Runtimes install alongside the launcher. This version keeps its launcher profile, game data and shader cache in its own profile folder by default. An existing save can be imported through Settings.

**Optional tools and driver setup** opens a separate screen. Choosing a tool and confirming starts Windows Package Manager with the named package. Rustup and the Visual Studio C++ workload are only needed when building a runtime from source. For a machine with Build Tools already installed, use Modify in Visual Studio Installer to add missing components. The source build instructions show how to check the x64 shader compiler.

NVIDIA users can install Profile Inspector and explicitly import the supplied cnf profile. Export existing custom profiles first. The driver profile applies to both executable names across installations. Windows graphics preferences are set separately in the Windows Settings screen. See optional/nvidia/README.md for the setting and removal steps.

The launcher verifies runtime downloads against the release SHA-256 digest. Windows handles installer permissions. If security software flags a file, record its filename, version, action and detection name from Protection History.

**Launch presets:** the three home-screen slots start on recommended. Click a slot to play, or right-click it (keyboard: Shift+F10) to edit its name, resolution, display mode, console and controls. Recommended leaves those choices to LARP and the game's saved settings. Save stores the slot; Save & launch also starts the game. Reset followed by Save clears only that slot's choices. The ordinary Play button still uses Settings.

**Main-screen stats:** pipeline preparation displays job counts and a final ready/reused, skipped and missing-record summary when supplied by the runtime. Warm-up shows activity until the runtime reports its queue counts or readiness. Cache totals count files across on-disk variants. Tracked play time includes loading and menus for regular Play launches. FPS lows and highs come from one-second window-title samples. Hover over play time for the last five completed sessions. History stays in profile/play-history.json.

