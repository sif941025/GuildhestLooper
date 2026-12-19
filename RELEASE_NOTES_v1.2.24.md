# Guildhest Looper v1.2.24 (Testing)

## Delay non-tank tracking until the opening barrier is cleared

- Non-tank jobs no longer use tank position changes accumulated immediately after duty entry as evidence that the tank has departed.
- The opening movement tracker is armed only after a positive in-game engagement signal: the party tank is in combat, or the Boss is targeting that tank. This is used as confirmation that the opening barrier has cleared.
- The tank's initial tracking position is captured only after this signal. Movement before the barrier opens is ignored.
- The 8-second "tank object missing" fallback has been removed. If the party tank object is not yet available, the plugin continues to hold position rather than risking an early approach.
- Until tracking is armed and the tank subsequently advances, BossMod AI remains paused, auto-targeting remains disabled, and the Boss target remains cleared.
- Tank jobs keep their existing behavior.

## Preserved behavior

- VBM Default remains active for job rotation.
- Once tank movement is detected, the existing VNAV approach and BossMod movement handoff continue unchanged.
- Stable remains unchanged.

This is a testing build. Verify that non-tank characters remain still while the blue opening barrier is present, then confirm that tracking begins only after the party tank engages and that VNAV starts after the tank advances.