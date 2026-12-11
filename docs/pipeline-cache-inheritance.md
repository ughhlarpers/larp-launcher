# Pipeline cache inheritance (Windows launcher)

Managed Play can seed a brand-new per-build cache from a reviewed predecessor. Existing caches are not merged or replaced. User-configured cache roots, unsupported upgrades, Wine/Proton and active sessions are intentionally not eligible.

| Family | Approved exact Windows engine upgrade | Native blob directory |
|---|---|---|
| VODKA | [0.5.3 to 0.5.4](https://github.com/skuza-oss/vodka/releases/tag/v0.5.4), [0.5.4 to 0.5.5](https://github.com/skuza-oss/vodka/releases/tag/v0.5.5) | pipelines/blobs |
| MiniXS | [2.1.1 to 2.1.2](https://github.com/Androtim/MiniXS/releases/tag/v2.1.2) | pipelines/blobs-windows-v1-(adapter)-(driver)-plain, unchanged identity |

The launcher checks exact engine hashes, filename/namespace, entry framing and size, and free disk space before exposing a fully staged destination. It excludes capture and Wine namespaces, manifest and pipeline lists, translated shaders, and all non-pipeline data. The runtime still validates the payload and rejects blobs the driver/device cannot use. The new version can still translate shaders and compile changed or missing pipelines; no startup timing improvement is guaranteed. Skip cache reuse aborts the staged copy and lets Play continue without it.

Add another pair only with exact trusted binaries and primary-source format/reuse evidence. Test fixtures can verify transfer semantics without claiming gameplay or runtime cache-hit results.

- [VODKA 0.5.5 native blob format and validation](https://github.com/skuza-oss/vodka/blob/v0.5.5/crates/larp-gpu/src/pipeline/blobs.rs)
- [MiniXS 2.1.2 device/driver namespace and validation](https://github.com/Androtim/MiniXS/blob/v2.1.2/crates/larp-gpu/src/pipeline/blobs.rs)
