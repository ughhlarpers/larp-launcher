# Pipeline cache compatibility
Reviewed 2026-12-11 for the Windows launcher.

Repeated runs of the same build keep its effective cache directory. Cache reuse across an upgrade is separate from gameplay testing. A compatible pipeline file can still miss because the selected adapter, driver, pipeline inputs, replacement shaders, or runtime changed. Reuse never guarantees zero compilation or a specific startup time.

## Verified update evidence

| Family | Evidence and limits |
| --- | --- |
| VODKA, native Windows NVIDIA | [0.5.4](https://github.com/skuza-oss/vodka/releases/tag/v0.5.4) documents compiled cache reuse from 0.5.3. [0.5.5](https://github.com/skuza-oss/vodka/releases/tag/v0.5.5) documents reused pipeline blobs from 0.5.4, with one-time retranslation and rebuilding changed pipelines. The [0.5.5 warm-manifest source](https://github.com/skuza-oss/vodka/blob/v0.5.5/crates/larp-gpu/src/pipeline/manifest.rs#L1-L31) ties that index to an exact effective runtime configuration; do not copy it. |
| MiniXS, native Windows AMD/NVIDIA | [2.1.2](https://github.com/Androtim/MiniXS/releases/tag/v2.1.2) documents preserving the prior cache. [Tagged blob code](https://github.com/Androtim/MiniXS/blob/v2.1.2/crates/larp-gpu/src/pipeline/blobs.rs) keeps driver and adapter identities in the native blob namespace. Preserve the whole namespace rather than making one vendor read another vendor's files. |
| LarpCity, native Windows NVIDIA/AMD | [1.3.0 release notes](https://git.gtahub.st/gamingwithhomie69/larpcity/releases/tag/v1.3.0) report one-time shader retranslation when upgrading from 1.2.x, even when older cached files are retained. The no-rebuild NVIDIA RC-to-final example does not establish compatibility for all versions; newer AMD RCs have their own rebuild notes. |
| DILIH, native Windows NVIDIA | [1.3](https://github.com/RicerBoy/DropItLikeItsHot/releases/tag/v1.3) offers bringing prior shaders while still doing first-run preparation. [1.3.1](https://github.com/RicerBoy/DropItLikeItsHot/releases/tag/v1.3.1) is a candidate for more targeted validation, not proof of compatibility for every shader/configuration. |
| iceboerg larp-amd | [4.6.1](https://github.com/iceboerg00/larp-amd/releases/tag/amd-4.6.1) documents a Windows shader-cache carryover from 4.6 distinct from Proton's recompile. This is not proof that every native pipeline is reusable or that the older binary is reviewed by LARP Launcher. |
| DelusionFix | [1.7.2](https://github.com/DelusionalWizard/Delusion/releases/tag/v1.7.2) distinguishes reuse from 1.7.1 from an expected one-time rebuild when coming from 1.7.0 or earlier. There is no reviewed older binary in the launcher catalog for this pair. |
| Leonida AMD/NVIDIA and legacy Codeberg | Do not mix AMD and NVIDIA engines. An archive reissue with identical installed files is not a new engine that requires migration. No distinct compatible pair was verified. |

Do not use a publisher's silence as compatibility evidence. Existing shared or custom cache paths are not imported into managed version directories or reset. Never move original files, write to the old cache, merge unrelated forks, import native files into Wine/Proton, import debug/PIX blobs, or copy executable-specific warm manifests, shader caches, settings, saves, game files, or driver caches. A missing or ineligible source falls back to ordinary game startup.