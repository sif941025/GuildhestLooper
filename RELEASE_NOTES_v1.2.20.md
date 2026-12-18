# Guildhest Looper v1.2.20 (Testing)

## Role-aware opening movement

- **Non-tank jobs:** wait for the party tank to begin moving before starting the VNAV approach. The plugin detects tank displacement from its initial position and also checks whether the tank has advanced toward the Boss.
- **Tank jobs:** use a one-time VNAV route to the far side of the Boss, calculated from the tank's starting position rather than the Boss's current facing. This is intended to make the Boss turn toward the tank and leave its rear facing the party.
- When the tank reaches the opening position, VNAV stops and BossMod AI regains combat movement control. The plugin does not attempt to maintain the Boss's facing afterward.
- If no party tank object is detected within 8 seconds, non-tank jobs fall back to the regular approach so the loop cannot wait forever because of missing party-object data.

## Preserved behavior

- Duty Finder looping and automatic confirmation.
- Boss target lock and BossMod/VBM integration.
- VNAV navigation ownership and safe handoff back to BossMod AI.
- Per-character statistics, commendations, party messages, and reconnect recovery.

This is a testing build. Actual in-duty validation is still required, especially to confirm that the VNAV far-side destination produces the intended Boss facing in the guildhest arena.
