Guildhest Looper v1.2.10 — Dalamud API 15

Recent behavior changes
- Native forward Auto-run is OFF by default, including for existing profiles migrated from earlier versions. It can still be enabled manually in the Automation tab.
- Inter-duty re-queue delay now defaults to 1 second. Minimum: 1 second. Maximum: 120 seconds.
- Existing custom re-queue delays above the old default are preserved during migration.

Combat integration
- BossMod/VBM is the only required combat plugin. Rotation Solver Reborn is not required.
- Guildhest Looper detects the public BossMod preset IPC and verifies that both required presets exist.
- Activates "VBM Default" for job autorotation and "VBM AI" for automatic targeting and movement at the same time.
- Rechecks the active preset selection every 3 seconds and reactivates the required presets if they are changed while the loop is running.
- Restores the previous BossMod preset selection when the loop is stopped, provided the active selection has not been changed manually in the meantime.
- During a duty, Guildhest Looper continuously locks the player's hard target to the highest-maximum-HP valid enemy Battle NPC.
- If the original BossMod/VBM build or either required preset is unavailable, the loop is blocked and the plugin shows a specific warning.

Existing features
- Repeats Under the Armor through Duty Finder and automatically accepts the duty popup.
- Supports ordered commendation priorities and role-based fallback.
- Tracks per-character statistics and maintains an independent statistics backup.
- Supports configurable party entry/completion messages.
- Can leave after a configurable delay.
- Keeps the loop enabled while logged out/disconnected and resumes after the same character reconnects.

Important
BossMod/VBM must be installed, enabled, and loaded. It must provide the "VBM Default" and "VBM AI" presets through its public preset IPC. No RSR plugin is needed.

Build instructions
1. Extract the entire folder.
2. Run Build.bat.
3. Wait for the build result. The command window remains open so you can review it.
4. If the build fails, check Build.log.
