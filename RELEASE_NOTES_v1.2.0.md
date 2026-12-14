# Guildhest Looper v1.2.0 (Testing)

## UI redesign

- Reorganized the plugin window into Overview, Automation, Commendation, Messages, and Statistics tabs.
- Added a prominent loop state and start/stop control.
- Added compact BossMod and Rotation Solver Reborn status panels with clearer dependency warnings.
- Grouped settings by task and added concise descriptions to reduce visual clutter.
- Preserved existing settings and per-character statistics.

## Queue timing

- Changed the default re-queue delay after leaving a duty from 15 seconds to 3 seconds.
- Kept the configurable range at 3–120 seconds.
- Added a configuration migration: existing profiles using the previous 15-second default are moved to 3 seconds; other custom values are preserved.

This is a testing build. Please verify the new UI, saved settings, queue timing, and reconnect recovery before promotion to stable.
