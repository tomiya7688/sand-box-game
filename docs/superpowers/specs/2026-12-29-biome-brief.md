# バイオームの方針: 現実の場所 8 つと、ぶっ飛んだ 4 つ

状態: 設計のみ（brief）。実装・実機確認は NOT RUN。`mods/` とコードは変えていない。
重なり: 目録（2026-12-27）、拡張（2026-12-30）、追補（2026-12-31）、追加案（2027-01-02）、目録の追加（2027-01-06）と重ならない地点を選んだ。ただし砂丘・塩原・火山原・カルスト・マングローブは既存の類型と近い。

## 0. 今のコードでできること（確認済み）

- バイオームの欄は `temperature` `humidity` `base_height` `amplitude` `top` `filler` `filler_depth` `plants`（`src/Core/Mods/BiomeJson.cs:8`）。
- 地形が使うのは `top` `filler` `filler_depth` `base_height` `amplitude` だけ。`temperature` と `humidity` は読むだけで、選ぶ処理は無い。`plants` も生成に使われない。
- 使われるバイオームは `TerrainOneBuilder.BiomeId = "base:plains"`（`src/Core/Generation/TerrainOneBuilder.cs:8`）の固定 1 つ。
- 海面 60（`mods/base/worldgen/default.json:5`）、水、水底の砂、洞窟が掘るブロック（stone / dirt / grass、同 `:8`）は `mods/base/worldgen/default.json` の全体共通。バイオームごとには変えられない。
- 木のテンプレートは無い（`mods/base/structures` は cottage.json の 1 ファイルだけ。default.json は `mods/base/worldgen` にある）。`mods/base/ores` は 3 ファイル（copper / gold / iron）だけ。
- 下の id はすべて `mods/base/blocks` にある。無いもの（塩、泥、苔、泥炭、トウヒ、石灰岩、サンゴ、竹）は、JSON で足す新ブロックになる。

足りない仕組み（以下で M と書く）:
- M0 地点ごとのバイオーム選択（temperature / humidity を使う）
- M1 バイオーム別の液体と水底（溶岩の湖、礁の海底）
- M2 表面の形（砂丘の縞、雪の池、網目、輪、塔）
- M3 高さ帯（高さで表面を変える。雪線、山頂の溶岩）
- M4 テンプレート（木、柱、箱の積みの配置）
- M5 浮遊・天井（3D 地形。高さ関数では作れない）
- M6 バイオーム別の洞窟の欄（掘るブロック、量）

## 1. 現実の場所（8）

**R1 砂漠: サハラの砂丘（アルジェリア）（要確認）**
- 表面 / 下地: base:sand / base:sandstone（深さ 4）。砂丘の谷に base:red_sand（要確認）
- 高さ・洞窟: 基準 70、振幅 14。洞窟は全体共通（要確認）
- JSON: 表面・下地・高さは今の欄で書ける。選ぶのは M0、縞の砂丘は M2

**R2 北方の針葉樹林: タイガ（フィンランド北部）（要確認）**
- 表面 / 下地: base:grass / base:dirt（深さ 3）。雪の斑に base:snow。木は base:oak_log と base:leaves（トウヒの id は無い）（要確認）
- 高さ・洞窟: 基準 66、振幅 6。洞窟は全体共通（要確認）
- JSON: 地表と高さは今の欄。木と雪の斑は M4 と M2

**R3 熱帯のサンゴ礁の海岸: グレートバリアリーフ（オーストラリア）（要確認）**
- 表面 / 下地: base:sand / base:sandstone（深さ 4）。浅い海底に base:gravel（M1）（要確認）
- 高さ・洞窟: 基準 61、振幅 2（海面の少し上の砂浜）。洞窟は全体共通（要確認）
- JSON: 砂浜は今の欄で書ける。海面より低い礁の海底は M1。サンゴは新ブロック（plants 欄、M4）

**R4 塩原: ウユニ塩原（ボリビア）（要確認）**
- 表面 / 下地: base:clay / base:clay（深さ 3）。白さは新ブロック `salt`（JSON で足す）（要確認）
- 高さ・洞窟: 基準 61、振幅 0（平ら）。洞窟は全体共通（要確認）
- JSON: 今の欄で書ける。雨季の薄い水は M1、六角の割れ目は M2

**R5 火山原: レイキャネス（アイスランド）（要確認）**
- 表面 / 下地: base:stone / base:stone（深さ 0）。黒い斑に base:obsidian、溶岩だまりは base:lava、冷えた縁は base:cooled_lava（要確認）
- 高さ・洞窟: 基準 68、振幅 10。溶岩管のような洞窟は M6（要確認）
- JSON: 地表と高さは今の欄。溶岩だまりは M1 と M2

**R6 カルスト: 桂林（中国）（要確認）**
- 表面 / 下地: base:stone / base:stone（深さ 6）。崩れた縁に base:cobblestone、谷底に base:gravel（M3）（要確認）
- 高さ・洞窟: 基準 70、振幅 24（塔の高さ）。洞窟が多く、M6 で量を変える（要確認）
- JSON: 振幅の大きさは今の欄で可。尖った塔の形は M2

**R7 ツンドラ: タイミル半島（ロシア）（要確認）**
- 表面 / 下地: base:snow / base:gravel（深さ 2）。凍った池に base:ice（M2）（要確認）
- 高さ・洞窟: 基準 62、振幅 2。洞窟は全体共通（要確認）
- JSON: 地表と高さは今の欄。池の置き方は M2。雪線（高さで表面が変わる）は M3

**R8 マングローブ: シュンドルボン（バングラデシュ・インド）（要確認）**
- 表面 / 下地: base:clay / base:dirt（深さ 3）。水路に base:water。木は base:oak_log と base:leaves（要確認）
- 高さ・洞窟: 基準 61、振幅 1。洞窟は全体共通（要確認）
- JSON: 表面・下地・高さは今の欄。水路の網目は M2、木は M4。根を表すブロックは無い

## 2. ぶっ飛んだ場所（4）

既存の追加案（浮石の野、硝子の丘、黒い氷の卓、逆さ空の峡谷）とは重ならないように選んだ。

**W1 雲の原（架空。現実の参考は無し）: 地面が羊毛の雲に覆われた平原**
- 表面 / 下地: base:wool / base:stone（深さ 2）
- 高さ・洞窟: 基準 70、振幅 6。洞窟は全体共通
- JSON: 今の欄で書ける。選ぶための M0 だけ要る

**W2 煮える湖の原（架空）: 地平まで溶岩が満ちる低地**
- 表面 / 下地: base:cooled_lava / base:obsidian（深さ 3）。湖の縁に base:stone
- 高さ・洞窟: 基準 58、振幅 2。洞窟は全体共通
- JSON: 表面・下地は今の欄。溶岩が水の代わりに満ちるのは M1 と M2

**W3 木箱の台地（架空）: 木の板の箱が積まれて段になる平原**
- 表面 / 下地: base:planks / base:oak_log（深さ 4）。縁の箱の積みに base:planks、中の段に base:leaves
- 高さ・洞窟: 基準 64、振幅 3。段状の縁。洞窟は石・土・草だけを掘るので、木の層は掘られない
- JSON: 表面・下地・高さは今の欄。段状の縁と箱の積みは M4

**W4 あべこべ山（架空）: 高いほど熱い山**
- 表面 / 下地: 麓 base:snow、中腹 base:grass（木は base:oak_log と base:leaves）、山頂 base:cooled_lava と base:lava。下地 base:stone
- 高さ・洞窟: 基準 66、振幅 20。山頂の溶岩だまりの下に洞窟が続く（M6）
- JSON: 振幅は今の欄で可。高さで表面が変わるのは M3、木は M4

## 3. 次に決めること

- 最初に M0 を作る。今は plains 固定なので、どの定義も地形に出ない。
- 新ブロックは `salt`、`coral`、`spruce_log` / `spruce_leaves`、`mud` を、必要になった分だけ JSON で足す（C# は不要）。
- 未検証（NOT VERIFIED）: 見た目、出現の割合、温度と湿度の値、溶岩や水を高い所に置いたときの流れ。
