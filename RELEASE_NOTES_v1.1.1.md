# Guildhest Looper v1.1.1

## Fixed

- Improved compatibility with multiple FFXIV/Dalamud clients running on the same PC.
- Debounced plugin configuration writes.
- Serialized writes between Guildhest Looper instances with a per-user Windows mutex.
- Added retry with exponential backoff when the shared Dalamud SQLite database is temporarily locked or busy.
- Kept failed saves queued instead of allowing a storage exception to escape the UI update loop.

The v1.1.0 gameplay features and plugin icon are unchanged.
