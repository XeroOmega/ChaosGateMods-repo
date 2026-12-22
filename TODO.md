# ChaosGateMods TODO & Status

## Completed (2026-12-21)
- [x] **UiSuite Main Menu `##UiMenu` SelfPlaced keys:** Updated `MenuWindow`, `ButtonWindow`, `ScreenWindow`, and `PageWindow` to include `##UiMenu` so `HudEditor` moves and clicks align cleanly.
- [x] **HudEditor `context.RequestHudLayout(true)`:** Added reflection call in `HudEditor/Plugin.cs` `Initialize()` for Friday's ChaosGate launcher update (`pr3-fixes`).
- [x] **HudEditor Client HUD Scale != 1.0:** Added multi-scale `HudClipRule` ranges for `status`, `prompts`, and `minimap` in `HudEditor/Config.cs`.
- [x] **SmoothFields Hot Reload (`ChaosGate` branch `smoothfields-hotreload`):** Kept stock pipeline alongside smoothed pipeline, hooked `vkCreateGraphicsPipelines` / `vkCmdBindPipeline` / `vkDestroyPipeline`, and added live `overlay.ini` rebuild.
- [x] **VirtualHitboxes (`1.0.0`) Phase 1:** Core plugin, `Ctrl+F6` light-green editor overlay, MenuSkin hover highlights, `DrawSettings()`, and `VirtualHitboxesLink.cs`.

## Remaining
[x] **Test VirtualHitboxes `1.0.0` in-game:** Verify `Ctrl+F6` overlay, drag/resize handles, key binding (`VkCode`), and normal-play MenuSkin hover highlight.
[x] **Wire `VirtualHitboxesLink.cs` into `UiSuite` (Phase 2):** Auto-publish `UiMenu` (Main Menu, Sub-menus, Item/Key/Discard, Card, Member Address) text/button rects and window anchors to `VirtualHitboxes`.
[x] **Regenerate `repo.json`, `repo-core.json`, & `SHA256SUMS.txt`:** Run `tools/make_repo_json.py` and `sha256sum` after testing `VirtualHitboxes` and `UiSuite` so all zips are hashed and ready to push.
