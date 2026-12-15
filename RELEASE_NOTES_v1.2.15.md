# Guildhest Looper v1.2.15（測試版）

## 修正
- 重新發布測試版，使用全新版本號與 Release 標籤，避免覆寫既有測試版資產時發生 GitHub Release 資產刪除失敗。
- 加入打包版本驗證：確認專案版本、套件 JSON AssemblyVersion 與 DLL AssemblyVersion 三者完全一致，不一致時直接中止發布。
- 保留 v1.2.14 的 English／繁體中文語言切換與設定保存功能。

## 測試重點
1. 確認 Dalamud 可正常更新及載入 Guildhest Looper。
2. 確認語言選擇可切換並在重啟後保留。
3. 確認公會令循環、BossMod/VBM 與 VNAV 功能正常。
