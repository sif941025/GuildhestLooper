# Changelog

## [1.0.2] - 2026-12-13

- Removed Entity ID from the commendation Echo message; the message now includes the player's name and Content ID only.
- Added BossMod and Rotation Solver Reborn availability checks using public Dalamud IPC.
- Added automatic activation of BossMod's default combat preset (`VBM Default`, with `Default` as a compatibility fallback).
- Added automatic BossMod AI enablement, periodic status checks, and restoration of the previous AI state when the loop stops if Guildhest Looper enabled it.
- Added automatic RSR `AutoDuty` mode activation with `Nearest` target selection when RSR was not already active.
- Added a red dependency warning and blocked the duty loop when required combat integrations are unavailable or cannot be activated.
- Preserved the existing duty queue, duty popup acceptance, configurable native Auto-run delay, commendation handling, per-character statistics, and optional duty exit behavior.
