# バイオーム拡張の設計（#320）

状態: 設計のみ。実装・実機確認は NOT RUN。`mods/` の JSON はまだ書かない。
元になる文書: [目録](2026-12-27-biome-catalogue.md)、[ワールド生成の設計](2026-12-26-world-generation-design.md)。バイオームの一覧と配置が食い違う場合は本書を使う。

新しいバイオームは 36 個（現実 24、ぶっ飛び 12）。既存の平原を足すと 37 個。

## 1. 読み方

- ブロック ID は `base:<名前>` の形で省略せずに書く（`mods/base/blocks` の `id` と同じ）。見出しのバイオーム名だけは `base:` を省く。`*` 付きのブロックは「未定義」（`mods/base/blocks` に無い。§4 に一覧）。
- 表面は `top / filler`。（T, H, W）は温度、湿度、異質さ（§2）。
- 高さは「基準/振幅」。地表は `基準 + 振幅 × n`（n は −1〜1 の地形ノイズ）。水面は y=60。
- K1〜K10 はまだ無い汎用の仕組み（§3）。表記が無ければ、今の定義の欄だけで書ける。
- 現実の地名と他のゲームの類型は記憶による参考で、出典は確認していない（NOT VERIFIED）。名前と見た目は独自に作る。

## 2. 選び方（気候の格子）

1. 温度 T と湿度 H を、値ノイズ（格子間隔 256、smoothstep 補間、1 オクターブ）から取る。系列番号は地形と別にする。
2. 同じ間隔の第 3 のノイズ W（異質さ）を取る。現実のバイオームは W=0、ぶっ飛びは W=±1.0。
3. (T, H, W) の距離の 2 乗が最小の定義を選ぶ。同点は ID の序数順。表面と下地は選んだ定義のものを使う。
4. 高さの基準と振幅は混ぜる。重みは `w = max(0, 0.15 − (d − 最小の d))²`（d は距離）。重み付き平均にする。
5. 座標とシードだけで決まるので、チャンクの生成順に依存しない。

現実のバイオームは T と H の {−0.6, −0.3, 0, 0.3, 0.6} の 5×5 に置く（中央は平原）。
ぶっ飛びは T の {−0.45, 0, 0.45} × H の {−0.35, 0.35} に、W=+1.0 と −1.0 の 2 層で置く。

値ノイズを乱数で模した試算（10 万点、Python。エンジンでの実測ではない）:

| 項目 | 出現の割合 |
|---|---|
| 現実のバイオーム 1 つ | 約 2.3〜4.3% |
| ぶっ飛び 1 つ | 約 1.9〜2.3% |
| ぶっ飛び合計 | 約 25% |

- Ruling: 気候の格子間隔は 256 ブロック（16 チャンク） — 地形の起伏（32）より十分大きく、歩けば次の土地に着く — 定数 1 つを直す（出力が変わるので、公開後は版を上げる）。
- Ruling: 温度・湿度に第 3 軸 W（定義の任意の欄 `weirdness`、省略時 0）を足した 3 軸で選び、目録の「ぶっ飛んだものは温度・湿度の四隅に置く」は W=±1.0 の層に置く形へ置き換える — 2 軸に 37 点を詰めると現実の並びが崩れ、ぶっ飛びを塊で珍しくできない — 欄とノイズ 1 つを消し、点を置き直す。
- Ruling: 目録にあるバイオームの温度・湿度・高さの値を本書で変える（例: 塩原の温度/湿度 −0.1/−0.8 → −0.3/−0.6、サンゴ礁の起伏 3 → 4、空島砂漠の基準高/起伏 80/8 → 62/3） — 37 点を気候の格子に重ならないように並べ、高さも新しい配置に合わせる — 出現や地形が合わなければ、定義の数値を目録の値へ戻すか直す。
- Ruling: 点は ±0.6 の内側に置く — 値ノイズは中央に寄り、±0.8 に置くと試算で 0.6% 程度のものが出た — 定義の数値を直す。
- Ruling: 海や山は大陸の軸を作らず、基準の高さで表す — 今の段階で選び方の軸をこれ以上増やさないため — 「海の隣にフィヨルド」などの並びを保証できず、必要になれば大陸の軸を足して点を置き直す。
- Ruling: 生成の版は、洞窟（`terrain-2`）の後の `terrain-3` にまとめる — ワールド生成の設計の版の表に合わせる — 後からの追加は次の版になる。

## 3. 足りない仕組み（どの mod からも使える形にする）

| 記号 | 仕組み | 定義で指定するもの |
|---|---|---|
| K1 | 表面の塊 | ブロック、ノイズの大きさ、割合、深さ（水たまり・氷・裂け目） |
| K2 | 柱と尖り | ブロック、密度、半径と高さの範囲、断面（丸・六角） |
| K3 | 高さ帯の層 | y の範囲ごとのブロック |
| K4 | 飾りテンプレート | `decorations`（木・岩・水中。水平 16 以下） |
| K5 | 液体の指定 | `fluid` |
| K6 | 高さの整形 | 段々・尾根・くぼ地・切り立ち |
| K7 | 空中の飾り | 地表からの高さを指定してテンプレートを浮かせる |
| K8 | 状態と見た目 | 状態ごとの色と発光。生成した行動ブロックの起動 |
| K9 | 第 3 軸 | `weirdness`（`BiomeJson` は未知のキーを拒否するので追加が要る） |
| K10 | 水底の指定 | バイオームごとの `water_bed`（今は世界で共通の砂） |

ぶっ飛びはすべて K9 が前提（下の欄には繰り返し書かない）。ブロック ID は C# に書かない（CLAUDE.md 8b）。

## 4. 未定義のブロック

base:salt, base:basalt, base:ash, base:mud, base:peat, base:sphagnum, base:moss, base:limestone, base:travertine, base:sulfur, base:coral, base:kelp, base:reed, base:cactus, base:spruce_log, base:spruce_leaves, base:mycelium, base:mushroom_stem, base:mushroom_cap, base:mirror_water, base:glow_fruit, base:day_bloom, base:night_crystal, base:crystal, base:moon_dust, base:bone, base:soil_piston

飾りにだけ使うブロックも含む。どれも `mods/base` に JSON で足せる見込みだが、base:mirror_water の反射と発光は描画側の対応が要る。

## 5. 現実を参考にしたバイオーム（24）

### 乾いた土地

1. **冷たい砂漠** `cold_desert` — ゴビ砂漠。（−0.6, −0.6）64/5
   base:gravel / base:sandstone。ゆるい起伏に丸石の塊が散る（K1）。
2. **塩原** `salt_flat` — ウユニ塩原。（−0.3, −0.6）61/0
   base:salt* / base:clay。完全に平らで、薄い水たまりが点在する（K1）。
3. **縞の荒地** `badlands` — 米バッドランズ。（0, −0.6）70/14
   base:terracotta / base:sandstone。高さごとに赤と白の縞が走る削れた尾根（K3, K6）。
4. **大峡谷** `canyon` — グランドキャニオン。（0.3, −0.6）84/6
   base:red_sand / base:sandstone。台地を深く蛇行する溝が割る（K3, K6）。
5. **砂丘の海** `dune_sea` — ナミブ砂漠。（0.6, −0.6）70/14
   base:red_sand / base:sandstone。大きな砂丘が波のように続く（今の欄だけで作れる）。
6. **ツンドラ** `tundra` — タイミル半島。（−0.6, −0.3）62/2
   base:snow / base:gravel。低く平らな雪原に凍った池（K1）。
7. **溶岩原** `lava_field` — アイスランドのレイキャネス。（−0.3, −0.3）66/6
   base:basalt* / base:stone。黒い大地の裂け目に base:lava がたまる（K1）。
8. **卓状台地** `mesa` — モニュメント・バレー。（0, −0.3）66/3
   base:red_sand / base:sandstone。平地に垂直な岩の台が立つ（K2, K3）。
9. **サバンナ** `savanna` — セレンゲティ。（0.3, −0.3）64/3
   base:grass / base:dirt。乾いた平原に平たい樹冠の base:oak_log と base:leaves がまばら（K4）。
10. **硫黄の窪地** `sulfur_basin` — エチオピアのダナキル。（0.6, −0.3）60/2
    base:sulfur* / base:salt*。黄と白の地面に小さな池と噴気の塔（K1, K2）。

### 中くらいの湿り

11. **高山** `alpine` — ヒマラヤ。（−0.6, 0）100/40
    base:snow / base:stone。鋭い尾根。高さ帯で下は岩、上は雪（K3, K6）。
12. **石灰岩の塔の谷** `karst` — 桂林。（−0.3, 0）63/4
    base:grass / base:limestone*。低地に緑をかぶった石灰岩の塔が林立する（K2, K4）。
13. **火山島** `volcanic_island` — ハワイ島。（0.3, 0）58/26
    base:basalt* / base:stone。海から急に立つ円錐の山で、頂の火口に base:lava（K1, K6）。
14. **石灰段丘** `travertine_terraces` — パムッカレ。（0.6, 0）70/10
    base:travertine* / base:limestone*。白い段々の一段ごとに浅い水（K1, K6）。

### 湿った土地

15. **氷河** `glacier` — グリーンランド氷床。（−0.6, 0.3）80/8
    base:snow / base:ice。青い裂け目と、雪から突き出る氷の尖塔（K1, K2）。
16. **タイガ** `taiga` — フィンランド北部。（−0.3, 0.3）66/6
    base:grass / base:dirt。暗い針葉樹 base:spruce_log* と base:spruce_leaves* が湖の間を埋める（K4）。
17. **フィヨルド** `fjord` — ノルウェーのガイランゲル。（0, 0.3）62/34
    base:grass / base:stone。深い入り江に切り立った崖が落ち込む（K6）。
18. **三角州** `delta` — オカバンゴ。（0.3, 0.3）60/2
    base:grass / base:clay。水路が小島を網目に分け、base:reed* が生える（K4）。
19. **サンゴ礁** `coral_reef` — グレートバリアリーフ。（0.6, 0.3）54/4
    base:sand / base:sandstone。浅い海底に base:coral* の枝が群れる（K4）。
20. **流氷の海** `pack_ice` — 南極半島。（−0.6, 0.6）50/6
    base:gravel / base:stone。深めの海に base:ice の板と氷山が浮く（K1, K7）。
21. **泥炭湿原** `peat_bog` — スコットランドのフロー・カントリー。（−0.3, 0.6）61/1
    base:sphagnum* / base:peat*。赤緑の苔に黒い水たまり（K1）。
22. **苔の森** `moss_forest` — 屋久島。（0, 0.6）72/14
    base:moss* / base:stone。巨木と苔むした base:cobblestone の岩（K4）。
23. **マングローブ** `mangrove` — シュンドルボン。（0.3, 0.6）59/2
    base:mud* / base:clay。浅瀬の泥に根を張る木の迷路（K4, K10）。
24. **熱帯雨林** `rainforest` — アマゾン川流域。（0.6, 0.6）66/6
    base:grass / base:dirt。高い base:oak_log と重なる base:leaves で地面が暗い（K4。海藻の base:kelp* は海のバイオームで後から使える）。

## 6. ぶっ飛んだバイオーム（12）

### W=+1.0（明るい異界）

25. **積み木の地** `block_playground` — サンドボックスの「おもちゃの世界」。（−0.45, −0.35）64/6
    base:wool / base:planks。四角い段と、base:brick や base:glass の巨大な積み木が転がる（K4, K6）。
26. **昼夜で裏返る野原** `flip_meadow` — 独自。（0, −0.35）64/3
    base:grass / base:dirt。昼は base:day_bloom* の花畑、夜は base:night_crystal* の原に入れ替わる（K4, K8。時刻の条件が要る）。
27. **空島砂漠** `sky_desert` — モニュメント・バレーを空へ。（0.45, −0.35）62/3
    base:red_sand / base:sandstone。base:terracotta を腹に持つ島が y=100 前後に浮く（K7）。
28. **鏡の湖** `mirror_lake` — 雨季のウユニ。（−0.45, 0.35）60/0
    base:mirror_water* / base:clay。空を映す固い水面を歩ける。
29. **巨大キノコの島** `giant_mushroom` — Minecraft のキノコの島の類型。（0, 0.35）62/6
    base:mycelium* / base:dirt。base:mushroom_stem* と base:mushroom_cap* の傘が家より高い（K4）。
30. **脈打つ光の森** `pulse_forest` — ワイトモの土ボタル。（0.45, 0.35）66/5
    base:grass / base:dirt。base:glow_fruit* が順に色を変え、光の波が渡る（K4, K8）。

### W=−1.0（暗い異界）

31. **呼吸する大地** `breathing_land` — イエローストーンの地盤隆起。（−0.45, −0.35）66/4
    base:grass / base:dirt。base:soil_piston* の柱がゆっくり上下して波打つ（K4, K8）。
32. **歯車の荒地** `clockwork_waste` — 工場ゲームの廃墟の類型。（0, −0.35）64/5
    base:cobblestone / base:stone。base:copper_block の塔で base:piston と base:clock が動き続ける（K4, K8）。
33. **黒曜の棘原** `obsidian_thorns` — Terraria の汚染地の類型。（0.45, −0.35）64/8
    base:obsidian / base:cooled_lava。斜めにも見える高い棘の群れと base:lava の筋（K1, K2）。
34. **月の庭** `moon_garden` — 月面の写真。（−0.45, 0.35）66/8
    base:moon_dust* / base:stone。大小のクレーターと base:crystal* の株（K4, K6。低重力は別の仕組みで後回し）。
35. **蜂の巣の石原** `hex_causeway` — ジャイアンツ・コーズウェー。（0, 0.35）60/3
    base:basalt* / base:stone。六角柱が高さを変えながら地平まで並ぶ（K2）。
36. **巨獣の骨の谷** `bone_valley` — ナミビアの骸骨海岸を誇張。（0.45, 0.35）62/10
    base:sand / base:gravel。base:bone* の肋骨が丘をまたぐアーチになる（K4。16 を超える骨は分割する）。

## 7. 作る順（提案）

1. 今の欄だけで作れる砂丘の海と、平原を並べる（選び方と高さの混合を確認する）。
2. K1（塩原、ツンドラ、溶岩原、泥炭湿原）。
3. K4（タイガ、サバンナ、熱帯雨林）。
4. K9 と、蜂の巣の石原（K2）か積み木の地（K4, K6）で、ぶっ飛びを早めに見せる。
5. K2, K3, K6 を順に足し、K7, K8 は最後にする。

- Ruling: 全部を一度に作らず、仕組みごとに足す — 仕組み 1 つで複数のバイオームが増え、画像で確認しやすい — 見たいものの順が違えば入れ替える（定義は独立）。
- 見た目と性能（チャンク 1 つ 3 ms 以内の目標）は NOT RUN。高山とフィヨルドは地形ノイズの間隔 32 だと傾きが急すぎる可能性があり、実装時に画像で確認する。

## 未決（利用者の確認）

1. ぶっ飛びの出現は合計約 25%（試算）でよいか。減らすなら点の W を大きくする。
2. ぶっ飛びは通常の世界に混ぜるか、世界の作成時に切り替えられるようにするか。
3. 36 個のうち、最初に作るのはどれか。また、作らずに外すものはどれか。
