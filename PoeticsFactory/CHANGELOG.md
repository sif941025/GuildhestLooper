# Changelog

## [0.0.8] - 2026-12-15 (Testing)

- Fixed the live Poetics balance showing 0 when the character holds tomestones.
- Reads Poetics item ID 28 through InventoryManager.GetInventoryItemCount instead of CurrencyManager.GetItemCount.
- Updated the in-window plugin version label to v0.0.8.

## [0.0.7] - 2026-12-15 (Testing)

- Fixed Duty Support getting stuck before VNAV because it has no normal player-party roster in GroupManager.
- Uses the local player's cutscene-related ConditionFlags in Duty Support, matching BossMod's handling of NPC support parties.
- Reads player-party data through GroupManager.GetGroup(false) and accounts for the local player if its group slot is not ready yet.
- Retains per-member cutscene flags for Party Duty Finder.


## [0.0.6] - 2026-12-15 (Testing)

- Added party-wide cutscene detection using the game's party-member cutscene flag.
- Added a phase-aware Boss approach gate that waits for party cutscenes and a short stable-clear period.
- Added VNAV hitbox-safe Boss approach and explicit BossMod movement/action suppression until VNAV reaches the Boss.
- Repeats the gate and approach when the Boss target changes or another party cutscene begins.
- Added Guildhest Looper's English/Japanese party entry greeting and completion-message presets.
- Added vnavmesh stop ticking so a deferred route stop completes after pathfinding finishes.


## [0.0.5] - 2026-12-15 (Testing)

- Fixed the bundled PoeticsFactory.json AssemblyVersion so it matches the compiled plugin DLL.
- Added CI checks that compare project, DLL, bundled manifest, and pluginmaster versions before publishing.
- Fixed configuration version migration so settings are saved as configuration schema v3.


## [0.0.4] - 2026-12-15 (Testing)

- Implemented a dedicated Duty Support registration loop for The Porta Decumana using the game's Dawn Story agent.
- Added automatic Commence prompt handling, completion, delayed exit, and re-registration for NPC mode.
- Kept NPC Duty Support and Party Duty Finder queue paths separate.
- Added optional NightmareXIV Stylist integration via /stylist all and Stylist.IsBusy IPC.
- Added manual Stylist refresh and optional pre-farming automatic gearset refresh.
- Added timeout handling to avoid endless NPC menu and registration retry loops.


## [0.0.3] - 2026-12-15 (Testing)

- Added automatic commendation selection based on party roles.
- Removed player-name targeting, priority lists, and commendation statistics.
- Added an enable/disable setting and live commendation status.
- Waits for the game's commendation candidate list and checks the selected candidate is consumed before confirming the vote.

## [0.0.2] - 2026-12-15 (Testing)

- Removed the remaining Chinese text from the plugin UI and installer metadata.
- Added a live current Poetics balance display using CurrencyManager and Poetics item ID 28.
- Implemented Party Duty Finder queueing for The Porta Decumana (ContentFinderCondition ID 830).
- Added automatic Duty Finder commence confirmation.
- Added duty completion handling, configurable delayed exit, and automatic re-queue.
- Added runtime checks for BossMod/VBM, vnavmesh, and TextAdvance before starting the party loop.
- Added start/stop controls and /pf start party /pf start npc command behavior.
- NPC Duty Support automation remains not implemented; /pf start npc reports that limitation.

## [0.0.1] - 2026-12-15 (Testing)

- Created Poetics Factory as an isolated subproject alongside Guildhest Looper.
- Added Dalamud API 15 / .NET 10 plugin manifest and project file.
- Added Guildhest Looper-style UI with Overview, Farming, Gear, Exchange, and Commands tabs.
- Added saved settings, including the 1,900 Poetics purchase threshold.
- Added the /pf command entry point.
- Added dependency monitoring for BossMod/VBM, vnavmesh, and TextAdvance.
- Added TextAdvance enable command dispatch when /at becomes available; TextAdvance is not disabled by this plugin.
- Retained role-based commendation settings while excluding player-priority targeting and statistics.
