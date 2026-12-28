# 作業台（クラフト台）の仕組み調査 — Issue #308 向け

対象: Issue #308（作業台とサバイバル用アイテム）
状態: 調査メモ。外部サイトは参照していない（Web アクセスなし）。すべての主張は「要確認（記憶）」。

## 1. 6 作品の比較（記憶ベース）

各項目の (a) は「作業台を必要とするか・どこに置くか」、(b) は「距離・範囲のルール」、(c) は「作業台の複数化・組み合わせ」。

| 作品 | (a) 作業台の扱い | (b) 距離・ルール | (c) 複数・組み合わせ |
|---|---|---|---|
| Minecraft | 作業台ブロックを置き、そのGUIを開いて作る。インベントリ内の 2x2 とは別 「要確認（記憶）」 | 開いている間は GUI で作る。ブロックからの距離で閉じる判定あり（要確認（記憶）: 約 4〜5 ブロック程度） | 複数設置可。ただし「どの台と組み合わせる」概念はなく、台は 1 つずつ独立（要確認（記憶）） |
| Terraria | 作業台・炉・金床などを近くに置く「近接条件」型。インベントリで作れるものもある 「要確認（記憶）」 | 周囲の範囲内（要確認（記憶）: 画面内に近い範囲） にあるかで判定 | 複数の種類の台が同時に近くにあれば、その組み合わせのレシピが使える（要確認（記憶）） |
| Starbound | 作業台（クラフトステーション）を設置して使う。近くにあると作れるものが増える 「要確認（記憶）」 | 近接判定（要確認（記憶）: 数タイル程度の範囲） | 複数の台を近くに並べて組み合わせる仕組みがある（要確認（記憶）） |
| Core Keeper | 作業台は「近くにある」ことが条件のレシピが多い。インベントリのクラフトとは別枠 「要確認（記憶）」 | 近接範囲（要確認（記憶）: プレイヤーの周囲の一定範囲） | 複数の台が近くにあれば、それぞれのレシピが使える（要確認（記憶）） |
| Don't Starve | 作業台（Science Machine / Alchemy Engine など）を設置。近くで作る 「要確認（記憶）」 | 近接判定（要確認（記憶）: 数タイル） | 種類の違う台を同じ場所に置いて、それぞれのレシピを使う（要確認（記憶）） |
| Cube Life | 作業台・調合台などを設置し、近くで作る 「要確認（記憶）」 | 近接判定（要確認（記憶）） | 複数設置可（要確認（記憶）） |

要点（すべて要確認（記憶））:
- 「インベントリで作る（台不要）」と「台の近くで作る」の 2 系統がある作品が多い。
- 台の要否は、近接の距離（数タイル〜画面範囲）で判定するのが一般的。
- 台は複数の種類が同時に近くにあると、その組み合わせのレシピが使える作品がある。

## 2. 現在のエンジンの仕組み

- `src/Core/Behavior/EffectPlanner.cs:191-197` の `TryPlanCraft(string station, ...)` は、`recipe.Station != station`（:197）で一致判定しているだけ。
- `src/Core/Recipes/RecipeRegistry.cs:43-44` の `All` は全レシピを ID の順（ordinal）で返す。
- つまり「station という文字列が一致するレシピ」を ID 順に調べ、材料がそろうものを 1 件作る。
- 距離の判定、近くにある台の一覧、複数台の組み合わせは、次の検索では見つからなかった（`src/Core/Behavior` 内のみを対象）:
  - 実行: `grep -rniE "distance|nearby|near|within|station" src/Core/Behavior`（`BehaviorJson.cs` は `src/Core/Behavior/BehaviorJson.cs` で、この検索に含まれる）
  - 結果: distance / within の一致は `EffectPlanner.cs:110`（`CellsWithin(origin, area.Radius)` の呼び出し）と `EffectPlanner.cs:177`（`CellsWithin` の定義）の 2 箇所だけで、どちらも area_replace 用の範囲計算であり、台には使われていない。nearby / near の一致は無い。station の一致は `StateEffect.cs:21`（doc コメント）と `:22`（`CraftEffect(string Station)` の定義）、`BehaviorJson.cs:14`（`CraftAllowed`）、`:293`（コメント）と `:300-305`（`ParseCraft` の読込）、`EffectPlanner.cs:138`（`TryPlanCraft` の呼び出し）、`:188`（コメント）、`:191`（定義）、`:197`（`recipe.Station != station` の照合）。近くの台を列挙する処理は無い。
  - 複数台: `CraftEffect` は `Station` を 1 つだけ持つ（`StateEffect.cs:22`）。`TryPlanCraft` の呼び出しは `EffectPlanner.cs:138` の 1 箇所だけ。

## 3. 距離ベースの作業台に必要なもの（案）

1. 「プレイヤーの近くにある station の集合」を求める一般的な問い合わせ（例: 半径 N の範囲で、指定の状態を持つブロックを列挙）。特定のブロック ID を C# に書かない（CLAUDE.md 8b）。
2. レシピの `station` を単一文字列から「station 条件の集合（すべて近くにあること）」に広げる。既存の文字列一致は、集合の要素 1 つとして扱えば後方互換を保てる。
3. 半径などの値は JSON（mod）側で指定できるようにする。
4. 判定は計画時（EffectPlanner）で行い、実行時の結果と食い違わないようにする。距離は計画時に判定できる: `TryPlan(WorldPos origin, ...)`（`EffectPlanner.cs:76`）は `origin` と `_world` を持っている。ただし現在の `TryPlanCraft` は `station`・`actor`・`counts`・`edits` しか受け取らないので、距離は判定できない。
   - **必須の変更（この文書の時点では未記載だった）**: `EffectPlanner.cs:138` の呼び出しを `TryPlanCraft(craft.Station, origin, actor, counts, edits)` の形に変え（`origin` を渡す）、`TryPlanCraft`（`EffectPlanner.cs:191`）の引数に `WorldPos origin` を足す。`TryPlanCraft` は `_world` から origin の周囲の station を求めて、レシピの station 条件がそろうかを判定する。呼び出しは 138 の 1 箇所だけなので、影響範囲はこのファイル内に収まる。
   - 上の変更は計画時の判定に必要なもの。`_world` から近くの station を列挙する一般的な問い合わせ（項目 1）は、まだ存在しない。

## 4. 未決事項（Issue #308 で決める）

- 距離の単位と判定方法（中心からの矩形か、円か）。
- 台を複数並べたときの組み合わせを許すか。
- 作業台の GUI（メニューを開く方式）と、近接方式のどちらを採るか。

以上。実装はしていない。
