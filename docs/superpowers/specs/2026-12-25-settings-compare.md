# 設定の比較（現状 / Minecraft / Terraria）

## 現状の確認（コード）
- グラフィックのプリセット（Low/Medium/High、キーで巡回）: 保存する。`user://graphics.json`（Main.cs:244, 255, 302）。
- マウス感度 0.003、移動速度 12、到達距離 8（PlayerController.cs:11-15）: 固定値。保存しない。
- 設置の予告（Q）: 切替のみ。保存しない。
- キー配置（WASD、Space、Shift、2、3、R、Tab、Ctrl+Z、Ctrl+Y）: 固定。変更できない。

## 比較表

| 設定 | 現状 | Minecraft | Terraria | 保存 |
|---|---|---|---|---|
| グラフィック品質（プリセット） | 有（Low/Medium/High） | Preset（[1]） | Quality（Video）（[2]） | 現状: 有 / 他: NOT VERIFIED |
| 描画距離 | プリセットに含む（2〜16 チャンク） | Render Distance（[1]） | なし | 現状: プリセット単位で有 |
| マウス感度 | 固定 0.003 | Sensitivity（[1]） | Aim Sensitivity（操作、コントローラー/タッチのみ）（[2]） | 現状: 無 |
| 視点の反転 | なし | Invert Mouse X/Y（[1]） | なし | 現状: 無 |
| 視野角（FOV） | なし | FOV（[1]） | なし | 現状: 無 |
| 全画面 / 窓 | なし | Fullscreen（[1]） | Fullscreen/Windowed、解像度（[2]） | 現状: 無 / Terraria: 解像度のみ記憶（[2]、NOT VERIFIED の詳細） |
| VSync / 最大 FPS | なし | VSync、Max Framerate（[1]） | なし（Frame Skip は別） | 現状: 無 |
| 明るさ / 照明 | なし | Brightness（[1]） | Lighting（Video）（[2]） | 現状: 無 |
| パーティクル・雲 | なし | Particles、Clouds（[1]） | Background、Heat Distortion など（[2]） | 現状: 無 |
| UI スケール | なし | GUI Scale（[1]） | UI Scale（[2]） | 現状: 無 |
| キー配置 | 固定 | Key Binds（[1]） | Keybindings（[2]） | 現状: 無 |
| 設置の予告 | Q で切替 | なし | Placement Preview（[2]） | 現状: 無 / 他: NOT VERIFIED |
| 音量（音楽・効果音） | なし | NOT VERIFIED（音量は本ページ未確認） | Music、Sound、Ambient（[2]） | NOT VERIFIED |

## 出典
- [1] https://minecraft.wiki/w/Options（Video、Controls、Mouse Settings、Accessibility の項目）。保存の対象は本ページでは確認できず NOT VERIFIED（options.txt のページは未確認）。
- [2] https://terraria.wiki.gg/wiki/Settings（Desktop の General、Interface、Video、Volume、Controls の項目）。保存の有無は本ページに記載なし（NOT VERIFIED）。

## メモ
- 現状でグラフィック以外は保存されない。感度や視野角のように、ユーザーが調整しやすい項目が無い。
- 未確認は NOT VERIFIED として残した。ゲーム内での確認は未実施（NOT RUN）。
