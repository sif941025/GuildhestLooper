# Changelog

## [0.0.1] - 2026-12-15 (Testing)

- Created Poetics Factory as an isolated subproject alongside Guildhest Looper.
- Added Dalamud API 15 / .NET 10 plugin manifest and project file.
- Added Guildhest Looper-style UI with Overview, Farming, Gear, Exchange, and Commands tabs.
- Added saved settings, including the 1,900 Poetics purchase threshold.
- Added the /pf command entry point.
- Added dependency monitoring for BossMod/VBM, vnavmesh, and TextAdvance.
- Added TextAdvance enable command dispatch when /at becomes available; TextAdvance is not disabled by this plugin.
- Retained the role-based commendation setting while excluding player-priority targeting and statistics.
- Farming, gear purchasing, NPC interaction, navigation workflows, and actual command-hook execution remain future implementation work.
