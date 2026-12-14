# Guildhest Looper v1.2.12

- Replaced native forward Auto-run with vnavmesh pathfinding to the currently locked highest-maximum-HP Boss.
- Stops outside the Boss and player hitboxes using a calculated approach range.
- Temporarily suppresses BossMod AI movement while VNAV is navigating, then hands movement back to BossMod AI after reaching range.
- Waits for the duty navmesh to load and retries pathfinding when necessary.
- Added a default-enabled Automation setting to use VNAV for Boss approach.
- Requires vnavmesh when VNAV Boss approach is enabled; RSR remains unnecessary.
- Retains all existing Duty Finder, BossMod VBM-only combat, target lock, commendation, messaging, statistics, and one-second re-queue features.
