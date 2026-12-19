# Guildhest Looper v1.2.22 (Testing)

## Non-tank opening AI pause

- Non-tank jobs suppress BossMod movement and pause BossMod global AI as soon as the duty is detected, before waiting for the party tank to begin moving.
- The periodic BossMod health check runs only after the duty-entry pause is applied, preventing a same-tick race that could briefly enable the AI before the pause.
- The periodic health check preserves the pause instead of re-enabling AI every three seconds.
- Once tank departure is detected, the plugin verifies that movement remains suppressed for VNAV, resumes BossMod AI, and proceeds with the VNAV approach.
- Tank jobs do not enter the AI-pause or wait-for-tank sequence.
- BossMod AI is restored if the wait is cancelled, VNAV approach is disabled, the duty ends, the character logs out, or the plugin stops.
- If neither the global AI toggle nor movement suppression can be controlled, the plugin logs a warning and falls back to the regular approach.

## Preserved behavior

- VBM Default job rotation preset remains active.
- Existing Boss target lock, VNAV pathfinding, one-time tank opening position, BossMod movement handoff, duty loop, commendations, statistics, and reconnect handling remain in place.

This is a testing build. Verify that non-tank jobs remain stationary behind the starting barrier until the party tank moves, and that tank jobs retain their existing opening sequence.
