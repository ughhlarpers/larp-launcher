# VODKA 0.5.4 Play parity (introduced in LARP Launcher 0.8.6)

Reference: VODKA 0.5.4 at 901ec6c, launcher/src-tauri/src/process.rs
(prepare_command and Output::lines). Ported the behavior, not the Rust implementation.

The exact known VODKA engine uses its final executable directory, including
preset/mod redirection. Its own replacement shader folder is selected unless
the user already configured an override. Optional runtime paths can come from
the verified base engine's installation; existing overrides are preserved.
This does not enable DLSS or frame generation, change shader driver profiles,
or silently install optional DLLs.

Settings > Tools & diagnostics > Open VODKA startup log opens the most recent bounded
local startup log. Reads both streams. The log can include local file paths;
review it before sharing. Loaded components and actual evaluation still need
a real launch check; the readiness badge only verifies pinned core files.