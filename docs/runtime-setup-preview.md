# Runtime setup preview (Windows)

Open Library → Publisher updates, select VODKA, and choose VODKA runtime setup. The preview covers the verified VODKA 0.5.4 engine from skuza-oss/vodka. The Runtimes screen is available for already-installed 0.5.4 copies; it is not part of automatic publisher updates.

- Direct3D 12 Agility SDK and SDL3 are core prerequisites. The existing installer already supplies their engine files; setup can check and add missing notices.
- DLSS, Ray Reconstruction, Streamline, FidelityFX, XeSS, MFG-Unlocker and DLSS INT8 are separate components. Ray Reconstruction and the third-party MFG and INT8 downloads are not preselected. Installed files do not enable frame generation or alter graphics settings by themselves.
- The nine component definitions use the checksums and locations from the VODKA v0.5.4 runtime manifest (skuza-oss/vodka, 901ec6c, scripts/get-runtimes.ps1). Packages come from the component publishers, not our repository. We verify archive and file hashes and do not run the upstream installer. A mismatch or different existing file stops that component instead of replacing it.
- The preview does not touch system GPU profiles, HAGS, pagefile, startup tasks, game files, saves or mods. VODKA's PC Setup is a separate feature. Keep the shader-heap fix opt-in and check the effective profile for the engine name before and after.
- The installer and launch-path checks do not establish DLSS or frame-generation performance. Test RTX 30-series 2x and RTX 40-series native FG separately after an FG-off control. Validate INT8 separately.

## Extending this to the other builds

Reuse the download, verification, staging and status UI. Add versioned profiles, not a global DLL pack. Each profile needs the engine name/hash, OS and GPU backend, publisher-pinned SDK files and their exact destinations, and any documented per-launch environment settings. Leave working DLLs, configs and mod folders alone.

- LarpCity and DILIH: inspect the exact Windows FULL/UPDATE packages for their bundled Agility and SDK ABI. Fill only missing compatible components; check the NVIDIA shader profile for the actual engine.
- larp-amd and DelusionFix: discover the AMD-compatible SDKs and configuration from their pinned releases. larp-amd already has FSR, DLSS and XeSS path handling. Avoid offering NVIDIA software to an AMD-only machine.
- MiniXS: verify its self-contained engine layout separately. Do not copy VODKA's replacement shaders or assume missing optional SDKs are mandatory.
- Leonida: keep its NVIDIA and AMD engine, Agility, options and shaders separate. Treat larp-nv.exe and larp.exe as distinct.
- Linux/Proton: keep its prerequisite flow separate. Do not offer Windows PC tuning.

For every new profile, test fresh install, existing installs with different files, checksum mismatch, repeated install, non-target runtimes, and actual feature activation. Preserve the current mods and presets and do not publish gameplay or performance claims from a package-only test.
