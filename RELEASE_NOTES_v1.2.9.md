# Guildhest Looper v1.2.9

- Removed Rotation Solver Reborn as a required dependency.
- Guildhest Looper now uses BossMod/VBM only: activates `VBM Default` job autorotation and `VBM AI` automatic targeting/movement presets together.
- Verifies both presets through the public BossMod preset IPC and reactivates them if they are changed while the loop runs.
- Restores the previous BossMod preset selection on stop when it has not been manually changed.
- Retains the in-duty highest-maximum-HP boss target lock and all existing queue, commendation, message, reconnect, and statistics features.

Requirement: the original BossMod/VBM build must expose the preset-list IPC and provide both `VBM Default` and `VBM AI` presets. Current BossMod Reborn builds without these interfaces/presets are not considered a drop-in replacement for the original VBM rotation.
