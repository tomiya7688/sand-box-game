# 作業台とクラフトの設計（#308）

作成日: 2027-01-04
改訂: 2026-12-28（レシピ JSON の形と効果の書式は、既存の書式（`mods/base/behaviors`、`src/Core/Behavior/BehaviorJson.cs`）にならう新規の形として定めた。効果 `craft` は今の `EffectKeys` に無く、レシピの読込（`RecipeJson`、`LoadRecipes`）も無い）
ステータス: 設計のみ（実装なし）。値と挙動はすべて**未検証**。エンジン上の確認は未実施（NOT RUN）。

## 1. 現状（読み取りのみ）

- 持ち物は `PlayerState.Inventory`（アイテム ID → 個数）。枠とスタック上限は無い（上限は int の最大値だけ）。
- 動きの効果は `on_enter` の配列に書く（`push` / `retract` / `take` / `give` / `replace`）。`take` / `give` の個数は 1〜9999。条件には `has` / `player_interact` / `timer` がある。レシピは無い。
- `base:planks` と `base:oak_log` はブロックだけで、アイテム定義が無い（`mods/base/items` で確認）。
- 掘って材料を入手する仕組みは無い（#297）。
- 2026-12-28 の生存の数値の設計は「作業台は behaviors の JSON だけで書く」と決めていた。本書はその方式と「1 レシピ 1 状態」の Ruling を置き換える。

## 2. Approaches

- **A: behaviors だけ**（`has` → `take` → `give`、1 レシピ 1 状態）。C# の追加は要らないが、レシピを足すたびに作業台の JSON を書き換えるので、別の mod がレシピを足せない。
- **B: レシピ JSON と汎用の効果 `craft`（採用）**。レシピはファイルを足すだけで増え、作業台の JSON は変わらない。
- **C: B に加えて 3x3 の格子画面と形の照合**。Minecraft に近いが、画面、枠、ドラッグ操作が先に要り、どれもまだ無い。

採用理由: B は、mod がレシピを足せる最小の形で、画面が無くても動く。C へは形の項目と画面を足して進める。

## 3. 決定

- Ruling: レシピは `mods/<名前空間>/recipes/*.json`（1 ファイル 1 件）に書き、読込は新しい `RecipeJson`（`src/Core/Mods/`、ItemJson と同じ作り）と `ModLoader.LoadRecipes` で行い、C# にはブロック ID もアイテム ID も書かない — 本体も mod も同じ形式で足せるようにするため（CLAUDE.md 8b） — 誤って後から形式を変えると全レシピファイルを書き直す必要がある。
- Ruling: 最小版は順不同（shapeless）だけ作り、形の項目は後で足す（既存レシピは順不同のまま残す） — 持ち物に格子が無く、置き方を表せないため — 形を足したあとに同じ材料の 2 レシピが衝突したとき、優先順を決め直す費用。
- Ruling: 完成品は `Inventory` へ直接入れ、取り出し操作は画面を作るときに足す — 出力スロットの仕組みがまだ無いため — 取り出しが無い間は、作れたことを画面で確かめられない。
- Ruling: 材料の消費と完成品の加算は 1 回の操作にし、どちらか一方でも失敗したら両方とも行わない（作らず、材料も減らさない。個数の合計が int の上限を超える場合が該当する） — 材料も完成品も失わないため — 誤ると材料か完成品が消える。
  - 注: 枠を新設して地面に落とす方式にするなら、この判定を差し替える。
- Ruling: 1 回の `craft` で 1 件だけ作り、作れるレシピが複数あればレシピ ID の順で最初のものを作る — 選択画面が無く、結果を決まったものにするため — 誤ると欲しいものを選べず、意図しない完成品になる。
- Ruling: 読込の検証は `take` / `give` と同じ規則に揃える（未知のキー、キーの重複、個数の範囲 1〜9999、同じ材料の重複を拒否）。無効なレシピは、そのファイルだけ捨てて警告する — 既存の方針（ItemJson、BehaviorJson）と同じにして、テストを流用するため — 規則を別々にすると、同じ入力への扱いが食い違い、テストを流用できなくなる。
- Ruling: 読込は items の後に行う — 材料と完成品の項目を解決するため — 順序を誤ると材料・完成品の ID が解決できず、全レシピが無効になる。
- Ruling: 作業台の `craft.station` と一致するレシピが 1 件も無い、または一致する作業台が 1 つも無いときは警告する — 届かないレシピを黙って残すと、設定の誤りに気づけないため — 警告を省くと、mod の書き間違いが見つからない。

## 4. 仕組み: レシピによるクラフト（汎用の仕組み 1 つ）

エンジンに足すのは「レシピ JSON を読み、効果 `craft` で 1 件作る」一般的な手順だけ。特定のブロック ID やアイテム ID は C# に書かない。

レシピの形（`mods/base/recipes/planks.json`。キーは id / station / ingredients / result のみ）:

```json
{
  "id": "base:planks",
  "station": "base:workbench",
  "ingredients": [ { "item": "base:oak_log_item", "count": 1 } ],
  "result": { "item": "base:planks_item", "count": 4 }
}
```

効果（作業台の behaviors の状態 `crafting` の `on_enter` 配列に入れる。`take` / `give` と同じ書式）:

```json
"crafting": {
  "on_enter": [ { "craft": { "station": "base:workbench" } } ],
  "transitions": [ { "when": { "timer": 1 }, "to": "waiting" } ]
}
```

- `station` は作業台の種類を表す名前（ID 形式の文字列）。同じ名前を指す別のブロックでも使える。`craft` の `station` とレシピの `station` が一致したものだけが対象になる。
- 手順: `station` が一致するレシピを ID 順に調べる → 材料がそろい、完成品が入る最初の 1 件を選ぶ → 材料を減らし、完成品を加える（1 回の操作）。無ければ何も起きない。
- `craft` は行為者（操作した人）の持ち物を使うので、`take` / `give` と同じく操作者が要る。
- 実装に要る変更（未実装）: 今の `BehaviorJson` は `EffectKeys`（`src/Core/Behavior/BehaviorJson.cs:11`）に `craft` が無く、`ParseEffect` も解釈しない。そのため上の `craft` は未知のキーとして拒否される。実装では `EffectKeys` と `ParseEffect` に `craft` を加える。
- 作業台は `waiting` →（`player_interact`）→ `crafting`（`on_enter` で `craft`）→（`timer` 1）→ `waiting` の 2 状態。

## 5. 最小の内容（すべて未検証）

ブロック・アイテム: 新規に `base:workbench`（ブロック）と `base:workbench_item`、`base:oak_log_item`、`base:planks_item`。既存のアイテムは `base:stone_item`、`base:slab_item`、`base:ladder_item`（`mods/base/items` で確認）。

| レシピ ID | 材料 | 完成品 |
|---|---|---|
| `base:ladder` | `planks_item` 7 | `ladder_item` 3 |
| `base:planks` | `oak_log_item` 1 | `planks_item` 4 |
| `base:slab` | `stone_item` 3 | `slab_item` 6 |

- 3 件は材料が互いに異なる。ただし丸太と板 7 枚以上を両方持つと、ID 順で梯子が先に作られる。
- 作業台自体のレシピは入れない。作業台が無いと作業台を作れないためで、当面は設置候補から置く。
- #297 が入るまで、材料は通常の遊びでは増えない。確認はテストで持ち物に直接入れて行う。

## 6. 実装時に確かめること

- Core のテスト: レシピの読込と検証（未知のキー、重複、個数の範囲）、成功、材料不足、上限超え、ID 順の選択、station の警告。
- Godot 層: 右クリックで操作者が渡ること、持ち物の保存。いずれも NOT RUN。
- `workbench_item` などを足すと、設置候補の 9 枠からあふれる可能性がある（#202）。
- 結果の表示が無いので、作れたかは画面で分からない（持ち物画面の設計が別に要る）。
- レシピ ID（`base:planks`）と同じ名前のブロック ID があるが、名前空間は別なので衝突はしない。読む人の混乱を避けるため、レシピ ID に `_recipe` を付ける案もある（未決）。

## 7. 今回やらないこと

形のあるレシピ、レシピ選択画面、まとめて作る操作、道具や燃料、製作時間、レシピの習得。

## 利用者の判断

1. 最初の版は、選択画面なし（右クリックで ID 順の 1 件を作る）でよいか。画面を待つなら、#308 は持ち物画面の後になる。
2. 将来、材料を 3x3 に並べる操作（Minecraft 型）を目標にするか、一覧から選ぶ操作（Terraria 型）にするか。
3. レシピ ID の付け方（ブロックと同名のままにするか、`_recipe` を付けるか）。
