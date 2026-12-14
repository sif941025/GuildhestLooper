Guildhest Looper v1.2.11 — Dalamud API 15

BossMod AI controls (v1.2.11)
- Activates "VBM Default" for job autorotation and "VBM AI" for automatic targeting/movement.
- While the loop is running, forcibly enables BossMod AIConfig.Enabled=true.
- Forces AIConfig.ForbidMovement=false and AIConfig.ForbidActions=false so AI movement and automatic targeting/actions are not disabled.
- On compatible builds exposing the inverse controls, also forces AllowActions=true and ManualTarget2=false.
- Rechecks required preset and AI settings every 3 seconds while running.
- AI configuration changes are transient (not saved permanently) and are restored to their previous values when the loop stops or the plugin unloads, unless another change has been made in the meantime.
- The BossMod status card reports which AI controls are active.

Other recent behavior
- Native forward Auto-run is OFF by default, including for existing profiles migrated in v1.2.10. It can still be enabled manually in the Automation tab.
- Inter-duty re-queue delay defaults to 1 second. Minimum: 1 second. Maximum: 120 seconds.

Combat integration
- BossMod/VBM is the only required combat plugin. Rotation Solver Reborn is not required.
- Guildhest Looper detects the public BossMod preset and configuration IPC and verifies that the required presets and controls exist.
- During a duty, Guildhest Looper continuously locks the player's hard target to the highest-maximum-HP valid enemy Battle NPC.
- If BossMod/VBM or required preset/AI controls are unavailable, the loop is blocked and the plugin shows a specific warning.

Existing features
- Repeats Under the Armor through Duty Finder and automatically accepts the duty popup.
- Supports ordered commendation priorities and role-based fallback.
- Tracks per-character statistics and maintains an independent statistics backup.
- Supports configurable party entry/completion messages.
- Can leave after a configurable delay.
- Keeps the loop enabled while logged out/disconnected and resumes after the same character reconnects.

Important
BossMod/VBM must be installed, enabled, and loaded. It must provide the "VBM Default" and "VBM AI" presets and public AI configuration IPC. No RSR plugin is needed.
