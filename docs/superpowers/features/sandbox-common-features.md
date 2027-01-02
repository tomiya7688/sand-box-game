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
| 元に戻す・やり直し（Undo / Redo） | 実装済 | Luanti、建築系 MOD（UndoJournal。Ctrl+Z / Ctrl+Y） |
| 建築: 範囲のコピー（選んで保存し、置く） | 実装済 | 既存ゲームとの比較は未確認（src/Core/Structures/StructureCapture.cs、tests/Core.Tests/StructureCaptureTests.cs） |
| 建築: 高さ固定（水平層ロック） | 実装済 | 既存ゲームとの比較は未確認（src/Core/Input/LayerLock.cs、tests/Core.Tests/LayerLockTests.cs） |
| 建築: 断面表示（上の層を隠す） | 実装済 | 既存ゲームとの比較は未確認（src/Core/Rendering/CutView.cs、tests/Core.Tests/CutViewTests.cs） |
| 建築: 素材リスト（必要な素材の数） | 実装済 | 既存ゲームとの比較は未確認（src/Core/Structures/MaterialCount.cs、tests/Core.Tests/MaterialCountTests.cs） |
| 持ち物（インベントリ）画面 | 未実装 #344 | 全作品 |
| 掘ると素材が手に入る（drop） | 未実装 #297 | 全作品 |
| 道具と採掘の段階 | 未実装 #297 | Minecraft、Terraria |
| 作業台・クラフト | 実装済 | 全作品（mods/base/blocks/workbench.json、mods/base/recipes/、tests/Core.Tests/WorkbenchRealModCraftTests.cs） |
| 昼と夜の変化 | 未実装 #401 | 全作品 |
| 天気 | 未実装 #268 | Minecraft、Terraria |
| 効果音 | 未実装 #280 | 全作品 |
| モブ（敵・動物） | 未実装 #175 | 全作品 |
| 体力・死亡・復活 | 未実装 #309 | Minecraft、Terraria |
| 空腹 | 実装済 | Minecraft、Luanti（mods/base/behaviors/bread.json の restore_hunger、tests/Core.Tests/HungerTickTests.cs。数値は mods/base/stats の JSON で定義、tests/Core.Tests/StatModTests.cs、#310） |
| 水の流れ | 未実装 #299 | 全作品 |
| 溶岩の流れ | 未実装 #299 | Minecraft、Terraria |
| 火の広がり | 未実装 #298 | Minecraft、Terraria |
| ハーフブロック | 実装済 | 全作品（mods/base/blocks/slab.json） |
| はしご | 実装済 | 全作品 |
| チェスト（中身） | 実装済 | 全作品（src/Core/Containers/、mods/base/behaviors/chest.json の container、tests/visual/scenarios/chest-contents.json。最小版: 右クリックで 1 個ずつ出し入れ） |
| 松明・光源 | 実装済 | 全作品（mods/base/blocks/torch.json。block の light） |
| ベッド | 未実装 #314 | Minecraft、DQB2 |
| 設定画面 | 未実装 #307 | 全作品（docs/superpowers/specs/2026-12-25-settings-compare.md） |
| ポーズ画面（メニュー） | 実装済 | 全作品 |
| 自動保存 | 実装済 | 全作品（src/Core/Storage/AutosaveRunner.cs、tests/Core.Tests/ChunkSaveFailureWorldInfoTests.cs） |
| 自然な地形の生成 | 実装済 | 全作品（src/Core/Generation/TerrainOneGenerator.cs、tests/Core.Tests/TerrainOneTimingTests.cs、tests/Core.Tests/TerrainOneGeneratorTests.cs、台本 tests/visual/scenarios/visual-terrain1.json） |
| 水中の移動 | 未実装 #243 | 全作品 |
| 飛ぶ以外の移動（歩く・跳ぶ・重力） | 実装済 | 全作品 |
| 木と葉の成長（苗木） | 未実装 #315 | Minecraft、Terraria |
| 作物・畑 | 未実装 #313 | Minecraft、Terraria、Luanti |
| 地下の洞窟 | 未実装 #316 | 全作品 |
| 写真（スクリーンショット） | 未実装 #317 | Minecraft |
| マルチプレイ | 未実装 #318 | 全作品 |
| コマンドの DSL（動きを書く言語） | 未実装 #319 | 全作品（マイクラのコマンドブロック） |
| 釣り | 未実装 #332 | Minecraft、Terraria |
| 看板（文字を書く） | 未実装 #333 | Minecraft、Terraria（src/Core/Text/SignText.cs は文字の検査のみ。看板ブロックは無し） |
| 乗り物（ボート・トロッコ） | 未実装 #334 | Minecraft、Terraria（トロッコのみ。Terraria はボートの記載なし） |
| 支えを失ったブロックが落ちる | 実装済 | Minecraft、Terraria（砂・赤い砂・砂利。mods/base/behaviors/gravity.json の効果 fall） |
| 隣のブロックで形が変わる（柵・ガラス板） | 未実装 #336 | Minecraft（Terraria は記載なし） |
| レバー・感圧板による配線 | 未実装 #337 | Minecraft、Terraria（レバーとボタンは mods/base/behaviors/lever.json、button.json で実装済み。感圧板は無し） |
| 落下ダメージ | 実装済 | Minecraft、Terraria（3 ブロックを超えた分だけ 1 ずつ。規則は src/Core/Player/FallDamage.cs、着地の配線は src/Core/Player/PlayerMotion.cs。落下を和らげるブロックと係数は mod の fall_multiplier。液体の中に着地すると 0。ブラウザ版は体力の表示が無いので減りは見えない。#467・#479） |
| かまど | 未実装 #468 | Minecraft、Terraria |
| バケツ（液体をすくう、置く） | 未実装 #469 | Minecraft、Terraria |
| 爆発物（TNT など） | 未実装 #470 | Minecraft、Terraria |
| 防具 | 未実装 #471 | Minecraft、Terraria |
| タイトル画面、ワールド選択 | 未実装 #472 | Minecraft、Luanti |
| パーティクル | 未実装 #473 | Minecraft |
| BGM（音楽） | 未実装 #474 | Minecraft、Terraria |
| 草の広がり（土から草へ） | 未実装 #475 | Minecraft、Terraria（上からの広がりは mods/base/behaviors/dirt.json で実装。横への広がりは未実装） |
| ポーション（時間付きの一時効果） | 未実装 #522 | Minecraft あり / Terraria あり |
| 地図 | 未実装 #523 | Minecraft あり / Terraria あり |
| 武器と攻撃 | 未実装 #524 | Minecraft あり / Terraria あり |
| ボス | 未実装 #525 | Minecraft あり / Terraria あり |
| 鍵・施錠 | 未実装 #526 | Minecraft なし / Terraria あり |
