# 火ブロックの設計（base:fire、#298）

コードと定義の読み取りに基づく案。実行確認はしていない（NOT RUN）。値はすべて未検証。

## 前提（#298 の本文からの更新）

Issue #298 は「自分のマスを置き換える効果（`become`）が無い」としているが、今は同じ働きの `replace` がある（小麦の成長で使用）。条件の `neighbor`・`chance`・`timer`・`any`・`all` もある。新しい効果は足さない。

## 進め方の案

| 案 | 内容 | 判断 |
|---|---|---|
| A. 燃える側が隣の火を見る | 燃えやすいブロックの behavior が `neighbor`（`base:fire`）と `chance` で判定し、自分を火に `replace` する | **採用**。今の仕組みだけで書け、他の mod も自分のブロックの JSON だけで燃える対象を足せる |
| B. 火が隣へ広げる | 一般効果 `spread`（#299）を足し、火が `into` の一覧へ書き込む | 不採用。新しい仕組みが要り、燃える対象の追加に火の定義の書き換えが要る |
| C. C# の火処理 | エンジンに延焼の処理を書く | 不採用。CLAUDE.md 8b（個別処理とブロック ID を C# に書かない）に反する |

## 判断

- **火の動き**: 燃える側が確率で火に変わり、火はタイマーで消えて空気になる。理由: 必ず消えるので、火が残り続けない。
- **燃え尽き**: 燃えたブロックは戻らない（火になり、次に空気になる）。理由: 灰などの中間ブロックを足さずに済む。
- **消火**: 火の隣に水があれば消える。理由: 既存の `neighbor` だけで書け、延焼を止める手段になる。
- **支え**: 火は下にブロックが無くても存在できる。理由: 壁の板が火に変わった直後に消えると、延焼が続かない。
- **燃えるブロック**: `base:planks`、`base:oak_log`、`base:leaves`、`base:wool`。理由: 見て木・葉・毛と分かるものに限ると、遊ぶ人が予想できる。階段・柵などは灰色の汎用形状で、扉は既に別の behavior を持つため、今回は入れない。
- **JSON だけで書けるか**: 延焼と消滅は書ける。C# にブロック ID は足さない。

## 必要な一般的な変更（1 つ）

**右クリックを「操作」にするのは、`player_interact` を使う behavior を持つブロックだけにする。**

今の `PlayerController`（設置と設置予告）は、behavior を持つブロックへの右クリックをすべて操作にする。案 A では板や原木が behavior を持つため、そのままではそれらの面に設置できなくなる。定義の条件を調べるだけの判定で、ブロック ID は使わない。この変更が入るまで、燃える対象の定義は追加しない。

## 定義（値はすべて未検証）

火（`mods/base/behaviors/fire.json`）:

```json
{ "id": "base:fire", "initial": "burning", "states": {
  "burning": { "transitions": [{ "when": { "any": [
      { "timer": 100 },
      { "neighbor": { "dir": "up", "block": "base:water" } },
      { "neighbor": { "dir": "down", "block": "base:water" } },
      { "neighbor": { "dir": "north", "block": "base:water" } },
      { "neighbor": { "dir": "east", "block": "base:water" } },
      { "neighbor": { "dir": "south", "block": "base:water" } },
      { "neighbor": { "dir": "west", "block": "base:water" } }] }, "to": "out" }] },
  "out": { "on_enter": [{ "replace": { "block": "base:air" } }] } } }
```

燃える側（板の例。4 種とも同じ形で、ID だけが違う）:

```json
{ "id": "base:planks", "initial": "idle", "states": {
  "idle": { "transitions": [{ "when": { "all": [
      { "chance": { "num": 1, "den": 80 } },
      { "any": [
        { "neighbor": { "dir": "up", "block": "base:fire" } },
        { "neighbor": { "dir": "down", "block": "base:fire" } },
        { "neighbor": { "dir": "north", "block": "base:fire" } },
        { "neighbor": { "dir": "east", "block": "base:fire" } },
        { "neighbor": { "dir": "south", "block": "base:fire" } },
        { "neighbor": { "dir": "west", "block": "base:fire" } }] }] }, "to": "burn" }] },
  "burn": { "on_enter": [{ "replace": { "block": "base:fire" } }] } } }
```

ブロック定義 `base:fire`: `opaque: false`、色 `[240, 120, 30]`（未検証）、`behavior: "base:fire"`。

| 値 | 案 | 状態 |
|---|---|---|
| 火が燃える時間 | 100 tick（5 秒） | 未検証 |
| 延焼の確率 | 毎 tick 1/80（隣に火が何個あっても同じ） | 未検証 |
| 火の色 | `[240, 120, 30]` | 未検証 |

計算上、火 1 個の隣の板が燃え移る確率は約 7 割（未検証）。

## 確認が必要な点（NOT RUN）

- 燃える対象は置かれている間ずっと毎ティックの走査対象になる。大量の板や葉があるワールドでの負荷を測る。重い場合は「隣が変わるまで休む」一般的な仕組みを別の Issue にする。
- 再現テスト: 延焼する、時間で消える、水で消える、燃える対象の面に設置できる。
- 火の見た目（炎の形、明かり）は範囲外。画像で確認してから決める。

## 利用者の判断

1. 火を起こす手段は何にするか（着火の道具、ホットバーから火を直接置く、溶岩の隣で発火、のどれか）。
2. 建築した作品が燃え広がって失われてもよいか。困る場合は、延焼を無効にできる設定を付けるか。
