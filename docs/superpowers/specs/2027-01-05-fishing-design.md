# 釣り 設計（#332）

状態: 設計のみ。実装なし・実機確認なし（NOT RUN）。このメモの数値はすべて未検証。

## 1. 今の状態（コードの読み取り）

- 条件に `player_interact`、`has`、`timer`（1〜72000）、`chance` があり、作用に `give` がある。
- `has` / `give` を使う遷移は、右クリックしたティックだけ通る（操作者がいないと飛ばす）。
- `drops` の設計（2027-01-04-dig-drop-design.md）は手で壊したときだけ働く。動きによる入手は `give` を使う（同 3.6）。
- 視線の当たり判定（`PlayerController.RaycastLook`）は、不透明か形を持つブロックだけに当たる。水は右クリックできない。

## 2. Approaches

| 案 | 内容 | 長所 | 短所 |
|---|---|---|---|
| A | `base:water` に動きを付け、どの水でも釣れる | 既存の作品に近い | 地形の水すべてが毎ティック評価される。水への右クリックで設置できなくなる |
| B | 水と同じ見た目の「釣り場」ブロックに動きを付け、置いて使う | JSON で書ける。評価は置いた分だけ | 自然の水では釣れない |
| C | 「アイテムを水に使う」仕組みと浮きをエンジンに足す | 自然の水で釣れる | アイテムを手に持つ選択、浮き、位置ごとの計時が必要で大きい |

採用: **B**。足す仕組みが当たり判定の 1 行だけで済み、負荷が増えない。

## 3. 決定

値はすべて未検証。

### 3.1 釣り場は水のブロックに規則を付けたもの

理由: ID もルールも mod の JSON だけに書け、他の mod も別の釣り場を足せる。

```json
{ "id": "base:fishing_spot", "opaque": false, "color": [132, 204, 196], "liquid": true,
  "behavior": "base:fishing_spot" }
```

新しい一般的な仕組み: **視線の当たり判定に `behavior` を持つブロックを含める**（ブロック ID は C# に書かない）。

### 3.2 待ち時間は `timer` と `chance` の組み合わせ

理由: 既存の条件だけで、下限があり長さがばらつく待ちになる。

| 値（すべて未検証） | 内容 |
|---|---|
| `timer: 100` | 最短の待ち（20 ティック = 1 秒で 5 秒）。上限 72000 の範囲内 |
| `chance: 1/200` | 最短を過ぎた後、毎ティックの食いつき（平均でさらに約 10 秒） |
| `timer: 40` | 食いついてから引き上げられる時間（2 秒） |

```json
{ "id": "base:fishing_spot", "initial": "idle", "states": {
  "idle": { "transitions": [
    { "when": { "all": [ {"player_interact": true}, {"has": {"item": "base:fishing_rod", "count": 1}} ] }, "to": "waiting" } ] },
  "waiting": { "transitions": [
    { "when": { "player_interact": true }, "to": "idle" },
    { "when": { "all": [ {"timer": 100}, {"chance": {"num": 1, "den": 200}} ] }, "to": "bite" } ] },
  "bite": { "animation": "base:fishing_bite", "transitions": [
    { "when": { "all": [ {"player_interact": true}, {"has": {"item": "base:fishing_rod", "count": 1}},
        {"chance": {"num": 1, "den": 20}} ] }, "to": "got_rare" },
    { "when": { "all": [ {"player_interact": true}, {"has": {"item": "base:fishing_rod", "count": 1}},
        {"chance": {"num": 5, "den": 19}} ] }, "to": "got_junk" },
    { "when": { "all": [ {"player_interact": true}, {"has": {"item": "base:fishing_rod", "count": 1}} ] }, "to": "got_fish" },
    { "when": { "timer": 40 }, "to": "idle" } ] },
  "got_fish": { "on_enter": [ {"give": {"item": "base:raw_fish", "count": 1}} ],
    "transitions": [ { "when": {"timer": 1}, "to": "idle" } ] },
  "got_junk": { "on_enter": [ {"give": {"item": "base:old_boot", "count": 1}} ],
    "transitions": [ { "when": {"timer": 1}, "to": "idle" } ] },
  "got_rare": { "on_enter": [ {"give": {"item": "base:pearl", "count": 1}} ],
    "transitions": [ { "when": {"timer": 1}, "to": "idle" } ] } } }
```

### 3.3 当たりは抽選表の行（`{item, count}`）を `give` で渡す

理由: `drops[]` と同じ行の形を使い、抽選は `chance` を順に並べれば書けるので、新しい表の仕組みは要らない。

| 行 | 割合（未検証） |
|---|---|
| `{ "item": "base:raw_fish", "count": 1 }` | 70% |
| `{ "item": "base:old_boot", "count": 1 }` | 25% |
| `{ "item": "base:pearl", "count": 1 }` | 5% |

- `chance` は上から順に条件付きで引くので、den は 20、19 の順になる。
- 釣り場を壊しても当たりは出ないように、`drops` は書かない。
- 当たりの種類が大きく増えたら、重み付きの表の作用を別の設計で検討する。

### 3.4 釣り竿は `mods/base/items` のアイテム

理由: `has` で持ち物を見るだけで足り、手に持つ選択を待たずに作れる。

- `mods/base/items/fishing_rod.json`: `{ "id": "base:fishing_rod" }`。当たりの 3 アイテムも同じ形式で足す。
- 新しい一般的な仕組み: なし（竿は消費せず、耐久度も作らない）。
- 竿の入手はレシピ（#308）の側で扱う。それまでは普通に遊んで入手する手段が無い。

## 4. 実装の境界と確認

- Core: 追加なし。JSON と、上の流れを確かめるテスト（待ち、取り逃し、3 種の当たり、竿なし）。
- Godot: 当たり判定の条件を 1 つ足す。
- 未検証: 液体のブロックで `animation` が見えるか（見えなければ食いつきが分からないので、別の Issue にする）。
- 未検証: 釣り場と隣の水の境目の見た目。釣り場を置く一覧に出るか。

## 利用者の判断

1. 自然の水（海・川）でも釣れる必要があるか。提案: 今は置いた釣り場だけ（B）。必要なら A か C を別に設計する。
2. レシピ（#308）ができる前に、竿を入手する仮の手段が要るか。提案: 作らず、レシピを待つ。
