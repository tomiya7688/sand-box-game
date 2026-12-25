# 最低限のブロック: JSON で書けるものと仕組みが要るもの

- 日付: 2026-12-25
- 根拠: `mods/base/blocks/*.json`、`mods/base/behaviors/*.json`、`src/Core/Mods/BlockJson.cs`（読み取りのみ）
- 判定: JSON-only（JSON のキーで表せる）／mechanism（汎用の仕組みが要る。名前を書く）／not verified（この読み取りでは確認していない）
- 注: 描画（テクスチャ名、色の見た目）は画像で確認していない（NOT RUN）。

| ブロック | 判定 | 根拠・補足 |
|---|---|---|
| 木（planks / oak_log） | JSON-only | opaque, color |
| 石（stone） | JSON-only | opaque, color |
| 土（dirt） | JSON-only | textures（top / side / bottom） |
| 砂（sand） | JSON-only | color, texture: grain（テクスチャ名 not verified） |
| 砂利（gravel） | JSON-only | 見た目のみ。落下の挙動は not verified |
| 粘土（clay） | JSON-only | color |
| 草（grass） | JSON-only | textures（top / side / bottom） |
| 葉（leaves） | JSON-only | opaque: false, texture: leafy（テクスチャ名 not verified） |
| 黒曜石（obsidian） | JSON-only | 見た目のみ。生成は mechanism: lava-water contact rule |
| 溶岩（lava） | mechanism: fluid flow and contact damage | lava.json は liquid: false の不透明な固体。液体・危険を表すキーが無い |
| 水（water） | JSON-only | liquid: true。流れは mechanism: fluid flow between cells |
| ガラス（glass） | JSON-only | opaque: false, color |
| 羊毛（wool） | JSON-only | opaque, color |
| 鉄鉱石（iron_ore） | mechanism: drop-on-break with tool requirement | 見た目は JSON-only。掘って入手する仕組みが無い |
| 金鉱石（gold_ore） | mechanism: drop-on-break with tool requirement | 同上 |
| 銅鉱石（copper_ore） | mechanism: drop-on-break with tool requirement | 同上 |
| 銅ブロック（copper_block） | JSON-only | opaque, color |
| 金ブロック（gold_block） | JSON-only | opaque, color |

## 補足

- survey の「金属の色は金のみ定義」は古い。copper_block / copper_ore / iron_ore / gold_ore に color が既にある（色の妥当性は NOT RUN）。
- 現状、どのブロックも掘って自分自身を入手できない（survey 記載）。drop の仕組みは全ブロックに効く。
