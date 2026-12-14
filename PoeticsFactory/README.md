# Poetics Factory

**Current testing build:** `v0.0.8` — fixed live Poetics currency reading through InventoryManager.

**Source code:** [Browse the Poetics Factory project on GitHub](https://github.com/sif941025/GuildhestLooper/tree/main/PoeticsFactory).



**Product site:** [https://sif941025.github.io/GuildhestLooper/poetics-factory/](https://sif941025.github.io/GuildhestLooper/poetics-factory/)

## v0.0.7 — Duty Support cutscene fallback

- Fixes a permanent VNAV wait when Duty Support has no normal player-party roster in GroupManager.
- Uses the local player's complete cutscene-related ConditionFlags in NPC Duty Support.
- Uses GroupManager.GetGroup(false) for player-party data and accounts for the local player slot if it is not yet populated.
- Keeps the full party-member flag gate for Party Duty Finder runs.


## v0.0.6 — phase-aware VNAV approach and party messages

- Waits for party-member cutscene flags to clear before every Boss approach phase.
- Uses VNAV to approach the current Boss to a hitbox-safe distance, with BossMod movement and actions suppressed during the approach.
- Restores BossMod movement and actions only after VNAV has stopped inside approach range.
- Repeats the cutscene gate and VNAV approach when the Boss target changes or another party cutscene is detected.
- Adds Guildhest Looper's English/Japanese party greeting and completion-message presets.


## v0.0.5 — package metadata consistency fix

- The bundled plugin manifest AssemblyVersion now matches the DLL AssemblyVersion.
- The build workflow rejects mismatched project, DLL, bundled manifest, or pluginmaster versions.
- Fixed settings migration so configuration remains at schema version 3.


A Dalamud plugin for Poetics farming, gear progression, NPC exchange routes, and configurable workflow hand-offs.

## v0.0.4 — NPC Duty Support and Stylist integration

- Adds a separate Duty Support registration flow for The Porta Decumana.
- Opens the game's Duty Support menu, selects the requested duty, registers, and handles the Commence confirmation.
- Reuses completion detection, configurable delayed exit, and re-registration timing.
- Adds optional NightmareXIV Stylist integration through /stylist all and Stylist.IsBusy IPC.
- Allows a Stylist gearset refresh to be requested manually or automatically before starting a farming loop.
- Stylist is optional. The integration respects Stylist's own item selection and re-equipping preferences.
- Keeps Party Duty Finder and NPC Duty Support as separate operating modes.

## v0.0.3 — role-based commendation

- Includes the live Poetics balance and The Porta Decumana Party Duty Finder loop from v0.0.2.
- Adds optional automatic commendation selection based on party roles.
- No preferred-player list, player-name targeting, or commendation statistics are included.
- Waits for the game's commendation candidate list and confirms the selected candidate is consumed.

## Install

Use the existing custom plugin repository:

https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json

In Dalamud, open /xlsettings → Experimental → Custom Plugin Repositories, then open /xlplugins and enable testing builds.

## Commands

- /pf — open the UI.
- /pf status — print current Poetics and automation/dependency status.
- /pf start npc — start The Porta Decumana Duty Support loop.
- /pf start party — start The Porta Decumana Duty Finder loop.
- /pf stop — stop the active loop.

## Runtime plugins

- BossMod/VBM — combat autorotation and AI.
- vnavmesh — navigation service required by the project.
- TextAdvance — the plugin sends /at y when the command is available. It deliberately does not disable TextAdvance on stop or unload.
- Stylist — optional. Required only when the Stylist integration option is enabled or when using the manual gearset update button.

AutoDuty is not a dependency.

## Safety and limitations

This is an unofficial third-party plugin. Automated gameplay may violate the game's rules or policies and may result in account penalties. Use is at the user's own risk.

The NPC mode uses the game's Duty Support registration UI for The Porta Decumana and requires the duty to be unlocked and available for the current character. You must not be in a player party when starting NPC mode. The Party mode continues to use Duty Finder. Both modes share the existing duty completion, delayed exit, and repeat-loop safeguards.

This build does not yet buy Poetics gear, navigate to exchange vendors, or record custom NPC exchange profiles. Stylist only refreshes existing gearsets using items already available to the character; it does not purchase missing gear.

The code is intended as a testing prerelease. CI build/package success is not the same as live-client validation; the Duty Support fallback, party cutscene flags, phase transition detection, VNAV-to-BossMod hand-off, NPC registration and Stylist hand-off still need in-game testing.

## Build from source

Requirements: Windows, .NET 10 SDK, and Dalamud SDK 15 development libraries.

    dotnet restore PoeticsFactory/PoeticsFactory.csproj
    dotnet build PoeticsFactory/PoeticsFactory.csproj -c Release
