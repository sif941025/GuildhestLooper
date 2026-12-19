<p align="center"><img src="https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/docs/assets/sif-shifts-logo.webp" width="120" alt="SIF Shifts logo"></p>

<p align="center"><strong>SIF SHIFTS · FFXIV DALAMUD PLUGINS</strong></p>

# Guildhest Looper

A Dalamud plugin for repeatedly queueing the **Under the Armor** guildhest through Duty Finder.

**SIF Shifts collection:** [Product website](https://sif941025.github.io/GuildhestLooper/) · [FFXIV Launcher Enhancer (Windows app)](https://github.com/sif941025/FFXIVLauncherEnhancer) · [Enhancer product page](https://sif941025.github.io/GuildhestLooper/launcher-enhancer/) · [Poetics Factory source](https://github.com/sif941025/PoeticsFactory) · [Poetics Factory product page](https://sif941025.github.io/GuildhestLooper/poetics-factory/)

**Latest stable version:** `v1.2.24` · **Testing channel:** `testing-v1.2.24` · **Dalamud API:** 15 · **Target framework:** `net10.0-windows`

> Third-party community plugin; not affiliated with Square Enix. Automation may be subject to the game's rules and plugin policies. Use at your own discretion.

## Plugin overview

| Plugin | Purpose | Current channel |
|---|---|---|
| **Guildhest Looper** | Repeated Under the Armor guildhest runs | Stable `v1.2.24` |
| [**Poetics Factory**](https://github.com/sif941025/PoeticsFactory) | The Porta Decumana Poetics farming workflow | Public Beta `v0.0.80` |

## Features

- Repeatedly queues Under the Armor through Duty Finder.
- Automatically accepts the Duty Finder confirmation popup.
- On entering a duty, non-tank jobs wait for the opening barrier to clear and the party tank to advance before approaching the Boss; tank jobs retain the one-time far-side opening route. Then uses vnavmesh pathfinding and hands combat movement back to BossMod AI.
- User-confirmed in-game check: VNAV boss approach, Boss target lock, and handoff to BossMod AI are working normally in the user's setup.
- Automatically gives a commendation, with preferred-target and role-based fallback.
- Tracks completed runs, plugin-session commendations received and average commendations received per duty per character.
- Optionally leaves the duty after a configurable delay.
- Sends optional, user-configurable party-channel greetings on duty entry and duty completion.
- Requires the original BossMod/VBM plugin with the built-in `VBM Default` and `VBM AI` presets; Rotation Solver Reborn is not required.
- Activates BossMod's `VBM Default` job autorotation and `VBM AI` automatic targeting/movement presets together. For non-tanks, temporarily pauses global AI, deactivates the separate VBM AI auto-target preset, and waits for the tank's engagement and subsequent movement before beginning the VNAV approach. The tank position baseline is captured only after the engagement signal. Tank jobs retain the one-time far-side opening route. VNAV then stops outside the Boss/player hitboxes and returns movement to BossMod.
- Blocks the loop if required integrations cannot be prepared; attempts to restore settings changed by the plugin when stopped.
- Uses Dalamud Echo chat notifications for commendation results.
- Defers and retries configuration saves when the shared Dalamud SQLite database is temporarily locked by another client.
- Keeps the loop enabled while logged out/disconnected and resumes only after the same character reconnects and BossMod VBM autorotation/AI are ready.

- Sets inter-duty re-queue delay to a default and minimum of 1 second (maximum 120 seconds).

## Requirements

- Final Fantasy XIV with Dalamud enabled.
- Dalamud API 15 compatible environment.
- Original BossMod/VBM with `VBM Default` and `VBM AI` presets available through the public preset IPC.
- vnavmesh loaded with its public `SimpleMove.PathfindAndMoveCloseTo` IPC when VNAV Boss approach is enabled.
- .NET 10 SDK and Dalamud SDK to build from source.

Plugins must be enabled and loaded; merely installed is not sufficient.


## Install in Dalamud (custom repository)

Repository URL:

`https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json`

1. In FFXIV, open Dalamud settings with `/xlsettings`.
2. Open the **Experimental** tab.
3. Find **Custom Plugin Repositories** and paste the repository URL above.
4. Save the settings, then open the plugin installer with `/xlplugins`.
5. Search for **Guildhest Looper** and install it.

Original BossMod/VBM must be installed, enabled, and loaded. Guildhest Looper activates `VBM Default` and `VBM AI` itself. vnavmesh is also required when the VNAV Boss approach option is enabled. Rotation Solver Reborn is not required. This custom repository serves the install/update package from the latest GitHub Release.

Maintainers: run the **Build and publish Dalamud plugin** workflow from the repository's **Actions** tab after adding or updating stable source code. The workflow builds the DLL, packages the DLL and manifest as `latest.zip`, and publishes a GitHub Release. Update `AssemblyVersion` and `LastUpdate` in `pluginmaster.json` for each new plugin version so existing users receive updates.

### Testing builds

The testing channel remains available at [`testing-v1.2.24`](https://github.com/sif941025/GuildhestLooper/releases/tag/testing-v1.2.24), which uses the same non-tank opening-barrier checkpoint as Stable. Stable is now [`v1.2.24`](https://github.com/sif941025/GuildhestLooper/releases/tag/v1.2.24). Testing builds may contain changes that have not yet been promoted to Stable. Historical testing work is documented in `CHANGELOG.md`.

## Build from source

1. Clone or download this repository.
2. On Windows, run `Build.bat` from the project folder.
3. The script restores dependencies, builds Release, and copies the plugin DLL and manifest to `Build_Output/`.
4. Inspect `Build.log` if the build fails.

Project SDK: `Dalamud.NET.Sdk/15.0.0`; target: `net10.0-windows`.

## Usage

Open the plugin window with `/ghl`. Configure queue delay, VNAV Boss approach, commendation targets, duty-exit behavior, and the two optional party greeting messages. Verify BossMod VBM and vnavmesh show as available before enabling the loop. VNAV Boss approach is enabled by default; native forward Auto-run is no longer used.

## Version history

See [CHANGELOG.md](CHANGELOG.md), [v1.2.24 release notes](RELEASE_NOTES_v1.2.24.md), and [older release notes](RELEASE_NOTES_v1.0.2.md).

## License

[MIT License](LICENSE)

---

## 繁體中文

Guildhest Looper 是一款 Dalamud 插件，用於透過 Duty Finder 重複排入 **Under the Armor（裝甲之下）** 行會令。

### 功能

- 自動重複排入 Under the Armor，並接受進本確認。
- 非坦克進本後會先等待入口屏障解除、隊伍坦克進入戰鬥並開始推進，再啟動 VNAV 接近 Boss；坦克則保留原本一次性的 Boss 對側開場站位路線。抵達攻擊距離後交由 BossMod AI 接手移動。
- 自動推薦隊員，可設定多名優先目標及順序；若名單無人符合，則依職能後備選擇。
- 依角色記錄完成場數、收到／送出的推薦數，以及平均每場送出推薦數。
- 可設定延遲後自動離開任務。
- 檢查原版 BossMod/VBM 是否載入，並透過 IPC 啟用 `VBM Default` 職業循環與 `VBM AI` 自動選怪／移動預設，不再需要 RSR。
- 啟動循環時同時啟用 BossMod `VBM Default` 職業自動循環與 `VBM AI` 預設。非坦克進本時會暫停全域 AI、停用獨立的 VBM AI 自動選敵，並等待坦克進入戰鬥且開始移動後才接近 Boss；坦克則保留一次性的 Boss 對側開場路線。VNAV 抵達安全距離後再將移動控制交還 BossMod。
- 遊戲內測試已確認：VNAV 靠近 Boss、目標鎖定與 BossMod AI 移動交接在使用者環境中運作正常。
- BossMod 必要預設或 IPC 不可用時阻止循環啟動；停止時嘗試還原先前的 BossMod 預設。
- 透過遊戲 Echo 頻道回報推薦結果。

### 編譯

在 Windows 安裝 .NET 10 SDK，於專案資料夾執行 `Build.bat`。編譯產物會輸出至 `Build_Output/`，錯誤請查看 `Build.log`。

### 使用

輸入 `/ghl` 開啟插件視窗，設定排本間隔、VNAV Boss 尋路、多名推薦優先目標、訊息內容及離開任務行為。啟動循環前，確認 BossMod VBM 與 vnavmesh 顯示可用，並具備 `VBM Default` 與 `VBM AI` 預設。

### 授權

本專案採用 [MIT License](LICENSE)。
