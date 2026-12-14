# Guildhest Looper v1.2.11

- While the loop is active, forcibly enables BossMod global AI, movement, and automatic targeting/actions:
  - `AIConfig.Enabled = true`
  - `AIConfig.ForbidMovement = false`
  - `AIConfig.ForbidActions = false`
  - Also supports compatible inverse controls such as `AllowActions = true` and `ManualTarget2 = false` when present.
- Rechecks AI settings every 3 seconds while the loop runs and reapplies them if they are switched off.
- AI configuration changes are transient and restored to their previous values on stop/plugin unload unless a different value was set externally.
- Retains the BossMod VBM Default + VBM AI presets, in-duty highest-maximum-HP boss target lock, disabled-by-default native Auto-run, 1-second minimum re-queue delay, and all existing queue/statistics/message functions.
