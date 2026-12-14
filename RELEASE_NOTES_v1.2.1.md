# Guildhest Looper v1.2.1 (Testing)

## UI fixes

- Removed unnecessary scrollbars from the BossMod and Rotation Solver Reborn status cards so their status text remains visible.
- Corrected Overview label/value alignment to prevent overlapping text.

## Commendation priorities

- Replaced the single preferred target with an ordered list supporting up to seven players.
- The first eligible player in the list receives the commendation.
- If none of the listed players is eligible, the plugin uses role fallback: DPS → DPS, tanks → healers, healers → tanks. If that role is unavailable, another eligible party member is selected.
- Existing single-target settings are migrated into the new list.

## Party message presets

- Added one-click English and Japanese presets for entry and completion messages.
- Both message fields remain editable, so users can customize the text after applying a preset.

## Statistics

- Added total commendations given by Guildhest Looper.
- Added average commendations given per completed duty (total given ÷ completed duties), displayed to two decimal places.

This is a testing build. Please verify UI layout, priority ordering, role fallback, message sending, and statistics in-game before promotion to stable.
