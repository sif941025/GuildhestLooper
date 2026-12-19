<p align="center"><img src="https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/docs/assets/sif-shifts-logo.webp" width="120" alt="SIF Shifts logo"></p>

<p align="center"><strong>SIF SHIFTS · FFXIV DALAMUD PLUGINS</strong></p>

# Poetics Factory

A Dalamud plugin for the **The Porta Decumana** Poetics farming workflow, supporting Party Duty Finder and NPC Duty Support.

**Public Beta:** `v0.0.83` · **Dalamud API:** 15 · **Target framework:** `net10.0-windows`  
[Download Poetics Factory v0.0.74 Beta](https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.83/poetics-factory-latest.zip) · [Beta release notes](https://github.com/sif941025/PoeticsFactory/releases/tag/beta-v0.0.83)

**v0.0.68 Gear weapon visibility fix:** restored the missing Level 90 Credendum weapons and Paladin shield to the supported Poetics Item ID catalogue. The Gear tab now has a combined **Weapons (Main Hand + Off Hand / Shield)** filter, while retaining each individual slot filter.

**v0.0.68 authoritative equipped-item detection:** the gear planner and equip verifier use Dalamud `IGameInventory.GetInventoryItems(EquippedItems)` as the primary source, keyed by `GameInventoryItem.InventorySlot` and `BaseItemId`, then resolve symbolic links through the native backing item address and cross-check the native EquippedItems container. The same map is used for planning, already-equipped checks, protected-slot checks and owned-count calculations. If a Sage MainHand item such as Item 35779 is already in slot 0, the equip step is marked complete instead of searching the 15 bag/Armoury containers. The header now displays the actual assembly version.

**v0.0.66 AutoDuty Leveling natural-stop handoff:** after you confirm Intelligent Leveling while AutoDuty is running, Poetics Factory observes the AutoDuty Leveling loop. If AutoDuty naturally stops while still configured as Looping with Support/Trust duty mode, and the next level-eligible duty requires a higher live average iLvl, Poetics Factory takes over after the current duty and queue clear. It preflights the complete AutoDuty recovery IPC path while the loop is still running, does not send a redundant Stop after a natural stop, and restores AutoDuty's built-in automatic Support/Trust Leveling after gear verification.

**v0.0.64 AutoDuty automatic Leveling recovery:** Poetics Factory checks the required AutoDuty IPCs before stopping the route. After gear preparation, it bootstraps AutoDuty using a current-level eligible duty, then restores its base Leveling state through `SetConfig("leveling", "Support")`. AutoDuty retains responsibility for selecting Support or Trust after level 70 based on its own Trust roster and `PreferTrustOverSupportLeveling` logic. The Trust preference is enabled through AutoDuty's own config IPC when needed.

**AI development handoff:** [Read the persistent AI_LOG.md](https://github.com/sif941025/PoeticsFactory/blob/main/AI_LOG.md) before making changes. Append a dated entry after each significant code change, test, CI result or release.

**SIF Shifts collection:** [Product website](https://sif941025.github.io/GuildhestLooper/) · [FFXIV Launcher Enhancer](https://github.com/sif941025/FFXIVLauncherEnhancer) · [Enhancer product page](https://sif941025.github.io/GuildhestLooper/launcher-enhancer/) · [Guildhest Looper](https://github.com/sif941025/GuildhestLooper)

> Third-party community plugin; not affiliated with Square Enix. Automated gameplay may be subject to the game's rules and plugin policies. Use at your own discretion.

## Plugin overview

| Plugin | Purpose | Current channel |
|---|---|---|
| [Guildhest Looper](https://github.com/sif941025/GuildhestLooper) | Repeated Under the Armor guildhest runs | Stable `v1.2.17` |
| **Poetics Factory (Beta)** | The Porta Decumana Poetics farming and AutoDuty gear handoff | Public Beta `v0.0.74` |

## Features

- Runs The Porta Decumana through Party Duty Finder or NPC Duty Support.
- Displays the live Allagan Tomestone of Poetics balance.
- Provides farming thresholds and reserve settings.
- Includes the five primary Poetics gear vendors and map positions: Auriana (Ironworks), Hismena (Shire), Enna (Scaevan), Aymark (Cryptlurker) and Cihanti (Credendum). Standard gear planning requires no manual NPC recording.
- Searches item names from the active game data language (Japanese, English, German or French) and keeps Item IDs internal.
- Plans Poetics equipment globally by combat job (excluding limited jobs such as Blue Mage), with jobs grouped by role, equipment level (50/60/70/80/90), item level and slot; each checked item is automatically assigned to the correct built-in vendor.
- Fixes equipment target quantity to one; non-equipment items can use custom target quantities.
- Scans the currently open Item Exchange page, matches live offers to selected items, and calculates inventory gaps and currency costs.
- Starts a multi-vendor gear exchange automatically when the configured Poetics trigger is reached: it finishes the current duty, stops re-queueing, visits each built-in vendor needed by the checked gear list, switches Weapons / Armor / Accessories tabs, purchases missing items and verifies inventory.
- Provides one production entry point for an immediate selected-gear exchange across all required vendors, as well as the configured Poetics threshold trigger.
- Adds Intelligent Leveling: observes AutoDuty's active Leveling loop, detects when that loop naturally ends at an item-level gate, prepares the minimum supported Poetics gear upgrades, and restores AutoDuty's automatic Support/Trust Leveling after live average iLvl verification. AutoDuty remains responsible for its level-based Support-to-Trust selection. If currency is short, Poetics Factory farms The Porta Decumana (Lv.50) and repairs between runs.
- Removes the separate Developer Tools window and single-item/live-offer test controls. Purchase actions replay the native event registered on the actual button, require the UI addon to be fully loaded, and verify both the Poetics deduction and delivered inventory item before reporting success.
- Uses VNAV only before combat begins. If FFXIV reports InCombat before reaching Boss range, the current VNAV route is stopped immediately and movement/actions return to BossMod for the rest of the duty. VNAV cannot restart after dodges, knockbacks or later phase transitions.
- Supports role-based commendation in Party mode.
- Supports optional NightmareXIV Stylist gearset refresh.
- Provides `/pf`, `/pf status`, `/pf start npc`, `/pf start party` and `/pf stop`.

## Requirements

- Final Fantasy XIV with Dalamud enabled.
- Dalamud API 15 compatible environment.
- Original BossMod/VBM.
- vnavmesh.
- TextAdvance with its external-control IPC available.
- NightmareXIV Stylist is optional.
- Skippy is optional and recommended for players who use cutscene skipping. Install it from Hako's repository: `https://raw.githubusercontent.com/BoxuChan/Hako/main/repo.json`. The Skippy safety gate blocks commencement only when public-party protection is required and still unverified; when required, Poetics Factory temporarily disables Skippy and restores its prior enabled state after leaving.

Plugins must be enabled and loaded; merely installed is not sufficient.

## Public Beta and Dalamud installation

Poetics Factory v0.0.74 is distributed as a public Beta through the SIF Shifts shared Dalamud custom repository. It is a pre-release build, not a stable release. Players can also download the ZIP directly from the Beta release link above. The public Beta includes optional Skippy cutscene-safety integration; because Skippy only exposes read-only configuration IPC, Poetics Factory pauses the whole plugin for covered duties and restores it afterwards. v0.0.74 also fixes the Commence gate and limits VNAV to one initial approach per duty, leaving combat movement to BossMod.

## Install in Dalamud (shared custom repository)

Repository URL:

`https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json`

1. In FFXIV, open Dalamud settings with `/xlsettings`.
2. Open the **Experimental** tab.
3. Paste the repository URL into **Custom Plugin Repositories** and save.
4. Open `/xlplugins` and search for **Poetics Factory (Beta)**.
5. Install it directly from the custom repository. You do **not** need to enable Dalamud's Testing-plugin option for the public Beta channel.

Both SIF Shifts plugins use the same custom repository URL.

> **Beta notice:** AutoDuty handoff, equipped-item verification, Party Finder auto-confirmation and BossMod/VNAV movement ownership still require live FFXIV testing. v0.0.74 uses VNAV only before combat; if combat starts before reaching Boss range, VNAV stops immediately and BossMod controls movement thereafter, including dodges and knockbacks. Skippy is temporarily disabled only when public-party protection is required. Report the exact plugin version shown in the window and include the complete Poetics Factory diagnostic when reporting problems.

## Commands

| Command | Action |
|---|---|
| `/pf` | Open the plugin window |
| `/pf status` | Show Poetics and dependency status |
| `/pf start npc` | Start the NPC Duty Support loop |
| `/pf start party` | Start the Party Duty Finder loop |
| `/pf stop` | Stop the active loop |

## Built-in vendor routing

The Gear tab is a global checklist with bulk selection for the current filters, a clear-all action across every saved job/level/slot/vendor, per-item remaining quantities, and default protection against buying gear already owned. Normal gear is limited to one owned copy and rings to two; turn off protection to request extras. Each selected item is assigned to its built-in vendor automatically. The Exchange tab lists those five vendor profiles; when the player targets a known NPC and opens its Item Exchange window, the matching profile is selected automatically.

When the configured Poetics trigger is reached, the farming controller completes the current duty and stops re-queueing. The exchange controller then visits each required vendor (Lv.50–90), purchases the checked items that are still missing, switches the relevant shop pages and verifies both the Poetics deduction and inventory delivery. The Gear tab also provides a production action to start the same selected-gear exchange immediately. The previously selected farming mode resumes automatically after the complete exchange workflow is verified.

The vendor map positions also support nearest-aetheryte lookup through Lifestream. When the Poetics trigger is reached, the plugin finishes the current duty, stops the farming loop, then automatically travels to the required vendors and exchanges the checked items. After all required vendor exchanges are verified, the previous farming mode resumes automatically. If an exchange fails or is cancelled, farming remains paused and reports the reason.

When starting inside an ongoing duty, the plugin allows continuation after verifying The Porta Decumana and no more than one human player; this also handles Duty Support lists that omit the local player. Multiplayer duties remain blocked. A blocked status displays the detected content ID, territory ID and human-player count. In-game validation of this path and the new purchase-count protections is still required.

## Runtime integrations

- **BossMod/VBM** — combat autorotation and AI.
- **vnavmesh** — navigation service.
- **TextAdvance** — external-control IPC temporarily enables dialogue skipping and cutscene skip confirmation while the farming loop is active, then releases control. Other settings remain user-configured.
- **NightmareXIV Stylist** — optional gearset refresh. It only refreshes using items already available to the character.
- **AutoDuty** — optional gear-exchange bridge; the user must select Leveling mode in AutoDuty. Poetics Factory cannot read or toggle that mode through AutoDuty's current public API.

## Limitations and testing status

- The multi-vendor workflow spans all required built-in vendor locations and switches the required Currency Exchange tab and InclusionShop category/subcategory for every checked item. The separate Developer Tools and live-offer test pathways have been removed.
- Currency Exchange purchases use the native item-bearing SelectYesno data (item ID and item name fields). Before confirming, the plugin verifies the requested item ID (including the client's +500,000 encoded form), localized item name, Poetics currency wording (including English singular/plural) and exact total cost, then replays the native event registered on the actual Yes button through the owning Addon's ReceiveEvent. The prompt must be fully loaded before this is attempted. The automatic state machine no longer depends on the NPC remaining targeted after a request. If the game closes the parent shop after a confirmed purchase, the plugin reopens that vendor's exchange before processing the next queued item. A zero-cost or mismatched prompt is left untouched, and purchase requests are never resent automatically.
- The planner identifies augmented Poetics gear through stable game Item IDs and uses the current client language only for display. Unaugmented legacy pieces are not offered as direct Poetics shop purchases.
- Stylist does not purchase missing items.
- CI build/package success is not the same as live-client validation. Duty registration, solo-duty continuation, the AutoDuty pause/exchange/resume bridge, cutscene detection, VNAV-to-BossMod hand-off, TextAdvance control ownership and Stylist hand-off still require in-game testing.

## Build from source

Requirements: Windows, .NET 10 SDK and Dalamud SDK 15 development libraries.

```powershell
dotnet restore PoeticsFactory.csproj
dotnet build PoeticsFactory.csproj -c Release
```

The GitHub Actions workflow builds the plugin, verifies the DLL/manifest version match and publishes a testing release.

## Version history

See [CHANGELOG.md](CHANGELOG.md) and [GitHub Releases](https://github.com/sif941025/PoeticsFactory/releases).

## License

[MIT License](LICENSE)

---

## 繁體中文

Poetics Factory 是一款用於 **終末神殿（The Porta Decumana）** 詩學農場流程的 Dalamud 插件，支援玩家隊伍 Duty Finder 與 NPC Duty Support。

**目前測試版本：** `v0.0.52` · **Dalamud API：** 15 · **目標框架：** `net10.0-windows`

### 功能

- 透過 Party Duty Finder 或 NPC Duty Support 執行終末神殿。
- 顯示即時詩學點數。
- 提供農場門檻、保留數量與裝備策略設定。
- Gear 頁可跨所有職業、等級、欄位及商人一次清除勾選，職業下拉選單依職能分組。
- 支援過場判斷，VNAV 只在戰鬥開始前執行初始接近；若 FFXIV 在抵達 Boss 攻擊距離前回報 InCombat，會立即停止 VNAV 並交回 BossMod，該場副本後續不再啟動 VNAV。
- Party 模式支援職能推薦。
- 可選擇整合 NightmareXIV Stylist 更新裝備套裝。
- 新增 AutoDuty 練等整合：需先在 AD 開啟並運行 Leveling 模式。副本外、且沒有排隊時，Poetics Factory 可暫停 AD、兌換已勾選裝備；Stylist 確認已更新套裝後會自動恢復 AD，否則需手動換裝後按「Resume AutoDuty」。
- 提供 `/pf`、`/pf status`、`/pf start npc`、`/pf start party`、`/pf stop` 指令。

### 內建詩學商人與裝備規劃

Gear 頁籤是一份全局裝備清單，不需要手動記錄或選擇 NPC。插件內建五個主要詩學裝備商人：Lv.50 Auriana（Ironworks／Mor Dhona）、Lv.60 Hismena（Shire／Idyllshire）、Lv.70 Enna（Scaevan／Rhalgr's Reach）、Lv.80 Aymark（Cryptlurker／Eulmore）、Lv.90 Cihanti（Credendum／Radz-at-Han）。勾選裝備時，會依裝備系列、需求等級與 Item ID 自動分配到正確商人。

內建商人座標可供 Lifestream 查找最近乙太之光；詩學門檻觸發或手動啟動後，插件會完成離開副本、傳送、VNAV 接近 NPC、跨商人兌換及恢復流程。

### 相依插件

- **BossMod/VBM**：戰鬥循環與 AI。
- **vnavmesh**：尋路服務。
- **TextAdvance**：透過 External Control IPC，在農場流程執行期間暫時啟用對話跳過與過場確認，停止後釋放控制權；其他設定仍由使用者自行管理。
- **NightmareXIV Stylist**：選用的裝備套裝更新功能。
- **AutoDuty**：選用的整合插件。必須先在 AutoDuty 選擇練等模式；目前公開介面無法讀取或切換此模式。整合功能會在副本外暫停 AD，兌換裝備後等待 Stylist 更新套裝或使用者確認已手動換裝，再恢復 AD。

### 目前已實作的兌換功能

- 五個內建詩學商人均有預設 NPC Base ID、所在區域與導航位置；可從 Exchange 頁選擇商人，使用 Lifestream 前往最近乙太之光，再由 VNAV 接近 NPC 前方的互動位置。只會在實際互動距離內與 NPC 互動。
- 使用當前遊戲客戶端語言的遊戲資料搜尋物品名稱（日／英／德／法）；Item ID 僅供程式內部比對，不需要使用者輸入。
- Gear 頁籤可依職能分組的戰鬥職業、裝備等級 50／60／70／80／90 與裝備欄位篩選，勾選要加入兌換清單的項目；「清除全部選擇」會清空所有職業、等級、欄位及商人的勾選。
- 裝備目標數量固定為 1；非裝備道具可自訂目標持有數量。
- 讀取目前開啟的 Item Exchange 頁面，將清單中的商品與選取的 Item 對應，計算缺少數量及目前兌換貨幣成本。
- 當詩學數量達到「Start purchase at Poetics」門檻時，會先完成目前副本並停止下一輪排隊，再依勾選清單自動前往需要的詩學商人，逐站開啟交易介面、切換分頁、兌換尚未持有的裝備並驗證背包數量。
- Gear 頁提供正式的「Start selected-gear exchange」操作，可立即跨 NPC 兌換所有已勾選且尚未持有的裝備；會使用真實詩學並保留設定的詩學保留量。
- 已移除獨立測試視窗、單件購買測試與即時商品測試。購買核心會核對原生確認視窗的商品 ID、名稱、貨幣及總成本，並且必須同時驗證詩學扣除與裝備入包才會回報成功。

### 目前限制

- 手動啟動與詩學門檻觸發共用同一條正式跨 NPC 購買流程，依勾選物品自動切換 Currency Exchange 的 Weapons → Armor → Accessories 分頁，以及 InclusionShop 的分類／子分類。
- 跨 NPC 兌換完成後，刷本會維持停止狀態；需要再次開始農場時，請手動啟動。
- Currency Exchange 同時讀取標準 AtkValue 版位與部分客戶端使用的前移兩格版位（1064/454/1308），依目標 Item ID 與有效商品資料選擇正確資料組。分頁與 Yes 按鈕只派送所屬 addon 上註冊的 ButtonClick 事件，保留原始事件鏈與旗標，不再派送任意事件或修改事件內容。購買後若商店關閉，會重新開啟同一商人以繼續佇列；成功仍須驗證背包數量增加才回報。
- 裝備候選使用遊戲內 Item／ClassJob／裝備欄位資料表，Poetics Item Series 的分類仍需要不同語言客戶端與版本實測。
- Stylist 不會購買角色尚未持有的物品。
- CI 編譯與封裝成功不代表遊戲內測試完成；副本登記、Skippy 自動停用與恢復、出發確認、戰鬥開始時即停止 VNAV 並交回 BossMod、TextAdvance 控制權及 Stylist 整合仍需實測。

### 安裝

**選配插件：Skippy（建議）**。Skippy 可以獨立設定多種動畫／過場跳過分類。官方專案：[BoxuChan/Skippy](https://github.com/BoxuChan/Skippy)。在 Dalamud 自訂插件來源加入 `https://raw.githubusercontent.com/BoxuChan/Hako/main/repo.json` 後搜尋 Skippy。Poetics Factory 會讀取 Skippy 公開 IPC，並使用官方 `/skippy off`、`/skippy on` 指令，在多人 Party Finder 進本前暫時停用，離開後恢復原本啟用狀態。由於 Skippy 的公開 IPC 只有讀取功能，這項整合暫時停用整個 Skippy 插件，而不是改動個別跳過選項。

真人排本安全功能預設啟用，只有在偵測到多名真人玩家、且安全保護確實需要時才會阻擋出發；保守套用於所有符合條件的 Party Finder 隊伍（包括預組隊伍）。目前公開隊伍 API 沒有可靠欄位區分隨機配對與預組隊伍。若未安裝 Skippy，插件仍會使用原本的隊友過場偵測及 BossMod 攻擊鎖。

兩個 SIF Shifts 插件共用同一個 Dalamud 自訂插件來源：

`https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json`

在遊戲內輸入 `/xlsettings`，進入 Experimental，將網址加入 Custom Plugin Repositories 並儲存；接著輸入 `/xlplugins` 搜尋 Poetics Factory (Beta)。目前公開 Beta 位於一般 Install／Update 通道，不需要啟用 Testing Builds。

### 編譯

在 Windows 安裝 .NET 10 SDK 與 Dalamud SDK 15，於專案目錄執行：

```powershell
dotnet restore PoeticsFactory.csproj
dotnet build PoeticsFactory.csproj -c Release
```

### 授權

本專案採用 [MIT License](LICENSE)。
