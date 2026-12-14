# Guildhest Looper v1.1.3

## Added: reconnect recovery

- Keeps the duty loop enabled when the character logs out or disconnects.
- Waits for the same character to log back in.
- Waits for the local player and game area to finish loading.
- Re-checks BossMod and Rotation Solver Reborn before restarting automation.
- Preserves queue and duty timer progress during the logout period.
- If the previous duty was lost while disconnected, it is not counted as completed; the loop queues again.
- If a different character logs in, automatic resume is cancelled for safety.

## Icon

- Uses the versioned jsDelivr CDN URL for the plugin icon.
- If the icon still shows a placeholder, fully exit and restart the FFXIV/Dalamud process once to clear the in-memory icon cache.

This release promotes the tested reconnect-recovery build to the stable channel.
