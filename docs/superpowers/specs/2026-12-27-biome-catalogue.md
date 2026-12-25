# バイオーム目録（#320 §1.1 の具体化）

状態: 設計のみ。実装・実機確認は NOT RUN。IDの `base:` は省略。下地＝`filler`。`plants` は読込のみで、生成は未使用。`NEW BLOCK` は `mods/base/blocks` に無いもの。「要」は無い仕組み。

## 現実のバイオーム

| 名前（参考） | 温度/湿度 | 基準高/起伏 | 表面 / 下地 | 液体 | 見た目 | 既存ID | NEW BLOCK（欄） |
|---|---|---|---|---|---|---|---|
| サンゴ礁（グレートバリアリーフ） | .7/.6 | 54/3 | sand / sandstone | water | 浅く澄んだ海底に色の枝が群れる。 | sand, sandstone, water | coral（plants） |
| 塩原（ウユニ） | -.1/-.8 | 61/0 | salt / clay | water | 地平線まで白く平ら。 | clay, water | salt（top） |
| タイガ（フィンランド北部） | -.5/.2 | 66/6 | grass / dirt | water | 暗い針葉樹が湖の間を埋める。 | grass, dirt, water | spruce_log, spruce_leaves（木） |
| ツンドラ（タイミル半島） | -.8/-.3 | 62/2 | snow / gravel | water | 低い雪原に凍った池が点在する。 | snow, gravel, ice, water | なし |
| 三角州（オカバンゴ） | .4/.7 | 60/2 | grass / clay | water | 水路が緑の小島を網目に分ける。 | grass, clay, water | reed（plants） |
| 泥炭湿原（スコットランドのフロー・カントリー） | -.3/.8 | 61/1 | sphagnum / peat | water | 赤緑の苔に黒い水たまりが光る。 | water | sphagnum（top）, peat（filler） |
| 火山原（アイスランドのレイキャネス） | .2/-.4 | 68/10 | basalt / stone | lava | 黒い大地の割れ目に溶岩が溜まる。 | stone, lava, obsidian | basalt（top） |
| 砂丘の海（ナミブ） | .8/-.8 | 70/14 | red_sand / sandstone | なし | 赤い大砂丘が波のように続く。 | red_sand, sandstone | なし |

## ぶっ飛んだバイオーム

| 名前 | 現実の手がかり | 破る法則 | 温度/湿度・高/起伏 | 表面 / 下地・液体 | 見た目 | 既存ID | NEW BLOCK（欄）・要 |
|---|---|---|---|---|---|---|---|
| 空島砂漠 | モニュメント・バレーの卓状台地 | 台地が切れて宙に浮く | 1/-1・80/8 | red_sand / sandstone・なし | 赤い島々が空に影を落とす。 | red_sand, sandstone, terracotta | なし・要: 3D地形 |
| 鏡の湖 | 雨季のウユニ | 水面が固体で歩ける | -1/1・60/0 | mirror_water / clay・water | 空を映す板の上を歩く。 | clay, water | mirror_water（top）・要: 反射描画 |
| 脈打つ光の森 | ワイトモの土ボタル洞窟 | 木の実が順に色を変えて光る | 1/1・66/5 | grass / dirt・water | 夜の森を光の波が渡る。 | grass, dirt, oak_log, leaves, water | glow_fruit（plants）・要: 状態ごとの色と発光 |
| 呼吸する大地 | イエローストーンの地盤隆起 | 地面の柱が周期的に上下する | -1/-1・66/4 | grass / dirt・water | 草原がゆっくり波打つ。 | grass, dirt, piston | soil_piston（plants）・要: 生成した行動ブロックの起動 |

## 仕組みの不足

- バイオームごとの液体は指定できない（水は `worldgen` で共通）。汎用の欄 `fluid` が要る（火山原）。
- 木は `decorations`、凍った池は表面の塊配置が要る。

## 判断

- Ruling: 新ブロックは mod の JSON で足し、C# に ID を書かない — CLAUDE.md 8b — 表せない動きは汎用の仕組みが追加で要る。
- Ruling: ぶっ飛んだものは温度・湿度の四隅に置く — 低周波ノイズの端は出にくく、珍しい場所になる — 出なさすぎれば点を内側へ寄せる。
- Ruling: 最初は新ブロック不要の砂丘の海と、ツンドラから作る — 早く見た目を確かめられる — 単調なら塩原を先にする。
- Ruling: 液体は `fluid` 欄（省略時は `worldgen` の水）にする — 既存の定義が壊れない — 境界で水と溶岩が接する処理の手直しが要る。
- Ruling: 空島は3D地形が入るまで実装しない — 高さ関数では浮けない — 目玉の追加が遅れる。
