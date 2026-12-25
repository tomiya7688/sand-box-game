# サンドボックスの普通の機能の一覧

既存のサンドボックスゲーム（Minecraft、Terraria、Dragon Quest Builders 2、Luanti）に普通にある機能を一覧にする。
ルールは CLAUDE.md の「8c」。Stop フック（tools/feature-checklist/check.py）が、未調査の行や書式違反が残っている間は止める。

状態は次のどれか。それ以外は書式エラーになる。

- `未調査`: まだ既存ゲームで確かめていない。
- `実装済`: 動いている（テストか画面で確認済み）。根拠は src か tests の場所を参照に書く。
- `未実装 #N`: 未実装。Issue 番号を必ず書く。
- `対象外 理由`: 今回は作らない理由を書く。

| 機能 | 状態 | 参照（確かめたゲーム） |
|---|---|---|
| 基本のブロック（木・石・土・砂・草など） | 実装済 | Minecraft、Terraria、DQB2、Luanti |
| ブロックを掘る・置く | 実装済 | 全作品 |
| 扉 | 実装済 | 全作品（mods/base/blocks/door.json） |
| 階段 | 実装済 | 全作品（mods/base/blocks/stairs.json） |
| セーブとロード | 実装済 | 全作品（WorldSaveService） |
| 元に戻す（Undo） | 実装済 | Luanti、建築系 MOD（UndoJournal） |
| 持ち物（インベントリ）画面 | 未実装 #263 | 全作品 |
| 掘ると素材が手に入る（drop） | 未実装 #297 | 全作品 |
| 道具と採掘の段階 | 未実装 #297 | Minecraft、Terraria |
| 作業台・クラフト | 未実装 #308 | 全作品 |
| 昼と夜の変化 | 未実装 #249 | 全作品 |
| 天気 | 未実装 #268 | Minecraft、Terraria |
| 効果音 | 未実装 #280 | 全作品 |
| モブ（敵・動物） | 未実装 #175 | 全作品 |
| 体力・死亡・復活 | 未実装 #309 | Minecraft、Terraria |
| 空腹 | 未実装 #310 | Minecraft、Luanti |
| 水の流れ | 未実装 #299 | 全作品 |
| 溶岩の流れ | 未実装 #299 | Minecraft、Terraria |
| 火の広がり | 未実装 #298 | Minecraft、Terraria |
| ハーフブロック | 未実装 #86 | 全作品 |
| はしご | 未実装 #85 | 全作品 |
| チェスト（中身） | 未実装 #69 | 全作品 |
| 松明・光源 | 未実装 #70 | 全作品 |
| ベッド | 未実装 #314 | Minecraft、DQB2 |
| 設定画面 | 未実装 #307 | 全作品（docs/superpowers/specs/2026-12-25-settings-compare.md） |
| ポーズ画面（メニュー） | 未実装 #311 | 全作品 |
| 自動保存 | 未実装 #312 | 全作品（src と tests に該当の実装が見つからなかった） |
| 自然な地形の生成 | 未実装 #282 | 全作品 |
| 水中の移動 | 未実装 #243 | 全作品 |
| 飛ぶ以外の移動（歩く・跳ぶ・重力） | 未実装 #283 | 全作品 |
| 木と葉の成長（苗木） | 未実装 #315 | Minecraft、Terraria |
| 作物・畑 | 未実装 #313 | Minecraft、Terraria、Luanti |
| 地下の洞窟 | 未調査 | 全作品 |
| 写真（スクリーンショット） | 未調査 | Minecraft |
| マルチプレイ | 対象外 今は一人用。保存の設計メモだけある（docs/superpowers/specs/2026-12-25-multiplayer-save-note.md） | 全作品 |
