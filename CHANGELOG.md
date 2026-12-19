## [1.2.24] - 2026-12-19

- Promoted the verified non-tank opening wait to Stable: pause BossMod global AI and movement, deactivate the separate VBM AI auto-target preset, and clear the Boss target at duty entry.
- Arm tank movement tracking only after the party tank enters combat or the Boss targets that tank, then capture a fresh position baseline. No timeout fallback when the tank object is missing.
- Restore VBM AI/global AI only after the tank subsequently advances; keep movement reserved for VNAV until the normal Boss approach handoff.
- Tank jobs retain the one-time far-side opening route.

## [1.2.22] - 2026-12-19 (Testing)

- Non-tank jobs pause BossMod global AI and suppress movement at duty entry while waiting for the party tank.
- The periodic BossMod health check runs after the pause is applied, preventing a same-tick race that could re-enable AI.
- The health check preserves the intentional pause. AI resumes only after tank departure, while BossMod movement remains suppressed for the VNAV handoff.
- Tank jobs are unchanged; AI is restored on cancellation, duty exit, logout, or plugin stop.

## [1.2.21] - 2026-12-19 (Testing)

- Non-tank jobs now pause BossMod global AI and suppress BossMod movement while waiting for the party tank to move.
- The periodic integration check preserves this intentional AI pause instead of re-enabling it.
- AI resumes only after the tank-departure signal, with BossMod movement suppressed for the VNAV handoff.
- Tank jobs are unaffected; temporary pause is restored on cancellation, duty exit, logout, or plugin stop.

## [1.2.20] - 2026-12-19 (Testing)

- Non-tank jobs wait for the party tank to begin moving before VNAV approaches the Boss.
- Tank jobs use a one-time VNAV route to the far side of the Boss based on the tank's position captured at duty entry, then return movement control to BossMod AI.
- If the Boss temporarily becomes unavailable, the plugin preserves the opening-sequence state to avoid repeating the tank route or re-waiting for tank departure.
- If no party tank object is detected within 8 seconds, non-tank jobs fall back to the normal VNAV approach.

## [1.2.17] - 2026-12-15

- Added a persistent English / Traditional Chinese language selector.
- Both languages now use the same plugin window, preserving its position and size when switching.
- Saved language selection across game restarts.
- Unified the displayed version number using the DLL assembly version.

## [1.2.12] - 2026-12-14

- Replaced native forward Auto-run with vnavmesh pathfinding to the currently locked Boss.
- Calculates the stopping range from both hitbox radii plus a safety margin, avoiding navigation to the Boss model center.
- Temporarily suppresses BossMod AI movement while VNAV is navigating, then hands movement back to BossMod AI at the approach range.
- Waits for the current duty navmesh to become ready and retries VNAV pathfinding if necessary.
- Added an Automation setting to enable/disable VNAV Boss approach; enabled by default. Requires vnavmesh when enabled.
- Removed the native Auto-run implementation and its settings UI.
- In-game validation confirmed by the user: VNAV approach to the Boss, target lock, and handoff to BossMod AI are working normally.

## [1.2.11] - 2026-12-14

- While the loop is active, forcibly enables BossMod's global AI (`AIConfig.Enabled`), movement (`ForbidMovement=false`), and automatic targeting/actions (`ForbidActions=false`).
- Supports equivalent inverse controls (`AllowActions=true`, `ManualTarget2=false`) when exposed by a compatible build.
- Rechecks these controls every 3 seconds along with the VBM presets, so the AI is re-enabled if another change disables it during the loop.
- AI configuration changes are transient and restored to their previous values when the loop stops or the plugin unloads, unless another setting change is detected.

## [1.2.10] - 2026-12-14

- Changed native forward Auto-run to OFF by default; the v7 config migration also disables it for existing profiles to avoid competing with BossMod AI movement.
- Reduced the inter-duty re-queue delay default and minimum from 3 seconds to 1 second (maximum remains 120 seconds).
- Existing custom re-queue values other than the previous stock default of 3 seconds are preserved.

## [1.2.9] - 2026-12-14

- Removed Rotation Solver Reborn as a required dependency; combat automation now uses BossMod/VBM only.
- Activates `VBM Default` job autorotation and `VBM AI` automatic targeting/movement presets together through BossMod's public preset IPC.
- Verifies both presets are present and active, and reactivates them if they are changed while the loop is running.
- Restores the previous BossMod preset selection on stop when the selection has not been manually changed.
- Updated dependency checks and status UI to show BossMod-only combat readiness.

## [1.2.8] - 2026-12-14

- Added an active boss target lock while the loop is running inside a duty.
- Continuously forces the highest-maximum-HP targetable, living battle NPC, excluding player-like NPCs, pets, and multipart pieces, as the player's hard target.
- Reapplies the target every UI update tick to override manual target changes or competing target selection; target lock stops outside duties or when the loop is stopped.

## [1.2.7] - 2026-12-14

- Changed Rotation Solver Reborn AutoDuty target selection from Nearest to HighMaxHP (highest maximum HP), both when initially enabling RSR and when re-enabling it during the loop.

## [1.2.6] - 2026-12-14

- Added a confirmation dialog before resetting the current character's statistics.
- Added an independent per-character statistics backup, restored on plugin startup and updated immediately when statistics change.
- Statistics are saved immediately to the backup and Dalamud configuration after each change to reduce loss on shutdown or database contention.

## [1.2.5] - 2026-12-14

- Entry greetings and duty-completion messages are now scheduled 1–3 seconds after their existing detection points, using an independently randomized delay for each event.
- Duty-completion detection and the auto-leave countdown still begin at the original detection point; only the party message is delayed.

## [1.2.4] - 2026-12-14

- Updated the stable release version number to 1.2.4.

## [1.2.3] - 2026-12-14 (Testing)

- Statistics now count only commendations received while Guildhest Looper is enabled and the character is inside a duty.
- Renamed the received-commendations metric to make its plugin-only scope explicit.
- Replaced the previous given-commendations statistic with average commendations received per completed duty.
- Reset the old global commendation total on migration because it included commendations earned outside the plugin and cannot be accurately separated retroactively.

## [1.2.2] - 2026-12-14 (Testing)

- Correctly integrated the UI layout fixes, ordered multi-player commendation priority list, English/Japanese party-message presets, and per-duty commendation statistics into the actual plugin source and release package.
- Updated the in-window version label to v1.2.2 for easy confirmation of the installed build.

## [1.2.1] - 2026-12-14 (Testing)

- Fixed the BossMod/RSR status cards so their text is fully visible without unnecessary scrollbars.
- Fixed Overview label/value alignment to prevent text overlap.
- Replaced the single preferred commendation target with an editable, ordered list of up to seven players; the first eligible listed player is selected.
- Preserved role-based fallback when no priority-list player is eligible: DPS → DPS, tanks → healers, healers → tanks; selects another eligible player if that role is unavailable.
- Added one-click English and Japanese presets for both entry and completion party messages; both fields remain fully editable.
- Added per-character total commendations given by the plugin and average commendations given per completed duty.
- Migrated the previous single preferred target into the new priority list.

## [1.2.0] - 2026-12-14 (Testing)

- Redesigned the plugin window with Overview, Automation, Commendation, Messages, and Statistics tabs.
- Added a prominent loop state/start-stop panel and clearer BossMod/RSR status cards.
- Grouped related settings and improved visual hierarchy.
- Changed the default re-queue delay from 15 seconds to 3 seconds; the configurable range remains 3–120 seconds.
- Migrated existing profiles that still use the old 15-second default to 3 seconds while preserving other custom delay values.

## [1.1.3] - 2026-12-14 (Testing)

- Added explicit Dalamud client Login/Logout lifecycle handling.
- Keeps the loop enabled but paused while the character is logged out or disconnected.
- Resumes only after the same character Content ID reconnects, local player data finishes loading, and BossMod/RSR integrations can be activated.
- Preserves duty/requeue timers during the disconnected period and avoids counting a disconnected duty as completed.
- Stops automatic resume if a different character logs in.
- Uses the refreshed jsDelivr-hosted icon URL to avoid reusing the previous raw-host URL/cache entry.

## [1.1.2] - 2026-12-13

- Fixed the missing Dalamud installer icon by including `IconUrl` in the packaged plugin manifest, project metadata, and custom repository entry.
- Reused the verified 512×512 PNG icon and changed its URL to a versioned path to avoid stale image cache entries.
- No gameplay or automation behavior changed.

## [1.1.1] - 2026-12-13

- Debounced configuration writes to avoid repeated writes during rapid settings/stat updates.
- Serialized Guildhest Looper configuration writes across multiple game clients on the same Windows session using a named mutex.
- Added retry with exponential backoff when Dalamud's shared SQLite database is busy or locked.
- Prevented transient configuration-storage exceptions from escaping the UI update loop; unsaved changes remain queued for retry.

## [1.1.0] - 2026-12-13 (Testing)

- Added optional, configurable party-channel greeting on duty entry.
- Added optional, configurable party-channel thank-you message when duty completion is detected.
- Added separate enable switches and saved text fields for both messages.
- Added UTF-8 length and newline checks before submitting configured messages to the game chat box.

# Changelog

## [1.0.2] - 2026-12-13

- Removed Entity ID from the commendation Echo message; the message now includes the player's name and Content ID only.
- Added BossMod and Rotation Solver Reborn availability checks using public Dalamud IPC.
- Added automatic activation of BossMod's default combat preset (`VBM Default`, with `Default` as a compatibility fallback).
- Added automatic BossMod AI enablement, periodic status checks, and restoration of the previous AI state when the loop stops if Guildhest Looper enabled it.
- Added automatic RSR `AutoDuty` mode activation with `Nearest` target selection when RSR was not already active.
- Added a red dependency warning and blocked the duty loop when required combat integrations are unavailable or cannot be activated.
- Preserved the existing duty queue, duty popup acceptance, configurable native Auto-run delay, commendation handling, per-character statistics, and optional duty exit behavior.
