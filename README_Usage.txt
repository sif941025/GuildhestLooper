Guildhest Looper v1.2.12 — Dalamud API 15

Boss approach (v1.2.12)
- Replaces native forward Auto-run with vnavmesh pathfinding.
- When a duty begins, Guildhest Looper locks onto the valid enemy Battle NPC with the highest maximum HP and asks vnavmesh to pathfind close to the Boss.
- The stop distance is calculated from the Boss and player hitbox radii plus a safety margin, so the destination is outside both models rather than at the Boss's center.
- While VNAV is navigating, Guildhest Looper temporarily disables BossMod AI movement to avoid two navigation systems competing. BossMod autorotation and auto-target/actions remain enabled.
- Once the player reaches the approach range, Guildhest Looper stops its VNAV route and hands movement control back to BossMod AI.
- If the duty's navmesh is still loading, Guildhest Looper waits and retries. If VNAV is missing and the approach option is enabled, loop startup is blocked with a dependency status.
- The Automation tab includes "Use VNAV to approach the Boss after entering a duty"; it is enabled by default. Native forward Auto-run is no longer used.
- User-confirmed in-game validation: VNAV boss approach, forced Boss target lock, and movement handoff to BossMod AI all worked normally in the user's environment.
- Previous BossMod AI movement setting is restored when the loop stops; if the user changes the setting while the loop runs, Guildhest Looper leaves that external change alone.

Combat integration
- BossMod/VBM is the only required combat plugin for rotation and AI. Rotation Solver Reborn is not required.
- Guildhest Looper activates "VBM Default" for job autorotation and "VBM AI" for automatic targeting/movement.
- It forces BossMod global AI and automatic targeting/actions on, rechecking every 3 seconds.
- During duties, the current hard target is forced to the highest-maximum-HP valid enemy Battle NPC.

Existing features
- Repeats Under the Armor through Duty Finder and automatically accepts the duty popup.
- Uses a 1-second default/minimum inter-duty re-queue delay (maximum 120 seconds).
- Supports ordered commendation priorities and role-based fallback.
- Tracks per-character statistics and maintains an independent statistics backup.
- Supports configurable party entry/completion messages.
- Can leave after a configurable delay.
- Keeps the loop enabled while logged out/disconnected and resumes after the same character reconnects.

Important
BossMod/VBM must be installed, enabled, and loaded. It must provide the "VBM Default" and "VBM AI" presets and public AI configuration IPC. vnavmesh must be loaded with its pathfinding IPC whenever the VNAV Boss approach option is enabled. No RSR plugin is needed.

Build instructions
1. Extract the entire folder.
2. Run Build.bat.
3. Wait for the build result. The command window remains open so you can review it.
4. If the build fails, check Build.log.
