# Guildhest Looper v1.1.3 (Testing)

## Added: reconnect recovery

- Keeps the duty loop enabled when the character logs out or disconnects.
- Waits for the same character to log back in.
- Waits for the local player and game area to finish loading.
- Re-checks BossMod and Rotation Solver Reborn before restarting automation.
- Preserves queue and duty timer progress during the logout period.
- If the previous duty was lost while disconnected, it is not counted as completed; the loop queues again.
- If a different character logs in, automatic resume is cancelled for safety.

## Icon troubleshooting

- The plugin icon URL is now served from jsDelivr with a versioned path.
- Fully exit and restart the FFXIV/Dalamud process once after installing this build to clear the previous in-memory icon placeholder cache.

This is a testing build. Verify normal looping, intentional logout/login, and brief disconnect/reconnect before relying on overnight recovery.
