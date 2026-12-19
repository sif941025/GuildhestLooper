# Guildhest Looper v1.2.21 (Testing)

## Non-tank opening AI pause

- Non-tank jobs now pause BossMod's global AI and suppress BossMod movement as soon as the duty is detected, before waiting for the party tank to start moving.
- The periodic BossMod integration health check respects this temporary pause and does not turn the AI back on every three seconds.
- Once the tank departure signal is detected, the plugin verifies movement suppression, restores BossMod global AI, and proceeds with the existing VNAV approach. BossMod movement remains suppressed until VNAV hands control back at the Boss.
- Tank jobs are unchanged and do not enter the AI-pause / wait-for-tank sequence.
- The temporary AI pause is restored if the VNAV approach is disabled, the duty ends, the character logs out, or the plugin is stopped.
- If neither the BossMod global AI toggle nor its movement-suppression control is available, the plugin warns in the log and falls back to the regular approach.

## Preserved behavior

- VBM Default job rotation preset remains active.
- Existing Boss target lock, VNAV pathfinding, one-time tank opening position, BossMod movement handoff, duty loop, commendation, statistics, and reconnect flows remain in place.

This is a testing build. Verify that non-tank jobs remain stationary behind the starting barrier until the party tank moves, and that the tank role's opening sequence is unchanged.
