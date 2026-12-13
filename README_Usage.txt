Guildhest Looper v1.0.2 — Dalamud API 15

Version 1.0.2
- Removes Entity ID from the commendation Echo message. The report now contains only the player's name and Content ID.
- Checks that BossMod and Rotation Solver Reborn are loaded and responding through their public Dalamud IPC interfaces.
- Automatically activates BossMod's default combat preset (prefers "VBM Default", with "Default" as a compatibility fallback) when the loop is enabled.
- Automatically turns on BossMod AI through its public Configuration IPC when the loop is enabled. The AI state is checked every 3 seconds and enabled again if it is turned off while the loop is running.
- If Guildhest Looper turns BossMod AI on, it turns it back off when the loop is stopped or the plugin is unloaded. If AI was already on before starting, Guildhest Looper leaves it on.
- Automatically switches Rotation Solver Reborn to AutoDuty mode when it is not already active.
- Blocks the duty loop if either required combat plugin is unavailable or if BossMod AI cannot be enabled. A red warning is shown in the plugin window with instructions to install and enable the missing plugin through the Dalamud Plugin Installer.
- Restores the previous BossMod active preset selection when the loop is stopped, provided the active selection has not been changed manually in the meantime. RSR is turned off on stop only when Guildhest Looper started it.
- Keeps the existing duty queue loop, automatic duty acceptance, configurable native Auto-run delay, automatic commendation, statistics, and automatic duty exit behavior.
- The plugin interface and user-facing status messages are in English.

Important
Both combat plugins must be enabled (loaded), not merely installed. Guildhest Looper checks that their IPC endpoints are available before allowing the duty loop to start and before issuing a new queue request.

Build instructions
1. Extract the entire folder.
2. Run Build.bat.
3. Wait for the build result. The command window remains open so you can review it.
4. If the build fails, check Build.log.

Output
- bin\Release\GuildhestLooper.dll
- Build_Output\GuildhestLooper.dll
- Build_Output\GuildhestLooper.json

The source package has not been compiled in this environment. Build it locally with your Dalamud API 15 development setup and the required .NET SDK.
