## [1.2.24] - 2026-12-19 (Testing)

- Non-tank movement tracking is no longer armed immediately at duty entry. It starts only after the party tank enters combat or the Boss is targeting that tank, used as a positive confirmation that the opening barrier has cleared.
- The party tank's initial position is captured only after this confirmation, so movement accumulated while the opening barrier is still present cannot be mistaken for the tank's pull.
- Removed the 8-second missing-tank fallback; if the tank object is not available, the plugin stays stationary rather than approaching early.
- Added Traditional Chinese status messages for the opening barrier wait and tracking-ready phases.
- Tank jobs and the existing VNAV/BossMod handoff remain unchanged.

## [1.2.23] - 2026-12-19 (Testing)

- Non-tank opening waits now temporarily deactivate the separate VBM AI preset, including its automatic-targeting module, instead of relying only on the global AI toggle.
- Guildhest Looper no longer locks the Boss during the opening wait and clears a stale Boss target until the party tank starts moving.
- BossMod movement remains suppressed across VNAV target changes, closing the handoff gap that could let the character step toward the Boss before VNAV starts.
- Once the tank departs, the VBM AI preset and global AI resume while VNAV retains movement control until the approach range is reached.
- Tank behavior and the stable release remain unchanged.

## [1.2.22] - 2026-12-19 (Testing)

- Non-tank jobs now suppress BossMod movement and pause the global BossMod AI at duty entry while waiting for the party tank to begin moving.
- The duty-entry AI pause is applied before the periodic BossMod health check, closing a same-tick race where that check could otherwise enable AI before the opening wait begins.
- Periodic BossMod health checks preserve the intentional AI pause instead of re-enabling AI every three seconds.
- When tank departure is detected, the plugin first verifies that BossMod movement is suppressed for the VNAV handoff, then resumes global AI and starts the normal VNAV approach.
- Tank jobs do not enter the AI-pause or tank-wait sequence.
- The plugin restores BossMod AI when the wait is cancelled, VNAV approach is disabled, the duty ends, the character logs out, or the plugin stops.
- If neither the global AI toggle nor movement suppression can be controlled, the plugin logs a warning and falls back to the regular approach rather than waiting with uncontrolled movement.

## [1.2.20] - 2026-12-19 (Testing)

- Non-tank jobs now wait for the party tank to begin moving before starting the VNAV Boss approach.
- Tank departure is detected from movement away from the tank's initial position, with a Boss-relative proximity fallback if the tank object appears after the movement has begun.
- If no party tank player object is detected within 8 seconds, the non-tank approach falls back to the existing behavior instead of waiting indefinitely.
- Tank jobs now use a one-time VNAV opening route to the far side of the Boss relative to the tank's starting position, helping turn the Boss toward the tank and expose its rear to the party.
- Once the tank reaches the opening position, VNAV stops and movement control returns to BossMod AI. The opening route is not repeated during that duty.
- Added English and Traditional Chinese status messages for the new opening sequence.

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
