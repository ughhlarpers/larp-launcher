# Optional NVIDIA profile

Use this only if your NVIDIA runtime calls for the cnf profile. The ZIP contains this guide and one profile file. Extracting it makes no changes to your PC.

1. Get [NVIDIA Profile Inspector from its author](https://github.com/Orbmu2k/nvidiaProfileInspector/releases) and open it.
2. If you already have a cnf profile or a custom profile for either executable, export it first so you can restore it later.
3. Use Inspector's **Import profile(s)** command and select the extracted **cnf.nip**. Importing can apply the settings immediately.
4. Select **cnf**. Verify the two executable names are **larp.exe** and **game_scarlett_master.exe**. The single DWORD setting is **0x001ABC0F = 0x80000000**. Click **Apply changes** if you made edits. The driver matches executable names, so other copies with the same names can use this profile.
5. If you also want Windows to prefer the high-performance GPU, open **Settings > System > Display > Graphics**. Add each executable using its full path, choose **High performance** in its options, and save. Restart the game to test.

## Undo

If cnf was new, select **cnf** in Inspector, delete that profile and apply the change. If you previously had a custom profile, restore your exported copy. Remove any Windows graphics entries you added separately under **Display > Graphics**.
