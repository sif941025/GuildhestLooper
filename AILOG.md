# Guildhest Looper — AI Development Log

## 2026-12-15 — v1.2.18 UI refinement

- User supplied a screenshot of the current Guildhest Looper UI and requested a UI optimization.
- Updated `MainWindow` default size from 760×760 to 860×720.
- Refined the header hierarchy and reduced redundant subtitle emphasis.
- Reworked the runtime panel into a compact status/action row with a clearly aligned start/stop button.
- Increased BossMod and VNAV dependency card height from 96px to 104px and clarified their labels.
- Applied the same layout changes to English and Traditional Chinese interfaces.
- Bumped testing assembly version to 1.2.18.0 and updated `GuildhestLooper.json`.
- Updated the main `pluginmaster.json` testing channel to point to `testing-v1.2.18`.

### Commits
- UI source: `f827d8c51ef752e28bba0e2bcce180042f978d8f`
- Testing project version: `4c719535196358183865932e2ac1781eeb30f89b`
- Testing manifest version: `25f9208af862c6f46cc7ac0ca04639400d0e49e5`
- Main pluginmaster testing pointer: `2a6bc85c54dc5aa07ce3ff137649b199f4dfe6b8`

### Verification status
- GitHub Actions testing build run: `49515633009` (verify final result before distributing).
- Do not promote to stable until the user tests the in-game layout and confirms it.

### Next steps
1. Confirm GitHub Actions build succeeds and `testing-v1.2.18` release contains `latest.zip`.
2. User installs/updates through the testing repository and checks the English and Traditional Chinese layouts at their normal Dalamud window size.
3. If the top cards still clip, revisit minimum window size and dynamic child heights before stable release.


## 2026-12-15 — v1.2.19 dependency text clipping fix

- User reported that BossMod/VNAV dependency card text was vertically clipped in the live Dalamud UI.
- Root cause: dependency child windows were fixed at 104px and explicitly disabled scrollbars, so wrapped status strings could be clipped at the bottom.
- Increased both dependency card heights to 152px, restored normal child scrolling, and added spacing before the tab bar in both English and Traditional Chinese renderers.
- Bumped testing version to 1.2.19 and updated testing manifest plus main pluginmaster testing pointer.
- Source commit: `264cdb842a9dbd82c918fadd7d9543b105aaa7c9`
- Project version commit: `4b3b5f95fccf903ae2bac4bbc7a6d93f2e3a249b`
- Manifest commit: `5095e373910ec06d8e41f2924d109cb316f868e7`
- Pluginmaster pointer commit: `f652e93861a983b32831ed8008ea7e6590e7cc65`
- Verify the testing build and in-game rendering before promoting to stable.
