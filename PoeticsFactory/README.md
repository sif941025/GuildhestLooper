# Poetics Factory

A Dalamud plugin for tomestone farming, gear progression, NPC exchange routes, and configurable workflow hand-offs.

## v0.0.3 — role-based commendation

- Includes the live Poetics balance and The Porta Decumana Party Duty Finder loop from v0.0.2.
- Adds optional automatic commendation selection based on party roles.
- No preferred-player list, player-name targeting, or commendation statistics are included.
- Waits for the game's commendation candidate list and confirms the selected candidate is consumed.

## v0.0.2 — Party Duty Finder loop

- Live Allagan Tomestones of Poetics balance display.
- Party Duty Finder automation for The Porta Decumana (ContentFinderCondition ID 830).
- Duty Finder queueing, commence confirmation, completion detection, delayed exit, and automatic re-queue.
- English-only plugin UI.
- NPC Duty Support menu automation is not included in this version.

## Install

Use the existing custom plugin repository:

https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json

In Dalamud, open /xlsettings → Experimental → Custom Plugin Repositories, then open /xlplugins and enable testing builds.

## Commands

- /pf — open the UI.
- /pf status — print current Poetics and automation/dependency status.
- /pf start party — start The Porta Decumana Duty Finder loop.
- /pf start npc — reserved for future Duty Support automation; not active yet.
- /pf stop — stop the active loop.

## Required runtime plugins

- BossMod/VBM — combat autorotation and AI.
- vnavmesh — navigation service required by the project.
- TextAdvance — the plugin sends /at y when the command is available. It deliberately does not disable TextAdvance on stop or unload.

AutoDuty is not a dependency. User-defined command hooks remain separate from third-party integrations.

## Safety and limitations

This is an unofficial third-party plugin. Automated gameplay may violate the game's rules or policies and may result in account penalties. Use is at the user's own risk.

v0.0.3 implements the Party Duty Finder queue cycle and role-based commendation. The controller pauses if the duty ends without a completion signal, and will not attempt to re-queue after an unexpected exit. Party-wide cutscene synchronization is not yet implemented. NPC Duty Support navigation, equipment purchasing/equipping, and NPC exchange profiles remain in development.

## Build from source

Requirements: Windows, .NET 10 SDK, and Dalamud SDK 15 development libraries.

    dotnet restore PoeticsFactory/PoeticsFactory.csproj
    dotnet build PoeticsFactory/PoeticsFactory.csproj -c Release
