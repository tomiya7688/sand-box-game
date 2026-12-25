# ワールド生成の設計（#320）

状態: 設計のみ。実装・実機確認は NOT RUN。

現状: `Main.cs` は `FlatTerrainGenerator` だけを使う。`NoiseTerrainGenerator`（高さ 48〜79、草・土・石）は未使用。`Chunk` は 16×256×16、生成はメインスレッドで 1 フレーム最大 4 個。

## 1. 生成の段階

各段は「シードと座標だけ」で決まる。他チャンクのブロックは読まない。

1. 地表の高さ: 2D の値ノイズを重ねる（既存の実装を流用）。
2. バイオーム: 温度・湿度の 2 つの低周波ノイズを取り、定義の点が一番近いバイオームを選ぶ。高さの基準と起伏は近いバイオーム間で重み付けして崖を防ぐ。
3. 地下の層: 表面（top）、下地（filler）、石。
4. 水: 地表が水面（初期値 y=60）より低い列は、水面まで水を詰め、水底と岸は砂にする。
5. 洞窟（#316）: 3D ノイズが閾値を超える所を空気にする。地表から 5 ブロックと、水の近くは掘らない（流れ #299 が無く、水の壁が残るため）。
6. 鉱石: 高さの範囲ごとに小さな塊を石とだけ置き換える。
7. 木・飾り: 地表の条件（下が指定ブロック、上が空き、水面より上）を満たす所に構造テンプレートを置く。苗の成長（#315）も同じ木のテンプレートを使う。

## 2. どのゲームから何を取るか（すべて参考。実機確認は NOT RUN）

| 取るもの | 参考 | 出典 |
|---|---|---|
| 段の順序（地形→表面→洞窟→飾り）、温度・湿度などのノイズでバイオームを選ぶ | Minecraft | [World_generation](https://minecraft.wiki/w/World_generation) |
| 鉱石を高さで分ける（銅 −16〜112、鉄 −64〜72、金 −64〜32。数値はそのまま使わず上下の順だけ） | Minecraft | [Ore](https://minecraft.wiki/w/Ore) |
| 掘ってから鉱石と木を置き、液体を後で整える段分け。深いほど別の層 | Terraria | [World_generation](https://terraria.wiki.gg/wiki/World_generation)、[Layers](https://terraria.wiki.gg/wiki/Layers) |
| heat / humidity の点の最近傍、node_top / depth_top / node_filler、鉱石と飾りをデータで登録 | Luanti | [lua_api.md](https://github.com/luanti-org/luanti/blob/master/doc/lua_api.md) |
| テーマのある地形（探索の島のように、場所ごとに素材がまとまる） | DQB2 | [Explorer's Shores](https://dragon-quest.org/wiki/Explorer%27s_Shores)（検索の要約のみ。本文は 503 で NOT VERIFIED） |

今は取らないもの:
- Minecraft の 6 軸ノイズと 3D 地形（オーバーハング）: 調整が重い。
- Terraria の生成時に全体を作る方式と世界の固定サイズ: チャンク単位の無限生成と合わない。
- DQB2 の訪問ごとに作り直す島: 保存できるワールドと合わない。
- 村・ダンジョン・敵・川: オリジナル部分の設計の後。

## 3. 決定性と時間の上限

- 乱数は `System.Random` を使わず、既存の SplitMix64 風ハッシュに「シード、座標、段の番号」を入れる。
- 定義は ID の序数順に並べ、読み込み順に依存させない。同点も ID 順。
- `Math.Sin` などは使わない。OS・CPU をまたぐ同一性は NOT VERIFIED。
- チャンクをまたぐ木と鉱石: 自分と周囲 8 チャンクの「起点」を同じハッシュで計算し、自分に入る部分だけ書く。起点の判定は高さ・バイオーム・洞窟の関数で行う。テンプレートは水平 16 以下に制限する。
- 仕事量は固定: 256 列、高さ 256 まで、起点は 9 チャンク分×定義ごとの上限回数。再帰や掘り進みは使わない。洞窟ノイズは 4 ブロック間隔で取り補間する。
- 目標: 1 チャンク 3 ms 以内（4 個で約 12 ms）。NOT VERIFIED。超える場合は生成を別スレッドにする。
- テスト: 同じシードで 2 回一致、生成順を変えても一致、負の座標、境界をまたぐ木。

## 4. データとエンジンの分担（CLAUDE.md 8b）

エンジン: ノイズ、最近傍のバイオーム選択、層の充填、水の充填、洞窟掘り、塊の配置、テンプレート配置。ブロック ID は C# に書かない。

データ（`mods/<名前空間>/`。`base` も同じ形式）:

```json
// biomes/plains.json
{ "temperature": 0.0, "humidity": 0.0, "base_height": 64, "amplitude": 8,
  "top": "base:grass", "filler": "base:dirt", "filler_depth": 3 }
// ores/iron.json
{ "block": "base:iron_ore", "replace": "base:stone", "min_y": 5, "max_y": 50,
  "attempts": 8, "size": 6 }
// worldgen/default.json
{ "stone": "base:stone", "water": "base:water", "water_bed": "base:sand", "sea_level": 60 }
// decorations/oak.json（第 2 段階以降）
{ "structure": "base:oak_tree", "on": "base:grass", "biomes": ["base:plains"], "per_chunk": 3 }
```

不正な定義は警告して読み飛ばす。有効なバイオームと worldgen が無ければ、起動は明示的に失敗させる。木は既存の `structures` を使う（葉が地形を壊さない置換条件が足りるかは NOT VERIFIED）。

## 5. 最初の単独リリース

内容: 地表＋バイオーム 1 つ（平原）＋石・土・鉄／銅／金鉱石＋水。

- `biomes`・`ores`・`worldgen` の読み込みと、生成器 `terrain-1`。
- 新しいワールドは `world.json` に `"Generator": "terrain-1"` を書く。既存のワールド（名前なし）は flat のまま。
- 開始位置は、原点付近の水面より高い列を決まった順で探し、その地表の上にする（今は y=12 固定）。
- 画像で水・岸・鉱石の見え方を確認する（鉱石は単色で石と似ているため）。
- 掘った鉱石の入手（#297）は含まない。

次の段階: 2) 木と複数バイオーム、3) 洞窟（#316）、4) 苗の成長（#315）。

## 6. 判断

- Ruling: 生成器の名前に版を入れる（`terrain-1`）。出力が変わる変更は `terrain-2` にし、旧版を残す — 未編集のチャンクは保存されず再生成されるので、継ぎ目が出る — 旧版の保守が残る。
- Ruling: 生成定義の指紋を `world.json` に持ち、変わったら警告する — mod の JSON の変更でも継ぎ目が出るが、版番号では防げない — 警告だけなので地形の食い違いは残り、全生成チャンクの保存が必要になる。
- Ruling: 高さは 0〜255 のまま、水面 60、基準 64 — 現行の `Chunk` と既存ノイズを使える — 深い地下が欲しくなれば版を上げる。
- Ruling: バイオームは温度・湿度の 2 軸だけ — Luanti と同じで JSON に書きやすい — 大陸や山脈を作るには軸を足す。
- Ruling: 水は静止のまま — 流れは #299 で別に扱う — 地下の湖や滝は後になる。
- 未決（利用者の確認）: 世界の底を壊せないブロックにするか（今は該当ブロックが無い）。オリジナル部分で、無限の世界か、テーマのある島か。
