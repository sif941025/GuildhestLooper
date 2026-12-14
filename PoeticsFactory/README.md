# Poetics Factory — 詩學製造機

A Dalamud plugin project for tomestone farming, gear progression, NPC exchange routes, and configurable workflow hand-offs.

## v0.0.1 — initial testing foundation

This build establishes the plugin identity, UI layout, saved settings, command entry point, and dependency monitoring. It does **not** yet execute duty farming, purchase gear, navigate to vendors, interact with NPCs, or exchange items. Those systems will be added in small testable versions.

### Included in v0.0.1
- UI styled after SIF Shifts' Guildhest Looper: 760×760 window, blue accent, status cards, and tabs.
- `/pf` command with `status`, `start npc`, `start party`, `stop`, and `help` entry points.
- Persisted farming-mode, Poetics threshold, reserve, gear strategy, and user command-hook settings.
- Default Poetics purchase threshold: 1,900.
- Dependency status checks for original BossMod/VBM, vnavmesh, and TextAdvance.
- Sends TextAdvance's explicit enable command `/at y` when its command is registered. The plugin does not disable TextAdvance on stop or unload.
- An in-plugin risk notice and acknowledgement setting.

### Planned dependency roles
- **BossMod/VBM** — combat automation runtime.
- **vnavmesh** — navigation to bosses and vendor locations.
- **TextAdvance** — keep supported dialogue/cutscene advancing available during the plugin session.
- No AutoDuty dependency. Generic, player-entered Dalamud commands will be supported as workflow hooks.

### Install through the existing custom plugin repository

Use the same repository already used for Guildhest Looper:

`https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json`

In Dalamud, open `/xlsettings` → Experimental → Custom Plugin Repositories, ensure the URL above is listed, then open `/xlplugins`. Enable testing builds to receive the Poetics Factory prerelease.

### Build from source

Requirements: Windows, .NET 10 SDK, Dalamud SDK 15 development libraries.

```powershell
dotnet restore PoeticsFactory/PoeticsFactory.csproj
dotnet build PoeticsFactory/PoeticsFactory.csproj -c Release
```

### Risk notice

This is an unofficial third-party plugin. Automated gameplay may violate the game's terms or policies and can lead to account penalties. Users are responsible for deciding whether to use it and for any consequences.

## Development principles

- Item, currency, NPC, territory, and job identification use stable game data IDs rather than localized names.
- The role-based automatic commendation feature is retained; player-priority lists, name targeting, and commendation statistics are intentionally excluded.
- Exchange profiles will support both built-in presets and player-recorded NPC routes with multiple Item IDs and requested quantities.
- All external command hooks are user-provided text; the core plugin does not reference third-party plugin assemblies.
