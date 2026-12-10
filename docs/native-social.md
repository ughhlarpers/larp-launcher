# Discord activity and Menyoo co-op

Open **Settings → Manage activity**, turn on **Share game activity on Discord**, then choose **Save settings**. Sharing starts off. Each launcher copy keeps its choices in its own profile. Viewing the local preview is private.

| What you do | What appears on Discord after you opt in |
| --- | --- |
| Choose **Play** | The LARP badge and **Playing Grand Theft Auto VI** once the runtime starts. |
| Choose **Warm up** | **Preparing shaders** until the runtime says the game can accept input. The card then switches to **Playing Grand Theft Auto VI**. |
| Choose **Prepare pipelines** | **Preparing shaders** while the offline preparation process runs. The card clears when that process ends. |

**Include elapsed time** shows how long the current activity has been running. The clock starts fresh when warm-up hands control to the game. A direct Play session uses the runtime's start time, including any loading during that launch.

Choose **Save settings** to apply changes. During a session started with **Play**, sharing can be enabled at any time. To share a game you already started elsewhere, turn on sharing, save and choose **Share the running game** when the launcher finds one matching game window. Use that button once gameplay starts. The launcher checks the configured title, process and start time before sharing it.

With the game closed, **Share a 20-second test** sends **Testing Rich Presence** with the LARP badge. This button gives one-time permission even if ordinary sharing is off. Select **Stop test** or close the panel to clear it early. Your saved preference still applies to the next session.

**Waiting for a game** means no gameplay card has been sent. **Discord accepted the activity** means the desktop app acknowledged the displayed card. The panel also distinguishes an unavailable desktop app, an unanswered request and an explicit Discord rejection. Discord controls where the card appears according to account privacy settings.

## Publisher setup

The official Windows 0.8.1 release uses the project's registered **LARP Launcher** application. Discord supplies the application name. The card requests the same badge shown in the launcher through a public image URL pinned to a repository commit. Discord handles the image fetch. [Badge artwork](https://raw.githubusercontent.com/ughhlarpers/larp-launcher/6da5b6a2972168d1a167fdef4ca451223d8980a8/assets/larp-badge.png) · [Discord activity images](https://docs.discord.com/developers/events/gateway-events#activity-object-activity-asset-image)

On December 10, 2026 the Windows Discord desktop app acknowledged an earlier **Testing Rich Presence** card and its removal 20 seconds later. The updated badge and both session labels were tested through an isolated Discord connection. A second-account visual check of the badge is still pending.

To build with a registration, place your own application's public numeric ID in the git-ignored `discord-application-id.txt` at the repository root. Alternatively point `LARP_DISCORD_ID_FILE` to your ID text file before running `build.cmd`. An explicit path takes precedence. If the selected file is absent, the build succeeds without a registration and Settings displays **Unavailable. This build has no Discord application ID.**. When present, the ID is embedded as a resource and is readable from the executable. For a temporary local test, `LARP_DISCORD_APPLICATION_ID` overrides the embedded ID in the running test process. Use the developer portal to set the name and artwork of the application you own. Keep bot tokens and client secrets out of launcher files.

Start a regular Play session, then turn on sharing. The launcher publishes the title and optional elapsed time. It clears the activity on game exit, crash or when sharing is switched off. Closing the launcher UI during play keeps the existing session monitor alive. If Discord is closed, gameplay continues and the monitor periodically retries during the session. Publishing ends with the session. A Discord acknowledgement means the desktop client accepted the update. Visibility also depends on the player's Discord activity and privacy settings.

LarpCity v1.3.0 has no emitter for the launcher's activity reports. Its normal log describes settings, startup and frame timing. Its map-open message identifies the map UI, not the player's location. With this version, a managed session shares the activity label and optional timer. [LarpCity v1.3.0 logging](https://git.larpcity.xyz/larpcity/larp/src/commit/f2d29fea48a920b608c2e750d25ebfe06e0288c2/crates/larp-core/src/logging.rs) · [Map input handling](https://git.larpcity.xyz/larpcity/larp/src/commit/f2d29fea48a920b608c2e750d25ebfe06e0288c2/crates/larp-hle/src/mapmouse.rs)

For compatible integrations, managed Play can receive a complete JSON snapshot on the child process's stderr prefixed with `LARP_ACTIVITY_V1 `. The adapter recognizes the `gone_fishing` mission and the `vice_city` and `leonida_keys` areas, plus integer `players` and `capacity` between 1 and 128. These fields require separate opt-ins, and they expire after 90 seconds without a fresh report. The existing-package and already-running game paths can show the basic activity and timer only.

Menyoo v3.6.1 displays a session bar in-game. Its published plugin interface has no callback for the current room's occupancy and host-set capacity. The launcher leaves the Discord player count blank for this build, even with multiplayer sharing enabled. A future integration needs both values for the room the player actually joined. [Menyoo plugin interface](https://github.com/joeplenty/menyoo-dx12/blob/v3.6.1/crates/menyoo-plugin-sdk/src/lib.rs#L110-L176) · [Room protocol](https://github.com/joeplenty/menyoo-dx12/blob/v3.6.1/crates/menyoo-mp-proto/include/menyoo_mp_proto.h#L638-L656)

### Verify a registered app

1. With Discord running, opt in and start a copied test profile. Check visibility from a second consenting account.
2. Confirm the elapsed-time toggle updates the profile. Check that private preset names, rooms and file paths stay out of the activity.
3. Hide and reopen the launcher. Restart Discord during play, then verify reconnect and expiry of stale optional fields.
4. Turn sharing off during play, end the session normally and repeat with an unexpected process exit. Verify clearing in each case.
5. Review `tools/Test-NativeSocial.ps1` for the isolated mock-pipe tests. The test uses a random local endpoint and a temporary launcher profile.

[Discord desktop RPC](https://docs.discord.com/developers/topics/rpc) · [Discord's Rich Presence guide](https://docs.discord.com/developers/discord-social-sdk/development-guides/setting-rich-presence)

## Host or join a Menyoo room

Menyoo handles the connection inside the game. Discord activity can stay off.

1. On both PCs, launch a preset with a co-op-capable Menyoo installation. Press **F7** to open Menyoo in the game, then choose **Online (Co-Op)**.
2. If you’re **hosting**, choose **Create Room** and send the entire invite to the other player. Menyoo v3.6.1 can include a relay address and port along with the room code. [v3.6.1 release notes](https://github.com/joeplenty/menyoo-dx12/releases/tag/v3.6.1)
3. If you’re **joining**, copy the entire invite. In Menyoo’s **Online** menu, choose **Paste IP:Port / Room Code from Clipboard**. [v3.6.1 multiplayer guide](https://github.com/joeplenty/menyoo-dx12/blob/v3.6.1/docs/MULTIPLAYER.md)

On **v3.4.4**, the menu is called **Online (P2P Co-Op)**. Internet room codes require a relay both players can reach. We verified that the launcher loads Menyoo v3.4.4 with LarpCity 1.3.0. A two-PC gameplay test is still pending. [v3.4.4 multiplayer guide](https://github.com/joeplenty/menyoo-dx12/blob/v3.4.4/docs/MULTIPLAYER.md)
