# Guildhest Looper v1.2.23 (Testing)

## Non-tank opening target and movement handoff

- During the non-tank opening wait, temporarily deactivate the separate `VBM AI` preset as well as pausing the global BossMod AI. The preset contains its own automatic-targeting module, which is not disabled by `AIConfig.Enabled` alone.
- Do not acquire the Boss target while waiting for the party tank to move. Clear a stale Boss target during this gate so the character does not begin the duty already locked onto the Boss.
- Keep BossMod movement suppressed continuously when switching to a new VNAV Boss route. Do not briefly release movement before VNAV starts, preventing BossMod from stepping toward the Boss during the handoff.
- When the party tank starts moving, restore the VBM AI preset and global AI while movement remains reserved for VNAV. At the VNAV stop range, movement is returned to BossMod as before.
- Tank jobs keep their existing behavior and do not enter the non-tank opening wait.

## Preserved behavior

- VBM Default job-rotation preset remains active throughout the wait.
- Existing Duty Finder queueing, VNAV approach, commendation automation, statistics, party messages, and reconnect handling remain unchanged.

This is a testing build. Please verify that non-tank characters remain stationary and have no Boss target before the tank departs, then confirm that VNAV takes over after the tank moves and BossMod resumes movement only after VNAV reaches the approach range.