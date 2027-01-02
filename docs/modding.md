# MOD 書式資料（作者向け）

この文書は、mod（`mods/<名前空間>/`）の JSON の書き方を、読み込みの実装（`src/Core/Mods/ModLoader.cs` と各 `*Json.cs`）に合わせて説明する。
食い違いがあれば、実装（`src/Core/Mods/*.cs`、`src/Core/Behavior/BehaviorJson.cs`、`src/Core/Animation/AnimationJson.cs`）が正しい。
`mods/base` は特別扱いしない。base の定義も、ほかの mod と同じ規則で読まれる。

検査は次のコマンドで行う（警告が無ければ「問題はありません」と出て終了コード 0）。

```
dotnet run --project tools/ModCheck -- mods
```

雛形（ブロック・アイテム・単色の絵 1 枚）は次で作れる。既存のファイルは上書きしない。

```
dotnet run --project tools/ModCheck -- new <名前> [出力先=mods]
dotnet run --project tools/ModCheck -- new <名前> --from base:stone [出力先=mods]
```

この文書の例は、`ModCheck new mymod` で作った雛形に、ここの JSON を足した状態で検査して通している（§13）。

---

## 1. フォルダと読み込み順

```
mods/
  <名前空間>/          ← mod フォルダ名。英小文字・数字・_ だけ（空不可）
    animations/        ← アニメーション（*.json）
    behaviors/         ← 行動定義（*.json）
    biomes/            ← バイオーム（*.json）
    blocks/            ← ブロック（*.json）
    entities/          ← エンティティ（*.json）
    items/             ← アイテム（*.json）
    ores/              ← 鉱石（*.json）
    recipes/           ← レシピ（*.json）
    stats/             ← 数値（体力・空腹など。*.json）
    structures/        ← 構造物テンプレート（*.json）
    textures/          ← 絵（*.png と、エディタ用の *.art.json）
    worldgen/          ← 地形生成（*.json）
```

- 読むのは上の名前のフォルダだけ。それ以外のフォルダ（綴り違いなど）は読まれず、警告が出る。
- フォルダ直下に置いた JSON、`mods` 直下に置いた JSON も読まれず、警告が出る。
- `.` で始まる隠しファイル・隠しフォルダは読まず、警告もしない。
- 拡張子の `.json` は大文字小文字を区別しない。

mod の読込順は、`mods` 直下のフォルダ名の順（序数比較）。同じフォルダの中では、ファイル名の順。
読込は次の順で行われる。

1. stats → 2. animations → 3. behaviors → 4. blocks → 5. items → 6. recipes → 7. biomes → 8. worldgen → 9. ores → 10. entities → 11. structures

先に読まれた定義が残り、同じ ID の後の定義は捨てられて警告が出る（ID 重複）。

## 2. 共通のルール

- 文字コードは UTF-8。不正なバイト列のファイルは読み込まれない。
- 未知のキーは拒否する（誤字を黙って無視しないため）。そのファイルの定義は丸ごと捨てられ、警告が出る。
- 同じキーが 2 つあるものも拒否する。
- 任意のキーに `null` を書いたときは、省略したものとして扱い、警告が 1 件出る（定義は残る）。
- ID の形は `名前空間:名前`。名前空間も名前も `a-z` `0-9` `_` だけ。例: `mymod:crate`。
- 定義の ID の名前空間が mod フォルダ名と違うと、警告が出る（定義は受け入れる）。

ID の決め方は種類ごとに違う。

| 種類 | ID の出どころ |
|---|---|
| blocks / items / behaviors / animations / recipes / entities / stats | JSON の `"id"` の値 |
| biomes / worldgen / ores / structures | ファイル名（`<ファイル名>.json` → `<名前空間>:<ファイル名>`） |

ファイル名と `"id"` の値を一致させておけば、どちらの種類でも混乱しない。

---

## 3. blocks/（ブロック）

1 ファイル 1 ブロック。`blocks/*.json`。

| キー | 必須 | 型と既定値 | 意味 |
|---|---|---|---|
| `id` | はい | 文字列 | ブロック ID。`base:air` は自動で登録済みのため書けない（警告して無視） |
| `color` | はい | 整数 3 個（0〜255） | ブロックの色 |
| `opaque` | いいえ | 真偽値。既定は `true`（ただし `liquid: true` のときは `false`） | 不透明か。`liquid: true` と `opaque: true` の併用は拒否 |
| `liquid` | いいえ | 真偽値。既定 `false` | 液体として描く。`shape` と `textures` との併用は拒否（§3.4） |
| `shape` | いいえ | オブジェクト | 形（§4） |
| `behavior` | いいえ | 行動定義の ID | 行動（§8）。存在しない行動を指すと警告が出て、行動なしで登録される |
| `texture` | いいえ | 模様名または `art:<絵の名前>` | 3 面すべてに使う絵（§3.2） |
| `textures` | いいえ | オブジェクト（`top` `side` `bottom` のうち 1 つ以上が文字列） | 面ごとの絵（§3.3）。`liquid` との併用は拒否 |
| `movable` | いいえ | 真偽値。既定 `true` | `false` なら、ピストンなどの押し出しで動かない |
| `translucent` | いいえ | 真偽値。既定 `false` | `true` なら、アルファで混ぜて描く（ガラスなど）。`false` なら切り抜きで描く |
| `unbreakable` | いいえ | 真偽値。既定 `false` | `true` なら、世界の操作で空気にできない |
| `name` | いいえ | 文字列 | 画面に出す名前。省略時は ID を出す |
| `collision` | いいえ | 真偽値。既定 `true` | `false` なら、プレイヤーの体がすり抜ける（たいまつ・作物など） |
| `collision_height` | いいえ | 0 より大きく 2 以下の数 | 当たり判定の高さ。形の各部分を下端からこの高さの柱にする（`base:fence` は 1.5） |
| `climbable` | いいえ | 真偽値。既定 `false` | `true` なら、はしごのように上り下りできる |
| `fall_multiplier` | いいえ | 0 以上 10 以下の数。既定 `1` | 着地したこのブロックの落下ダメージに掛ける係数（干し草は `0.2`）。`0` で無傷。液体の中に着地したときは係数によらず 0 |
| `random_tick` | いいえ | 規則の配列 | ランダムティックで行う作用（下の「random_tick」） |

未知のキーや型違いは、そのファイルのブロックを捨てる。

### 3.1 最小の例

```json
{ "id": "mymod:marble", "color": [200, 200, 200] }
```

### 3.2 texture（3 面とも同じ絵）

`texture` に書けるのは次のどちらか。

- **模様名**: `speckle`（既定）・`grain`・`blocks`・`leafy`・`flat`。手続きで描く模様。大文字小文字を区別する。
- **絵**: `art:<名前>`。`textures/<名前>.png` を読む（§5）。名前の規則は §5。

模様名以外・絵が見つからない場合は、警告が出て既定の模様（`speckle`）になる。

```json
{ "id": "mymod:brick", "color": [150, 80, 60], "texture": "blocks" }
{ "id": "mymod:checker", "color": [128, 128, 128], "texture": "art:mymod" }
```

### 3.3 textures（面ごと）

`textures` は `top`（上）・`side`（横）・`bottom`（下）の 3 つの面を、それぞれ別の模様名か `art:` 名で指定する。
書いていない面は `texture`、それも無ければ既定の模様（`speckle`）になる。

```json
{
  "id": "mymod:crate",
  "color": [140, 100, 60],
  "textures": { "top": "art:mymod", "side": "blocks", "bottom": "flat" }
}
```

- 面の絵の名前が見つからない・模様名が不正なときは、その面だけ既定に戻して警告が出る。
- 3 面が揃うと `texture` は使われない。そのとき `texture` が書いてあれば、警告が出る（書き間違いの検出のため、未知の模様名は別の警告になる）。
- 絵の升は全体で **11 個まで**（§5）。面ごとの絵が升の残りを超えると、その定義の面は全部捨てられ、警告が出る。

### 3.4 liquid・shape・textures・opaque の組み合わせ

| 組み合わせ | 結果 |
|---|---|
| `liquid: true` と `opaque: true` | 拒否 |
| `liquid: true` と `shape` | 拒否 |
| `liquid: true` と `textures` | 拒否 |
| `liquid: true` と `texture` | 書ける（`BlockJson.cs` は拒否しない） |
| `liquid` を省いて `opaque` も省く | 不透明（`opaque` は `true`） |
| `liquid: true` で `opaque` を省く | 透明（`opaque` は `false`） |

液体の例（`base:water` と同じ形）:

```json
{ "id": "mymod:oil", "color": [40, 30, 20], "liquid": true }
```

### 3.5 movable・translucent・unbreakable

```json
{ "id": "mymod:anvil", "color": [60, 60, 60], "movable": false, "unbreakable": true }
{ "id": "mymod:glass", "color": [190, 225, 235], "opaque": false, "translucent": true }
```

- `movable: false` のブロックは、押し出し（ピストンの `push`）や引き戻し（`retract`）で動かない。`base:piston` と `base:piston_head` がこの例。
- `translucent` は描き方だけを変える。通す・通さないは `opaque` で決まる。

---

### random_tick（ランダムティック）

読み込み中のブロックから無作為に選び、`when` が成り立つ最初の規則を 1 つ行う。1 tick の処理数には上限がある。

| キー | 内容 |
|---|---|
| `when.covered` | 真上が不透明なブロックか液体なら `true` |
| `when.disconnected` | `from`（支えのブロック ID の配列）に、`through`（たどれるブロック。省くと自分）を `distance`（1〜8）歩以内でたどって届かないとき成り立つ。未読み込みの範囲に当たるときは何もしない |
| `replace` | 自分をこのブロックに置き換える（`base:air` で消える） |
| `spread` | `block` のマスを自分と同じブロックにする。`horizontal`・`up`・`down`（0〜4、既定 1）の範囲から `attempts`（1〜8、既定 1）回選ぶ。`when.covered` で先を絞れる |

`replace` と `spread` はどちらか一方を書く。例（`mods/base/blocks/grass.json`）は、覆われたら土に戻り、そうでなければ近くの土へ広がる。

```json
"random_tick": [
  { "when": { "covered": true }, "replace": "base:dirt" },
  { "spread": { "block": "base:dirt", "horizontal": 1, "up": 1, "down": 3, "attempts": 4, "when": { "covered": false } } }
]
```

## 4. shape（形）

`shape` は、ブロックの中心の箱（`center`）と、隣の条件で足す箱（`arms`）を持つ。箱は 0〜1 の座標で、`min` と `max` は全成分で `min < max`。

```json
{
  "id": "mymod:rail",
  "color": [120, 120, 120],
  "opaque": false,
  "shape": {
    "group": "mymod_rail",
    "center": { "min": [0.4, 0, 0.4], "max": [0.6, 1, 0.6] },
    "arms": [
      { "when": { "neighbor_group": "mymod_rail", "dir": "north" }, "min": [0.4, 0, 0], "max": [0.6, 1, 0.4] },
      { "when": { "neighbor_group": "mymod_rail", "dir": "south" }, "min": [0.4, 0, 0.6], "max": [0.6, 1, 1] }
    ]
  }
}
```

| キー | 必須 | 意味 |
|---|---|---|
| `group` | はい | 空でない文字列。同じ group 同士がつながる |
| `facing` | いいえ。既定 `false` | `true` なら、ブロックに向き（north/east/south/west）を持たせる。`when.facing` はこの向きを見る |
| `center` | はい | 常に描く箱 |
| `arms` | いいえ。既定は空 | 条件付きの箱の配列 |

各 `arms` の要素は `min` `max` と、任意の `when` を持つ。`when` を省くと、常に描く。

`when` のキー:

| キー | 必須 | 意味 |
|---|---|---|
| `neighbor_group` | はい | 隣のブロックの group。**自分の group か、いずれかのブロックの `shape.group` だけ** 書ける。それ以外は拒否する（`ShapeJson.cs`）。書けても、その group のブロックが読み込まれないと、腕は一度も出ない（警告） |
| `dir` | はい | `north` `east` `south` `west` `up` `down` のどれか（`shape` の `when` は、この 6 つだけ。行動の `neighbor` の `front` などは使えない） |
| `facing` | いいえ | `north` `east` `south` `west`。隣のブロックの向きがこれと同じときだけ、この腕を描く。隣の group が `facing: true` の形を持たないと、この腕は一度も出ない（警告が出る） |

階段の例（`mods/base/blocks/stairs.json` と同じ形）:

```json
{
  "id": "base:stairs",
  "opaque": false,
  "color": [150, 150, 150],
  "shape": {
    "group": "stairs",
    "facing": true,
    "center": { "min": [0, 0, 0], "max": [1, 0.5, 1] },
    "arms": [
      { "min": [0, 0.5, 0], "max": [1, 1, 0.5] },
      { "when": { "neighbor_group": "stairs", "dir": "south", "facing": "east" }, "min": [0.5, 0.5, 0.5], "max": [1, 1, 1] },
      { "when": { "neighbor_group": "stairs", "dir": "south", "facing": "west" }, "min": [0, 0.5, 0.5], "max": [0.5, 1, 1] }
    ]
  }
}
```

`neighbor_group` の照合は、全 mod の `shape.group` を先に集めてから行う。そのため、後の mod の group も参照できる。
ただし、その group を持つブロックが 1 つも読み込まれないと、腕は一度も出ない（警告が出る）。

---

## 5. textures/（絵）

絵には 2 種類のファイルがある。

| ファイル | 読むのは | 役目 |
|---|---|---|
| `textures/<名前>.png` | ローダー（`ModLoader`）と描画（Godot 側の `ArtTileLoader`） | 実際に描かれる絵。ブロックの `art:<名前>` が参照する |
| `textures/<名前>.art.json` | ゲーム内のアートエディタ（`ArtFileStore`） | 編集用の元データ（`sandbox-art` 形式）。ローダーは読まない |

- ブロックに描かせるには **`.png` が必要**。`.art.json` だけでは絵にならない（「絵が見つかりません」の警告になる）。
- 絵の名前（`art:` の後ろ）の規則: 先頭は英小文字。続きは英小文字・数字・`_`。32 文字まで。
- PNG を探すのは全 mod の `textures/` から。同じ名前の PNG が複数の mod にあると、名前順で先の mod の絵を使い、後の mod の絵は捨てて警告が出る。
- 拡張子は大文字小文字を区別しない（`.PNG` も見つかる）。名前そのものは完全一致。
- **絵の辺は 16・32・64 のどれか（正方形）**。それ以外は描画側の読込（`ArtTileLoader` → `TextureAtlasLayout.BuildRgba`）で拒否される。`ModCheck` は PNG の大きさを見ないので、この検査は通らない（Godot を起動して確かめる。NOT RUN）。

### 絵の升（容量）

模様の升は 16 個中 5 個（`speckle` `grain` `blocks` `leafy` `flat`）。残りの **11 個が絵の升**（`TextureAtlasLayout.ArtCapacity`）。
同じ名前の絵は 1 個の升を使う。12 個目以降の新しい絵を使うブロックは、警告が出て捨てられる（`texture` か `textures` の面が外れる）。

---

## 6. items/（アイテム）

```json
{ "id": "mymod:crate_item", "places_block": "mymod:crate" }
```

| キー | 必須 | 意味 |
|---|---|---|
| `id` | はい | アイテム ID |
| `places_block` | いいえ | 置くブロックの ID。存在しないブロックを指すと、アイテムの定義ごと捨てられ、警告が出る。`base:air` を指すと、警告が出て、このキーだけ無視する（アイテムは残る） |

アイテムは `id` と `places_block` の 2 つだけ。名前や数量は持たない。

---

## 7. recipes/（レシピ）

```json
{
  "id": "mymod:crate_recipe",
  "station": "base:workbench",
  "ingredients": [ { "item": "base:planks_item", "count": 4 } ],
  "result": { "item": "mymod:crate_item", "count": 1 }
}
```

- `ingredients` は空でない配列。同じ材料は 1 つにまとめる（重複は拒否）。
- `count` は 1〜9999 の整数（材料も完成品も、どちらも必須）。
- 材料と完成品のアイテムは、全 mod のアイテムを読んでから解決する。存在しなければ、そのレシピは捨てられる。
- `station` は作業台の ID。どの行動定義の `craft` にも同じ `station` が無いと、警告が出て、このレシピは作られない。

---

## 8. behaviors/（行動定義）

ブロックの動き（状態・遷移・作用・信号）を書く。ブロックは `behavior` で行動定義を指す。

```json
{
  "id": "mymod:lamp",
  "interact": true,
  "initial": "off",
  "states": {
    "off": {
      "transitions": [ { "when": { "player_interact": true }, "to": "on" } ]
    },
    "on": {
      "animation": "mymod:bob",
      "signal": 15,
      "transitions": [ { "when": { "player_interact": true }, "to": "off" } ]
    }
  }
}
```

ブロック側: `{ "id": "mymod:lamp", "color": [255, 220, 120], "opaque": false, "behavior": "mymod:lamp" }`

### 8.1 トップレベル

| キー | 必須 | 意味 |
|---|---|---|
| `id` | はい | 行動 ID |
| `initial` | はい | 最初の状態。`states` にある名前であること |
| `states` | はい | 空でないオブジェクト。状態名 → 状態 |
| `interact` | いいえ | `true` なら、プレイヤーの右クリックが働く。`player_interact` と `has` `take` `give` は、このとき（右クリックの tick）だけ働く |
| `interact_items` | いいえ | 右クリックに使える持ち物（アイテム名の配列）。存在しないアイテム名は警告して捨てる |

### 8.2 状態

| キー | 意味 |
|---|---|
| `animation` | 状態に入っている間に流すアニメーション（§9）。存在しなければ警告して無しにする |
| `signal` | 0〜15 の信号の強さ |
| `transitions` | `[ { "to": 状態名, "when": 条件 } ]` の配列 |
| `on_enter` | 状態に入った時に 1 回だけ行う作用（§8.4）の配列 |

### 8.3 条件（`when`）

`when` には、次のうち **1 つだけ** のキーを書く（2 つ以上は拒否）。

| キー | 書き方 | 意味 |
|---|---|---|
| `timer` | 1〜72000 の整数 | その状態に入ってから、この tick 数が経ったら真（例: `base:button` の `pressed`） |
| `signal_at_least` | 0〜15 の整数 | 信号の強さがこれ以上なら真 |
| `player_interact` | `true` | 右クリックがあったら真（`interact: true` が必要） |
| `player_on` | `true` | プレイヤーの体がこのブロックの上に接している間、毎ティック真。画面側がプレイヤーの位置を渡す。体が無い（探針が無い）ときは偽。歩けるようになるまでは、画面から真になることは無い（#283） |
| `all` | 空でない条件の配列 | すべてが真 |
| `any` | 空でない条件の配列 | どれか 1 つが真 |
| `not` | 条件 1 つ | 偽なら真 |
| `neighbor` | `{ "dir": 方向, "block": ID（任意）, "state": 状態名（任意） }` | 隣が指定のブロック／状態のとき真。`block` と `state` のどちらかは必要 |
| `chance` | `{ "num": N, "den": M }`（0 ≤ N ≤ M、1 ≤ M ≤ 1000000） | N/M の確率で真 |
| `has` | `{ "item": ID, "count": 1〜9999 }` | 操作者が持っているとき真（右クリックの tick だけ働く） |
| `stat_below` | `{ 数値: N }`（数値は §10 の `stats` の ID か短い名前。N は 0 以上の整数） | 操作者の数値が N 未満のとき真。例: `{ "hunger": 20 }` |

`neighbor` の `dir` は `north` `east` `south` `west` `up` `down` `front` `back` `left` `right`。

`all` と `any` の例（`base:wheat` と `base:fire` と同じ書き方）:

```json
{ "when": { "all": [ { "player_interact": true }, { "has": { "item": "base:wheat", "count": 1 } } ] }, "to": "eaten" }
{ "when": { "any": [ { "signal_at_least": 1 }, { "timer": 20 } ] }, "to": "idle" }
```

`all` と `any` の中の条件は、どれも条件 1 つ（キーは 1 つだけ）。`not` の中に `all` や `any` を入れてもよい。

### 8.4 作用（`on_enter`）

| 作用 | 書き方 | 意味と上限 |
|---|---|---|
| `push` | `{ "dir", "limit": 1〜12, "fill": ブロック（任意）, "ticks": 1〜20 }` | 向きに押し出す。`fill` は空いた所に置くブロック |
| `retract` | `{ "dir", "clear": ブロック（任意）, "pull": 0 か 1, "ticks": 1〜20 }` | 引き戻す。`clear` は空いた所に置くブロック |
| `fall` | `{ "dir", "ticks": 1〜20 }` | 向きの隣が空気なら、自分を 1 マス移す（重力）。隣が空気でなければ何もしない。1 回で動くのは 1 マスだけで、同じティックに上の列へ連鎖しない。`base:gravity`（砂・赤い砂・砂利）が使う |
| `take` | `{ "item", "count": 1〜9999 }` | 操作者の持ち物から取る |
| `give` | `{ "item", "count": 1〜9999 }` | 操作者に渡す |
| `replace` | `{ "block": ID }` | 自分を別のブロックに置き換える。`base:air` にすると自分を消す（例: `timer` で `gone` へ遷移し、`gone` の `on_enter` に `replace` で仮設の足場を消す） |
| `spread` | `{ "dir", "into": [ID, …]（1〜8 個） }` | 向きの隣が `into` のどれかのブロックなら、そこへ自分と同じブロックを置く（広がり・流れ）。置いた先も同じ定義なので、時間をかけて連鎖する。隣が合わない・読み込まれていない・底の固定マスのときは何もせず、遷移は成立する |
| `area_replace` | `{ "radius": 1〜4, "block": ID }` | 周囲の箇所を置き換える |
| `craft` | `{ "station": ID }` | その作業台のレシピを作る（§7） |
| `damage` | `{ "amount": 1〜20 }` | 操作者の体力を減らす |
| `restore_hunger` | `{ "amount": 1〜20 }` | 操作者の空腹を戻す |
| `stat` | `{ "id": 数値, "add": -9999〜9999（0 以外） }` | 操作者の数値を増減する。定義の範囲に丸める |
| `set_respawn` | `{ "up": 1〜8 }` | 操作者のリスポーン地点をこの上の位置にする |

`dir` は `push` `retract` `fall` `spread` でも `north` ～ `right` の 10 個を使える（例: `base:piston` は `front`）。
存在しないブロック・アイテムを指す作用は、警告が出て捨てられるか、その遷移ごと起きなくなる（§8.5）。

### 8.5 警告に出る主な事故

- 存在しないアニメーション・ブロック・アイテムを指している。
- 効果（`on_enter`・`animation`・`signal`）が 1 つも無い行動定義は、警告が出る（そのブロックは動きも見た目も出ない）。
- `has` `take` `give` は右クリックの tick でしか働かないのに、`interact` が無い。
- `craft` の作業台に合うレシピが無い／レシピの作業台に合う `craft` が無い。

---

## 9. animations/（アニメーション）

```json
{
  "id": "mymod:bob",
  "duration": 0.4,
  "loop": true,
  "keyframes": [
    { "time": 0.0, "position": [0, 0, 0] },
    { "time": 0.2, "position": [0, 0.1, 0], "ease": "in_out" },
    { "time": 0.4, "position": [0, 0, 0] }
  ]
}
```

| キー | 必須 | 既定・規則 |
|---|---|---|
| `id` | はい | アニメーション ID |
| `duration` | はい | 正の有限な数 |
| `loop` | いいえ | 真偽値。既定 `false` |
| `pivot` | いいえ | 3 要素・各成分 0〜1。回転の中心。省略可 |
| `keyframes` | はい | 空でない配列。`time` の昇順・重複なし。先頭の `time` は 0、末尾の `time` は `duration` と一致（誤差 0.0001 まで） |

キーフレームのキー:

| キー | 既定 | 規則 |
|---|---|---|
| `time` | 必須 | 数値 |
| `position` | `[0, 0, 0]` | 3 要素 |
| `rotation` | `[0, 0, 0]` | 3 要素 |
| `scale` | `[1, 1, 1]` | 3 要素 |
| `ease` | `linear` | `linear` `in` `out` `in_out` のどれか |

## 10. stats/（数値）

プレイヤーの数値（体力・空腹・渇きなど）を定義する。`mods/base/stats/` の `health.json` と `hunger.json` が実例。

```json
{
  "id": "mymod:thirst",
  "label": "渇き",
  "max": 20,
  "change": [ { "every": 600, "add": -1 } ]
}
```

| キー | 必須 | 既定・規則 |
|---|---|---|
| `id` | はい | 数値の ID |
| `label` | いいえ | 画面の名前。省略は ID |
| `min` | いいえ | 0〜9999 の整数。既定 0 |
| `max` | はい | `min` より大きく 9999 以下 |
| `initial` | いいえ | `min`〜`max`。既定は `max` |
| `change` | いいえ | 時間による増減の配列。`every`（1〜72000 tick）、`add`（0 以外）、`when`（任意） |
| `at_min` | いいえ | `{ "respawn": { "after": 1〜72000 } }`。下限になると死亡し、この tick 数の後に復帰する |

- `when` は `{ "stat": { "id": 数値, "at_least": N, "at_most": M } }`（`at_least` と `at_most` はどちらか必須）と `all` / `any` / `not`。
- `when` のある増減は、条件が外れるか、下限・上限でそれ以上変えられない間は、数えた tick を捨てる。
- 短い名前（`hunger`）は、その名前を持つ数値のうち先に読んだものを指す。名前が `health` と `hunger` の数値は、ダメージ・`restore_hunger` と、保存の `Health` / `Hunger` 欄に使う。
- 数値は画面の右上に ID の順で出る。死亡中でも移動はできる。
- 体力と空腹以外の値は、`world.json` の `Stats` に保存する。

## 11. そのほかのフォルダ（概要のみ）

この文書では、それぞれの細かい書式を省く。正しい形は各 `*Json.cs` を見ること。

| フォルダ | 読むファイル | 主なキー | 注意 |
|---|---|---|---|
| `entities/` | `EntityJson.cs` | `id` `health` `speed` `spawn` `behavior` | 出現と移動はまだ行わない（読込と検証だけ） |
| `biomes/` | `BiomeJson.cs` | `temperature` `humidity` `base_height` `amplitude` `top` `filler` `filler_depth` `plants` | ID はファイル名。`top` と `filler` に存在しないブロック名を書くと警告が出る |
| `worldgen/` | `WorldGenJson.cs` | `stone` `water` `water_bed` `sea_level` `noise_cell` `shore_band` `caves` `flat_substitutes` `surface` | ID はファイル名 |
| `ores/` | `OreJson.cs` | `block` `min_y` `max_y` `attempts` `size` | ID はファイル名 |
| `structures/` | `StructureTemplateJson`（`format`・`name`・`size`・`palette`・`cells`） | `mods/base/structures/cottage.json` が実例 | ID はファイル名。パレットのブロックは全 mod 読込後に解決する |

## 12. 読込後の検査（まとめ）

- すべての警告は `ModCheck` の出力に「警告:」の行として出る。ファイルのパスが先頭に付く。
- 警告が出ても、読み込みは続く（その定義だけ捨てる、または該当の部分だけ既定に戻す）。
- 定義を捨てたり、部分を既定に戻したりするときは、必ず警告が出る。

## 13. 例の検査

この文書の例は、`ModCheck` で検査する（出力先は作業の一時フォルダ。リポジトリには入れていない）。

1. `ModCheck new mymod` で雛形を作る（`mymod.png`・`mymod.art.json`・ブロック・アイテム）。
2. §3 〜 §9 の例の JSON を `mymod/` の対応するフォルダに置く（ID の名前空間は `mymod`）。
3. `mods/base` と一緒に `ModCheck` に通す。`base:workbench`・`base:planks_item`・`base:piston` などは base の定義を使う。

検査の結果は §15 に書く。

## 14. 古い計画文書との食い違い

`docs/superpowers/` の計画・設計文書は、書いた時点の案を残している。次の箇所には、実装に合わせた注記（`> 注記（#NNN）`）を足した。注記の無い古い記述は、書式として使わず、この文書と実装を見ること。

- 面別の絵（`textures`）は実装済み: `specs/2026-12-15-block-look-references.md`（「未設計」は古い）
- `movable`・`liquid`・`opaque` の既定値と書けるキー: `plans/2026-12-10-block-item-behavior.md`
- `when.neighbor_group` は登録済みの group だけ、`when.facing` と `shape.facing` は実装済み: `specs/2026-12-11-connected-blocks-design.md`
- `liquid` と併用できないもの: `specs/2026-12-13-visual-design.md`
- 絵の `MaxSize` は削除済み、台本は 3 本: `plans/2026-12-15-art-canvas-size.md`（#241）
- 操作の文書（数字キー・中クリック・Q・Ctrl+Z・F1）: `specs/2026-12-12-verification-ci-license-design.md`、`specs/2026-12-12-structure-templates-design.md`、`specs/2026-12-14-art-editor-design.md`、`specs/2026-12-14-graphics-settings-design.md`（#240。F1 は左下の操作一覧の表示／隠しに使う。既定は「F1: 操作を表示」の 1 行だけ）

## 15. 検査の結果

- §13 の例（§3 〜 §9 の JSON、`ModCheck new mymod` の雛形）を `mods/base` と一緒に `ModCheck` に通した。結果は「問題はありません」（終了コード 0）。
- 負の確認: `liquid` と `opaque: true` を併用した 1 件を足すと、警告 1 件になることを確かめた（ModCheck が黙って通しているのではないことの確認）。
- 未実施（NOT RUN）: Godot 上の見た目（絵の拡大、面の向き、液体の描き方、腕の形）と、PNG の辺の検査（16・32・64 以外は Godot 起動時に拒否される）。
