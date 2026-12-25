# 最低限のブロックの選定（既存ゲームの比較）

- 日付: 2026-12-25
- 対象: 木、石、金属、火、水、溶岩、固まった溶岩、綿・布・絹、草、葉、土、粘土 など
- 比較した作品: Minecraft（Java）、Terraria、Dragon Quest Builders 2、Luanti（Minetest Game）の 4 作品
- 確認できなかった作品: Cube Life: Island Survival（ブロック一覧のページが閲覧できず、集計に入れていない）
- 根拠: 公開ウィキの読み取りのみ。ゲーム本体では確認していない（NOT RUN）。各項目はウィキの記述で確認したもの。

## 採用の基準（Ruling）

Ruling: 4 作品のうち 3 作品以上に、確認できた形で存在するものを最低限に入れる — 特定の作品への偏りを避けるため — 誤った場合の費用: 後から追加するのは定義ファイルを足すだけなので小さい。

Ruling: 「固まった溶岩」は独立ブロックにせず、黒曜石として扱う — 溶岩と水が触れてできる点が Minecraft と Terraria で一致しており、Luanti と DQB2 にも黒曜石がある — 誤った場合の費用: 冷えた溶岩そのものの見た目を別に作る必要が出る。

Ruling: 綿・布・絹は最低限から外し、羊毛（wool）に置き換える — 綿を block として確認できた作品が無く、絹は Terraria の素材アイテムのみ、布は Terraria の素材のみ — 誤った場合の費用: 綿や絹を使う作品の再現が遅れる。

Ruling: 銀と白金は最低限から外し、後から追加する候補にする — 銀は 2 作品（Terraria、DQB2 の素材）、白金は Terraria の 1 作品のみ — 誤った場合の費用: 定義を追加するだけなので小さい。ただし利用者が最初に挙げたため、判断は利用者に確認してもらう。

## 最低限のブロック（3 作品以上）

| 名前 | 分類 | 数（作品） | 作品 |
|---|---|---|---|
| 木（planks / log） | 固体 | 4 | MC, Terraria, DQB2, Luanti |
| 石 | 固体 | 4 | MC, Terraria, DQB2, Luanti |
| 土（dirt / earth） | 地面 | 4 | MC, Terraria, DQB2, Luanti |
| 砂 | 地面 | 4 | MC, Terraria, DQB2, Luanti |
| 砂利（gravel） | 地面 | 3 | MC, DQB2, Luanti |
| 粘土 | 地面 | 4 | MC, Terraria, DQB2, Luanti |
| 草ブロック | 植物 | 4 | MC, Terraria, DQB2, Luanti |
| 葉 | 植物 | 4 | MC, Terraria, DQB2, Luanti |
| 黒曜石（固まった溶岩を兼ねる） | 固体 | 4 | MC, Terraria, DQB2, Luanti |
| 溶岩 | 液体・危険 | 4 | MC, Terraria, DQB2, Luanti |
| 水 | 液体 | 3 | MC, Terraria, Luanti（DQB2 には無い） |
| ガラス | 固体 | 3 | MC, DQB2, Luanti |
| 羊毛（wool） | 柔らかい | 3 | MC, Luanti（白のみ）, DQB2（絨毯として） |
| 金鉱石・金ブロック | 鉱石・金属 | 3 | MC, Terraria, Luanti（鉱石）, MC, DQB2, Luanti（ブロック） |
| 鉄鉱石 | 鉱石 | 3 | MC, Terraria, Luanti |
| 銅鉱石・銅ブロック | 鉱石・金属 | 3 | MC, Terraria, Luanti（鉱石）, MC, DQB2, Luanti（ブロック） |

## 3 作品未満（今回は最低限から外す）

| 名前 | 数 | 理由 |
|---|---|---|
| 火 | 2（MC, Luanti） | 作品に固有の挙動。エンジンに仕組みが無い（下の Issue） |
| 銀（鉱石・ブロック） | 2（Terraria, DQB2） | 上の Ruling |
| 白金 | 1（Terraria） | 上の Ruling |
| 錫 | 2（Terraria, Luanti） | 利用者の一覧に無い |
| 鉄ブロック | 2（MC, DQB2） | 鉄鉱石は 3 作品で入るので、ブロックは後回し |
| 雪・氷 | 2（Luanti, DQB2） | 利用者の一覧に無い |
| ダイヤ・石炭 | 2 | 利用者の一覧に無い。掘ったときの入手（drop）の仕組みが必要 |
| 綿・絹・布 | 0〜1 | 上の Ruling |

## 今のエンジンでの現状（読み取り。NOT RUN）

- 掘ったときに別のものが入る仕組み（drop）は無い。掘ると空気になるだけで、入手も無い。鉱石を作るなら、drop と採掘の道具の仕組みが要る。
- 火は、エンジンに「ブロックが自分のマスを別のブロックに変える」効果が無いと作れない。
- 溶岩と水の流れは、エンジンに流れの仕組みが無い。溶岩を広げるには、距離ごとにブロックを用意する必要がある。
- 金属の色は、金のみ定義がある（`mods/base/blocks/gold_block.json`、#F2D03B）。銀・銅・白金の色はウィキで確認できなかったため、まだ決めない（NOT VERIFIED）。

## 次にすること

- 掘って入手する仕組み、採掘の道具の仕組みを Issue にする（作成済みの番号を下に書く）。
- 火の仕組みと、流体の流れを Issue にする。
- 金属の色は、見た目の確認で決める（画像で確認、実機は NOT RUN）。
