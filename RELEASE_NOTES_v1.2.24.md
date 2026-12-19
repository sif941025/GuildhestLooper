# Guildhest Looper v1.2.24

## Non-tank opening barrier and tank-departure safety

- Non-tank jobs now remain stationary at duty entry. BossMod's global AI is paused, movement is suppressed, the separate VBM AI preset (including its automatic-targeting module) is deactivated, and the Boss target is cleared.
- Tank movement tracking is armed only after a positive in-game engagement signal: the party tank has entered combat, or the Boss is targeting that tank. This is used as confirmation that the opening barrier has cleared.
- The party tank's initial position is captured only after this signal. Movement accumulated while the barrier is still present is ignored.
- The previous 8-second missing-tank fallback is removed. If the party tank object is not available, the plugin continues to wait rather than approaching early.
- After the tank has engaged and then advanced, Guildhest Looper restores the VBM AI preset and global AI while keeping movement reserved for VNAV. VNAV then approaches the Boss and hands movement back to BossMod at the established range.
- Tank jobs retain their existing one-time far-side opening route and do not enter the non-tank waiting sequence.

## Preserved behavior

- Duty Finder looping and automatic confirmation.
- Boss target selection, VNAV navigation and BossMod/VBM combat handoff.
- Commendations, party messages, per-character statistics, and reconnect recovery.

**Detection note:** The game does not expose a direct visual query for the blue entrance barrier in this implementation. The barrier-clear checkpoint is inferred from the party tank entering combat or the Boss targeting the tank; this signal is then used to establish a clean tank-position baseline.
