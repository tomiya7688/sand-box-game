# 設計書と計画の網羅確認

作成日: 2026-12-26
対象: `docs/superpowers/specs/*.md`、`docs/superpowers/plans/*.md`（読み取りのみ。コードは変更していない）
Issue: `gh api "repos/tomiya7688/sand-box-game/issues?state=open"` の結果（#4 〜 #319、開いているもの）

判定の意味:
- **実装**: 該当ファイルがリポジトリにあり、要件の核が入っている（パスを記載）。
- **未実装＋Issue #n**: 要件が入っていない、または一部だけで、開いている Issue がある。
- **neither**: 実装も開いている Issue も無い。

注: 「実装」は、ファイルの存在と読み取りに基づく。実行による確認（ヘッドレス、画面、実機）は行っていない。見た目の要件はすべて未確認（NOT RUN）。

## 一覧

| No | 出典 | 要件 | 判定 | 根拠（実装ファイル / Issue） |
|---|---|---|---|---|
| 1 | sandbox-core §2 ゴール | 無限に広がる地形を、ブロック単位で生成・表示・編集できる | 実装（平地のみ。起伏は #282） | src/Core/World/World.cs、src/Core/Generation/FlatTerrainGenerator.cs、NoiseTerrainGenerator.cs、#282 |
| 2 | sandbox-core §2 ゴール | 編集内容が保存され、次回起動で同じ世界に戻る | 実装 | src/Core/Storage/WorldSaveService.cs、WorldInfoStore.cs |
| 3 | sandbox-core §2 ゴール | 時間が進む仕組み（ティック）がある | 実装 | src/Core/Ticking/TickScheduler.cs |
| 4 | sandbox-core §2 ゴール | 新しいブロックや機能を、中核のコードを大きく触らずに追加できる | 実装（mod の JSON。C# 逃げ道は #256） | src/Core/Mods/ModLoader.cs、mods/base/、#256 |
| 5 | sandbox-core §3 制約 | 1 チャンク = 16 × 256 × 16 | 実装 | src/Core/World/Chunk.cs（Height = 256） |
| 6 | sandbox-core §3 制約 | 中核ロジックを Godot なしでテストできる | 実装 | tests/Core.Tests/、src/Core/ |
| 7 | sandbox-core §3 制約 | 地形ノイズのワーカースレッド化 | neither（Thread・Task が src/ に無い） | — |
| 8 | sandbox-core §2 アンチゴール | 歩き回ると重い（チャンク読込が遅く、カクつく） | 未実装＋Issue #247、#246、#120 | #247（描画・チャンク）、#246（行動エンジン）、#120（1 フレームの上限） |
| 9 | sandbox-core §2 アンチゴール | 保存データが壊れて、世界が丸ごと失われない | 未実装＋Issue #143、#146、#160、#167 | #143（読込失敗で編集を捨てる）、#146（fsync）、#160（world.json 欠損で Seed を消す）、#167 |
| 10 | block-item §2.2 | アイテムは `places_block` で置くブロックを明記する | 実装 | src/Core/Items/ItemDefinition.cs（PlacesBlock）、src/Core/Mods/ItemJson.cs |
| 11 | block-item §2.3 | 定義は mods/<名前空間>/blocks・items・behaviors の JSON。base も同じ形式 | 実装 | src/Core/Mods/ModLoader.cs、mods/base/、mods/demo/ |
| 12 | block-item §2.3 | 検証に失敗した定義だけを捨て、警告を出し、ゲームは落とさない | 未実装（一部）＋Issue #130、#116、#105、#215、#258 | 上記 Issue（形・効果・ID の検証の穴） |
| 13 | block-item §2.4 | 動きは状態機械（behaviors/*.json）で書ける | 実装 | src/Core/Behavior/BehaviorEngine.cs、BehaviorJson.cs |
| 14 | block-item §2.4 | C# を逃げ道として使える（IBlockBehavior） | 未実装＋Issue #256 | #256（src・tests・tools・mods のどこにも無い） |
| 15 | block-item §1 目的 | 建築系 mod の形式（.schematic 等）を取り込める | 未実装＋Issue #291 | #291（独自形式だけ対応） |
| 16 | block-item §1 目的 | モブの種類を増やせる土台 | 未実装＋Issue #175、#289 | #175（モブの仕組み）、#289（モブの案） |
| 17 | gimmicks §3 ゴール | 状態に入ったとき、ワールドに作用できる（ピストンを JSON だけで書ける） | 実装 | mods/base/behaviors/piston.json、sticky_piston.json、src/Core/Behavior/EffectPlanner.cs |
| 18 | gimmicks §3 ゴール | 遷移の条件に「否定」と「隣のブロック・状態」を使える | 実装 | src/Core/Behavior/BehaviorJson.cs（ConditionKeys: not、neighbor） |
| 19 | gimmicks §3 ゴール | アニメーションにイージングと回転の中心（pivot）がある | 実装 | src/Core/Animation/AnimationJson.cs（pivot、ease） |
| 20 | gimmicks §3 ゴール | 扉を蝶番で開き、風車を回し続けられる | 実装（見本）＋Issue #236 | mods/demo/behaviors/hinged_door.json、windmill.json、#236（扉の時間と当たり） |
| 21 | gimmicks §3 ゴール | 定義の誤りを、ゲームを起動せずに確かめられる | 実装（一部）＋Issue #176、#203 | tools/ModCheck/、#176（検証の弱点）、#203（綴りの誤りが無言） |
| 22 | gimmicks §3 ゴール | 見本（レバー、ボタン、ピストン、風車）を mod として同梱する | 実装 | mods/base/behaviors/lever.json、button.json、piston.json、mods/demo/behaviors/windmill.json |
| 23 | connected §2 ゴール | 塀・ガラス板が隣の同グループへ腕を伸ばして描かれる | 実装（不具合は Issue） | src/Core/Mods/ShapeJson.cs、mods/base/blocks/fence.json、glass_pane.json、#67、#158 |
| 24 | connected §2 ゴール | 階段が隣の階段の位置で内角・外角の形を変える | 実装（不具合は Issue） | mods/base/blocks/stairs.json、#133（条件付きの腕が消える） |
| 25 | connected §2 ゴール | 形の決め方を mod の JSON で書ける（コード不要） | 実装 | src/Core/Mods/ShapeJson.cs、BlockJson.cs |
| 26 | structure §2 ゴール | 手で読める小さな JSON で、ブロックの並びを保存・読込できる | 実装（上限は未整備。#265） | src/Core/Structures/StructureTemplateJson.cs、StructureStore.cs、#265 |
| 27 | structure §2 ゴール | 向きを持つブロックは、テンプレートを回すと向きも一緒に回る | 実装（不具合は Issue） | src/Core/Structures/StructureRotator.cs、#111、#140、#159、#242、#274 |
| 28 | structure §2 ゴール | 壊れたテンプレートで止まらず、退避して警告する | 実装（退避の仕組み）＋Issue #264 | src/Core/Storage/CorruptFileBackup.cs、#264（一時的な IOException で健全なファイルを退避） |
| 29 | structure §2 ゴール | テンプレートの形式・置く規則・回転は Core にあり、Godot なしでテストできる | 実装 | src/Core/Structures/（StructurePlacer.cs、StructureRotator.cs ほか）、tests/Core.Tests/ |
| 30 | structure §2 ゴール | mod のテンプレートを ModCheck で検査でき、終了コード 0/1/2 の意味を変えない | 実装（終了コードの実行確認は未実施）＋Issue #203 | tools/ModCheck/Program.cs、#203 |
| 31 | verification §1 目的 1 | エンジンと開発者ツールは自由、ゲーム内容の複製・配布・販売を禁止する LICENSE | 実装（分類の穴は Issue） | LICENSE、tools/license-check/check.sh、#134、#106、#187 |
| 32 | verification §1 目的 2 | 実入力（キーとマウス）で見た目と操作を確認できる | 実装（台本の不足は Issue） | tools/visual-check/run.sh、#178、#185 |
| 33 | verification §1 目的 3 | ビルド・テスト・mod 検証・見た目確認を GitHub Actions で回す | 実装（CI の版固定と push 時の不足は Issue） | .github/workflows/ci.yml、#210、#211、#177 |
| 34 | graphics §1・§2 目標 | Low / Medium / High の 3 段を選べ、選んだものを JSON に保存し、次回も使う | 実装 | src/Core/Graphics/GraphicsPresets.cs、GraphicsSettingsStore.cs、src/Godot/GraphicsApplier.cs |
| 35 | graphics §2 目標 | 壊れた設定ファイルでも落ちない | 未実装＋Issue #144、#164 | #144（不正値で設定が消える）、#164（一時的な読込失敗で設定が消える） |
| 36 | art-editor §3 目標 | Core に canvas・レイヤー・描画ツール・履歴・保存・PNG 出力を置き、xUnit で守る | 実装 | src/Core/Art/（ArtCanvas.cs、ArtHistory.cs、ArtFileStore.cs、PngEncoder.cs ほか）、tests/Core.Tests/ |
| 37 | art-editor §3 目標 | ゲーム内から開くエディタ画面を作る | 実装 | src/Godot/Art/ArtEditorScreen.cs、ArtSavePanel.cs |
| 38 | art-editor §3 目標 | 描いた絵を atlas に入れ、ブロックの面に貼る | 実装 | src/Godot/Visual/ArtTileLoader.cs、AtlasTextureBuilder.cs、#217（土の絵の色） |
| 39 | art-editor 段階 4 | PNG の取り込み（import_image、既存の画像から描き始める） | 未実装＋Issue #114 | #114（Godot 側の入口） |
| 40 | art-editor 段階 5 | 4 枚並べて継ぎ目を見るプレビュー | 未実装（Godot から未呼び出し）＋Issue #257 | #257（ArtTile.Tile2x2 はテストからのみ） |
| 41 | art-editor §7 保存 | PNG と JSON の保存で、編集側と読込側の内容が食い違わない | 未実装＋Issue #219、#220 | #219（JSON 先行の上書き）、#220（fsync 無し） |
| 42 | visual §1.2 ゴール A | 立体感（光と面の差） | 実装（見た目は未確認 NOT RUN） | src/Godot/Visual/EnvironmentBuilder.cs、SunBuilder.cs |
| 43 | visual §1.2 ゴール B | 空気感（空・霧・色調） | 実装（天頂の色は未確認）＋Issue #239、#266 | src/Godot/Visual/EnvironmentBuilder.cs、#239、#266 |
| 44 | visual §1.2 ゴール C | 水の質（半透明・深さ色・波） | 実装（値は未照合）＋Issue #49、#214、#48、#276 | src/Godot/Visual/WaterMaterialFactory.cs、src/Godot/Visual/Shaders/、#214（仕様と実装の値の食い違い） |
| 45 | visual §7 完了条件 | 影を有効にするか、しないかの結論を残す | neither（影の結論を残した記録が無い。影の既定値も未決） | — |
| 46 | visual §8 未決 | 草の上の地平線に細い明るい線が出ない | 未実装＋Issue #4、#26、#28 | #4（地平線）、#26（横の細い線）、#28（継ぎ目） |
| 47 | visual §8 未決 | 参照にする作品（Terabit）の特定と、見た目の方針を決める | 未実装＋Issue #31 | #31（見た目の方針を決めて試作） |
| 48 | devkit-split §目的 1・3 | 台本と検査を tools/DevKit へ移し、環境変数の読取りをゲーム本体から外す | 実装 | tools/DevKit/Verification/、tools/DevKit/Godot/、tools/devkit-boundary-check.sh |
| 49 | min-blocks-json-split | 鉄鉱石・金鉱石・銅鉱石・溶岩・銅ブロックを追加する | 実装 | mods/base/blocks/iron_ore.json、gold_ore.json、copper_ore.json、lava.json、copper_block.json（commit 075ba66） |
| 50 | min-blocks / generic-effects #297 | 掘ると入手する（drop）、道具の条件（requires_tool） | 未実装＋Issue #297 | #297（drop・道具。現在は採掘で入手が無い） |
| 51 | generic-effects #298 | 効果 become（自分のマスを別のブロックへ置き換える） | 未実装＋Issue #298 | src/Core/Behavior/ に become が無い（#298） |
| 52 | generic-effects #299 | 効果 spread（隣へ広がる。水の流れなど） | 未実装＋Issue #299 | src/Core/Behavior/ に spread が無い（#299） |
| 53 | min-blocks survey | 黒曜石の生成（溶岩と水の接触で作る） | neither（対応する Issue が無い） | — |
| 54 | inventory-screen §案 B | 持ち物データ（アイテム ID → 個数）と、スタック上限 | neither（#297 は入手のみで、所持データの Issue が無い） | src/Core/Items/ は名前と ID の対応のみ |
| 55 | inventory-screen §画面 | 所持のアイテムバー（画面下の枠、選択の強調） | 未実装＋Issue #263、#207、#119 | #263（アイテムバーと照準）、#207（材料の行が切れる） |
| 56 | settings-compare §推奨 | グラフィック以外の設定画面（感度・反転・FOV・音量など） | 未実装＋Issue #307 | #307（設定画面）、#290（感度や置く予告が保存されない） |
| 57 | settings-compare §Esc | Esc で開くメニュー（再開・保存して終了・設定） | 未実装（Esc の切替のみ実装）＋Issue #311、#306 | src/Godot/PlayerController.cs:150（Esc の処理）、#311、#306 |
| 58 | multiplayer-save-note §1〜3 | チャンク版 4 と Revision、保存は読んだ Revision と一致するときだけ置き換える | 未実装＋Issue #318（間接。保存の版管理の個別 Issue は無い） | #318（マルチプレイ）、#143、#167、#198 |
| 59 | crash-log §提案 | 永続ログ（user://logs/game.log、回転、last.log） | neither（永続ログの Issue が無い。#83・#228 は画面表示のみ） | src/ に GameLog・ファイル出力が無い |
| 60 | crash-log §提案 | 未捕捉例外を _Ready・_Process で包み、記録する | neither | src/Godot/Main.cs（try/catch なし） |

## 集計

- 表の行数: 60 行（上限 60 に合わせた。候補から外した要件は、ほかの行と重複するもの）
- **neither の行: 6 行**

neither の内訳:
- No. 7: 地形ノイズのワーカースレッド化（sandbox-core §3）
- No. 47: 影の有無の結論を残す（visual §7）
- No. 56: 黒曜石の生成（min-blocks survey）
- No. 57: 持ち物データとスタック上限（inventory-screen）
- No. 64: 永続ログ（crash-log）
- No. 65: 未捕捉例外の記録（crash-log）

## 補足（確認していないこと）

- plans/（23 ファイル）は、各計画の全タスクを読んでいない。計画の要件は、対応する設計書の要件として上の表に含めた（例: 2026-12-16-devkit-split、2026-12-12-verification-ci-license）。計画ごとの完了確認は含まない。
- 2026-12-25 のメモ（crash-log、inventory-screen、multiplayer-save-note、settings-compare、minimum-blocks-json-split、generic-effects）は、本文の提案・未決事項を要件として扱った。
- 見た目（描画、色、水、影、地平線）は、画面と画像で確認していない（NOT RUN）。
- 既存の未コミット変更（docs/superpowers/features/sandbox-common-features.md）は、この確認の対象外で、変更していない。
