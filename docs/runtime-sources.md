# Maintaining the tested Windows build catalog

The native launcher lists gameplay-tested versions in Library. Hardware recommendations require evidence for the chosen GPU, driver, CPU, RAM, Windows version and resolution. Existing installations can keep their current runtimes offline.

During first-time setup, **Show install-tested builds for this graphics card** lets someone deliberately choose a package built for their GPU vendor whose archive and installation have been checked. The chooser identifies the missing gameplay evidence. These versions require manual selection and never become automatic updates on the strength of an installation check alone. Packaging a build for Radeon or GeForce does not establish its performance on a particular card.

**Use an existing runtime** accepts a local `larp.exe` from a reviewed release, including on a system with no matching GPU evidence. Setup checks the executable, then copies only the files in the exact reviewed package manifest into a new launcher-managed build folder. Existing managed versions are kept in place. Extra local files, mods, saves, and shader caches are outside the copy list. If a required file changed, setup reports the affected filename and drops the incomplete copy.

## Review a package

Confirm the canonical repository with the maintainer. Add or update its stable source ID in [SourceCatalog.tsv](../SourceCatalog.tsv). An ordinary release on a known host still needs an exact package review. Windows currently supports the full LarpCity, DILIH, larp-amd and DelusionFix portable layouts. Add and test a small installer for a new layout before admitting the first release using it.

Run [check-runtime-source.py](../tools/check-runtime-source.py) against the official release tag and asset. Record the published archive digest, exact byte length and extracted runtime digest. Scan the ZIP and its contents and inspect the package helpers. Add a row in [TestedBuilds.tsv](../TestedBuilds.tsv) with the source ID, release tag, GPU family, asset filename, byte length, archive SHA-256 and runtime SHA-256. Retain the review record. Size, executable format and a successful scan establish different facts from gameplay.

## Test a build

Use an isolated installation, a copied save and a documented game version. Record the exact settings and observe entry into gameplay. Starting a process, reaching the loading screen, or counting FPS samples does not establish that the game was playable. In [RuntimeTrials.tsv](../RuntimeTrials.tsv), enter a `gameplay` receipt for the reviewed archive including date, GPU, dedicated VRAM (GiB, rounded), driver, OS version, CPU, rounded RAM (GiB), observed resolution, scenario, runs, completions and report reference. If resolution was not observed, use `unknown`. Such a run can establish a playable release, but cannot recommend it for 1080p or 4K. Keep personal files, IDs and paths out of evidence.

For `compared` records, repeat each build at least three times under the same protocol. Record p99 frame time in milliseconds and frames longer than 50 ms per minute. The scenario ID must identify the same title version, save/checkpoint, route, duration, API, quality, frame generation, mods, warm or cold cache, and sampling method. Use the same system and driver. Comparable batches should include all attempted runs. The picker compares completion rates first, then hitch frequency and p99. It identifies a single tested match or an inconclusive result when the evidence cannot establish a winner.

Generate the local-copy file manifest with `python tools/build-runtime-files.py <reviewed-archive-folder>`. Multiple archive folders are accepted. The generator checks the pinned archive and executable digests before recording file paths, lengths and hashes.

### DelusionFix runtime libraries

The DelusionFix 1.7.2 ZIP contains a Windows runtime and replacement shaders. Its upstream configuration downloads the Microsoft Direct3D 12 Agility SDK and SDL3 separately. Guided setup discloses an additional 35 MiB for these two downloads. It retrieves them directly from NuGet and the SDL project's GitHub release, verifies both archives and extracts three hash-checked x64 DLLs. The upstream configuration script and GPU repair utility do not run. Existing hashed import folders and pinned presets retain their identifiers. Optional DLSS, Streamline and FSR downloads are outside this install. [Upstream release](https://github.com/DelusionalWizard/Delusion/releases/tag/v1.7.2) · [Library versions, exact URLs, sizes and SHA-256 values](../RuntimeLibraries.tsv)

On December 10, 2026, the native installer downloaded all five reviewed Windows packages from their publishers and installed each into fresh temporary folders. Each installed executable matched its recorded digest. The DelusionFix ZIP matched the author's published SHA-256 and the earlier reviewed artifact. Defender reported no threats in the two supplemental library archives with engine `1.1.26110.6` and definitions `1.465.33.0`. These were installation and file checks. They do not measure GPU-specific performance. [Earlier runtime scan record](SCAN-RESULTS-0.7.0.txt)

The launcher reads the tables from its executable. Downloads go to the pinned upstream asset. The installer verifies bytes, SHA-256, package layout and runtime binary before moving a new version into place. To withdraw a package from all new installs, remove its archive and gameplay rows, regenerate the local-copy manifest and ship a launcher update.

## Rehearse the update

Run the regression checks against the exact native build:

```powershell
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
