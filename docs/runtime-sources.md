# Maintaining the tested Windows build catalog

The native launcher lists reviewed packages for the detected hardware in Library, labeled by the level of testing completed. Hardware recommendations require evidence for the chosen GPU, driver, CPU, RAM, Windows version and resolution. Existing installations can keep their current runtimes offline.

During first-time setup, **Show install-tested builds for this graphics card** lets someone deliberately choose a package built for their GPU vendor whose archive and installation have been checked. The chooser identifies the missing gameplay evidence. These versions require manual selection and never become automatic updates on the strength of an installation check alone. Packaging a build for Radeon or GeForce does not establish its performance on a particular card.

**Use an existing runtime** accepts a local engine executable (larp.exe, larp-nv.exe, MiniXS.exe or vodka.exe) from a reviewed release, including on a system with no matching GPU evidence. Setup checks the executable, then copies only the files in the exact reviewed package manifest into a new launcher-managed build folder. Existing managed versions are kept in place. Extra local files, mods, saves, and shader caches are outside the copy list. If a required file changed, setup reports the affected filename and drops the incomplete copy.

## Publisher update notices

The Windows launcher's **Library → Publisher updates** checks the release feeds for the seven catalog publishers. LarpCity and Leonida each have separate NVIDIA and AMD entries. The first check runs when the launcher is idle. Checks repeat every six hours, or after fifteen minutes if a publisher could not be reached. **Refresh publishers** runs a manual check. While a game is running, these checks pause.

When a publisher replaces its reviewed download or publishes a new stable Windows version, the player can open its release notes. Installing a newly published file requires a reviewed catalog entry. The package checker verifies the full SHA-256 at download time even when the publisher feed provides only a filename and length. Automatic installation uses the selected build family, GPU channel and gameplay records. The publisher a player last browsed has no effect on that choice.

## Review a package

Confirm the canonical repository with the maintainer. Add or update its stable source ID in [SourceCatalog.tsv](../SourceCatalog.tsv). An ordinary release on a known host still needs an exact package review. Windows also supports single-executable MiniXS releases, VODKA ZIPs and individual engines from the Leonida bundle. Add and test a small installer for a new layout before admitting the first release using it.

Run the package checker against the official repository, tag and exact asset name. Use `--defender` on Windows to scan the download and, for ZIPs, every extracted file. MiniXS ships a single EXE. For VODKA, specify `--runtime vodka.exe`. For Leonida, run it once per engine with `--runtime "LEONIDA LARP CITY ALL-IN-ONE/larp/bin/larp-nv.exe"` or `--runtime "LEONIDA LARP CITY ALL-IN-ONE/larp/bin/larp.exe"`. Keep the report with the release review. [Package checker](../tools/check-runtime-source.py)

Inspect the package helpers before adding its source ID, release tag, GPU family, asset filename, byte length, download SHA-256 and runtime SHA-256 to the catalog. The checker reports the executable format, integrity and scan result. Gameplay requires a separate trial. [Reviewed packages](../TestedBuilds.tsv)

### Native mod folders

DILIH 1.2.4.2, 1.3 and 1.3.1, LarpCity 1.3.0, larp-amd 4.6.1, DelusionFix 1.7.2, MiniXS 2.1.1 and Leonida 1.3 AMD use the package layout for x3GPS, Meritline and x3Vice. VODKA 0.5.2 uses the adjacent layout. The two Leonida engines come in the same ZIP and have separate capability records. [DILIH loader](https://github.com/RicerBoy/DropItLikeItsHot/blob/v1.3.1/apps/larp/src/mods.rs) · [DelusionFix loader](https://github.com/DelusionalWizard/Delusion/blob/v1.7.2/larp-src/apps/larp/src/mods.rs) · [MiniXS loader](https://github.com/Androtim/MiniXS/blob/v2.1.1/apps/larp/src/mods.rs) · [VODKA loader](https://github.com/skuza-oss/vodka/blob/v0.5.2/apps/larp/src/mods.rs)

On an unverified runtime, x3GPS and Meritline use the existing VISE bridge path and x3Vice uses its proxy. Existing installed copies keep their original loader. A bridge-based add-on needs its own preset when using Kerosene, since each supplies its own XInput DLL. Updating x3GPS to a native package carries its settings forward.

## Test a build

Use an isolated installation, a copied save and a documented game version. Record the exact settings and observe entry into gameplay. Starting a process, reaching the loading screen, or counting FPS samples does not establish that the game was playable. In [RuntimeTrials.tsv](../RuntimeTrials.tsv), enter a `gameplay` receipt for the reviewed archive including date, GPU, dedicated VRAM (GiB, rounded), driver, OS version, CPU, rounded RAM (GiB), observed resolution, scenario, runs, completions and report reference. If resolution was not observed, use `unknown`. Such a run can establish a playable release, but cannot recommend it for 1080p or 4K. Keep personal files, IDs and paths out of evidence.

For `compared` records, repeat each build at least three times under the same protocol. Record p99 frame time in milliseconds and frames longer than 50 ms per minute. The scenario ID must identify the same title version, save/checkpoint, route, duration, API, quality, frame generation, mods, warm or cold cache, and sampling method. Use the same system and driver. Comparable batches should include all attempted runs. The picker compares completion rates first, then hitch frequency and p99. It identifies a single tested match or an inconclusive result when the evidence cannot establish a winner.

Generate the local-copy file manifest with `python tools/build-runtime-files.py <reviewed-archive-folder>`. Multiple archive folders are accepted. The generator checks the pinned archive and executable digests before recording file paths, lengths and hashes.

The separate `Launch-Larp.ps1` script downloads Windows builds from LarpCity’s official release feed and verifies the publisher’s checksum. Its `runtimes` folder belongs to the script. Fork selection, per-file local imports and hardware trial labels are features of the native launcher. [PowerShell launcher](../Launch-Larp.ps1)

The native_mods column records where the reviewed engine searches for add-on DLLs. Use package for the build's top-level mods folder or adjacent for the mods folder next to its executable. Confirm the directory search and loading behavior in the matching source and published engine. Leave it unverified when there is no evidence. This controls whether a new x3GPS or Meritline install uses the native loader or the VISE bridge. An older install keeps its original layout.

### Fork-specific installation

MiniXS, VODKA and both Leonida engines each get a cache for that specific build. Their warm-up runs the selected engine. Their saves follow the active Windows player profile.

- **DILIH** supports upstream tags with two to four numeric components. Each version gets its own install folder, so an older pinned preset can still launch it. [DILIH releases](https://github.com/RicerBoy/DropItLikeItsHot/releases)
- **MiniXS** keeps the publisher's executable name and embedded shaders. The installer adds Microsoft's pinned Agility SDK. [MiniXS release](https://github.com/Androtim/MiniXS/releases/tag/v2.1.1)
- **VODKA** uses the upstream runtime, license and replacement shaders, plus verified Direct3D and SDL3 files. Its publisher supports GeForce RTX. Optional frame-generation libraries require their own setup. [VODKA release](https://github.com/skuza-oss/vodka/releases/tag/v0.5.2)
- **Leonida** v1.3 ships two engines in the same ZIP under upstream tag v1.1. The NVIDIA engine has its own executable, shaders and graphics libraries. Each engine uses its executable digest as its local file and gameplay receipt key. The launcher installs only the selected engine's reviewed files and disables the NVIDIA engine's automatic driver-profile changes. [Leonida releases](https://git.gtahub.st/LeonidaLarpCity/Leonida-Larp-City-Launcher/releases)

**Leonida downloads.** Launcher 0.8.3 installs the replacement directly from **Library → Download builds**. For anyone still using 0.8.2, the publisher replaced the original ZIP under the same tag. If the download returns 404, extract `LEONIDA-LARP-CITY-ALL-IN-ONE-v1.3-.zip` from the [v1.1 release](https://git.gtahub.st/LeonidaLarpCity/Leonida-Larp-City-Launcher/releases/tag/v1.1). In Guided Setup choose **Use an existing runtime…** and browse to `LEONIDA LARP CITY ALL-IN-ONE\larp\bin`. Select `larp-nv.exe` for NVIDIA or `larp.exe` for AMD. Already-installed Leonida v1.3 builds need no action. The replacement ZIP has a new SHA-256, but every file the launcher installs still matches the original manifest (181 NVIDIA files and 168 AMD files).

### Development verification, December 10, 2026

The Windows installer retrieved DILIH 1.3 and 1.3.1, MiniXS 2.1.1, VODKA 0.5.2 and both Leonida 1.3 engines. For each one we verified the installed executable, an offline copy and the engine's configuration command using isolated paths. Defender reported no threats in the reviewed packages and installed test files. These checks establish installation and launch-path compatibility. Each build still needs an observed gameplay trial before it can earn a recommendation.

A separate Windows fixture installed Window Title 1.2.0 with the VISE 0.3.2 loader and verified the staged plug-in, loader, settings, profiles and licenses against their published files. The Kerosene conflict test preserved the original build and both independent mod installs. Defender reported no threats in the public VISE ZIP or the staged profile with definitions 1.465.34.0. A further test installed the VISE Menu trainer from the official player ZIP, imported the same ZIP offline and selected it with Window Title in one preset. A changed ZIP of the same size was rejected. Defender reported no threats in the resulting 261-file fixture. The tests used inert game files and did not load mod code. [VISE integration guide](https://github.com/letilav0/VISE/blob/v0.3.2/docs/launcher-integration.md)

### DelusionFix runtime libraries

The DelusionFix 1.7.2 ZIP contains a Windows runtime and replacement shaders. Its upstream configuration downloads the Microsoft Direct3D 12 Agility SDK and SDL3 separately. Guided setup displays the combined size for these two downloads. It retrieves them directly from NuGet and the SDL project's GitHub release, verifies both archives and extracts three hash-checked x64 DLLs. The upstream configuration script and GPU repair utility do not run. Existing hashed import folders and pinned presets retain their identifiers. Optional DLSS, Streamline and FSR downloads are outside this install. [Upstream release](https://github.com/DelusionalWizard/Delusion/releases/tag/v1.7.2) · [Library versions, exact URLs, sizes and SHA-256 values](../RuntimeLibraries.tsv)

On December 10, 2026, the native installer downloaded the five Windows packages in the original 0.8.1 catalog from their publishers and installed each into fresh temporary folders. Each installed executable matched its recorded digest. The DelusionFix ZIP matched the author's published SHA-256 and the earlier reviewed artifact. Defender reported no threats in the two supplemental library archives with engine `1.1.26110.6` and definitions `1.465.33.0`. These were installation and file checks. They do not measure GPU-specific performance. [Earlier runtime scan record](SCAN-RESULTS-0.7.0.txt)

The launcher reads the tables from its executable. Downloads go to the pinned upstream asset. The installer verifies bytes, SHA-256, package layout and runtime binary before moving a new version into place. To withdraw a package from all new installs, remove its archive and gameplay rows, regenerate the local-copy manifest and ship a launcher update.

## Rehearse the update

Run the regression checks against the exact native build:

```powershell
.\tools\Test-RuntimeFeed.ps1 -Launcher .\dist\LarpLauncher.exe
.\tools\Test-CuratedBuilds.ps1 -Launcher .\dist\LarpLauncher.exe
.\tools\Test-CuratedBuilds.ps1 -Launcher .\dist\LarpLauncher.exe -DownloadForGpu nvidia
.\tools\Test-CuratedBuilds.ps1 -Launcher .\dist\LarpLauncher.exe -LocalRuntime "C:\path\to\installed\larp.exe"
```

Copy an older installation, try the new launcher with its existing presets, and verify explicit install, interrupted download, missing evidence, no matching GPU, and rollback. A new release of the same fork needs a new archive record and test result. Completed tests for another version or differently named ZIP cannot be inherited.

## LarpCity migration and December 10 checks

The project identifies `git.larpcity.xyz/larpcity/larp` as its official repository. Its stable v1.3.0 tag points to `f2d29fea48a920b608c2e750d25ebfe06e0288c2`, also found on the former GitHub repository. The Windows release identifies a separate AMD source commit. The development catalog uses the official host; the Codeberg entry is labeled as an archive. [Project notice](https://larpcity.xyz/) · [Official v1.3.0 release](https://git.larpcity.xyz/larpcity/larp/releases/tag/v1.3.0)

On December 10, 2026, Defender reported no threats in the four stable v1.3.0 Windows FULL and UPDATE ZIPs, two source snapshots, and their extracted contents. The four Windows ZIPs and their runtime executables matched the published SHA-256 values. The source snapshot hashes were calculated locally. The record gives exact filenames, commit IDs and digests. It covers the scanned bytes; a later release or separately downloaded mod needs its own review. [Scan details and hashes](SCAN-RESULTS-larpcity-v1.3.0.txt)

We also checked the source on the `main` branch at commit `dd35cab6e9cf743085a9e9ea82806a4a6f2e0303` on December 10. The 9,947,160-byte source ZIP had local SHA-256 `a7a46849460509626a597e132f59dc5c723e11c892519be911ec1aaa842e6020`. Defender reported no threats in the archive or the extracted tree of 611 files, with engine `1.1.26110.6` and definitions `1.465.33.0`. This source check did not build or run a binary from that commit. [Exact source revision](https://git.larpcity.xyz/larpcity/larp/commit/dd35cab6e9cf743085a9e9ea82806a4a6f2e0303)

The upstream Windows package includes an optional administrator batch file that can change Defender’s exclusion for a pipeline-cache directory. Its migration helper can move a previous cache and copy settings. The runtime’s optional NVIDIA shader-heap action can request elevation to change the driver profile for the named executables. None of those actions is required for the package check above or was run in the scan. [Upstream package helpers](https://git.larpcity.xyz/larpcity/larp/src/tag/v1.3.0/docs/launchers) · [NVIDIA profile action in source](https://git.larpcity.xyz/larpcity/larp/src/commit/f2d29fea48a920b608c2e750d25ebfe06e0288c2/crates/larp-hle/src/settings/extra.rs)

In a separate install-only test, the development PowerShell client installed NVIDIA v1.3.0, AMD v1.3.0 and the AMD v1.3.1-rc.3 preview into a temporary directory. Defender reported no threats in that script and those extracted installs using engine `1.1.26110.6` and definitions `1.465.33.0`. The test stopped before starting the game. The separate Linux preview continues to use its bundled runtime.
