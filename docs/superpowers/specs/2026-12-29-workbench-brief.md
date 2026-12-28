# 作業台・クラフトの方針（#308）

状態: 設計のみ（実装なし、テストなし、画面確認なし — 未実施（NOT RUN））。
関連: Issue #308（作業台・クラフト）。

## 1. #308 が求めていること

- 作業台を 1 種置き、そこでレシピに従って品物を作れること。
- レシピと作業台を mod の JSON で足せる見込み（未確認）。Issue #308 は「できる見込み（未確認）」とし、一般的な「近くの設備」の仕組みを前提にしている。8b の方針に沿う。
- 最小版は「作業台 1 種とレシピ数件」。
- 既存ゲームの調査（Minecraft の 3x3、Terraria の近くの設備、DQB2 の設備ごとのレシピ、Luanti の格子）を調べている。形の一致や「近くの設備」は調査の対象として挙がるが、Issue は候補を指定していない。（要確認）

## 2. 今のレシピの仕組み（コードで確認済み）

- 読込: `src/Core/Mods/RecipeJson.cs` が `{id, station, ingredients, result}` を検証する。未知のキー、重複キー、個数 1〜9999 の外は拒否する。
- 登録: `src/Core/Recipes/RecipeRegistry.cs`。ID の重複、材料なし、個数 0 以下は登録しない。
- 読込の場所: `ModLoader.LoadRecipes`（`mods/<ns>/recipes/*.json`）。`WarnStationMismatches` が、作業台の名前に一致する `craft` が無いレシピに警告を出す。
- 実行: `EffectPlanner.TryPlanCraft`。`craft` 効果が動くと、操作したプレイヤーの持ち物から材料を引き、完成品を加える。
- 表せること: 材料は順不同の一覧（形は無い）、作業台は名前 1 つ、同じ作業台のレシピは ID の順で最初に作れるものが 1 件作られる。
- 表せないこと: 形（格子）、作業台を複数同時に使うこと、近くの設備の判定、習得（解放）条件。
- 既存の JSON: `mods/base/recipes/` に planks、ladder、bread、slab、smelt_stone。作業台は `mods/base/blocks/workbench.json` と `mods/base/behaviors/workbench.json`（操作で `crafting` に入り、`craft` を行い、タイマーで戻る）。

注: `src/Core/Behavior/StateEffect.cs:21` の `CraftEffect`（同 `:22`）の注釈「レシピの読込はまだ無い」は古い。今は読込（`src/Core/Mods/ModLoader.cs:849` の `LoadRecipes`、登録は `:876` の `Register`）と実行（`src/Core/Behavior/EffectPlanner.cs:137-140` の `case CraftEffect`、`TryPlanCraft` は `:193`）の両方がある。直すのは別の小さな作業。

## 3. 「近くの設備」は今の JSON で足りるか

- 作業台を操作したとき、クラフトはその作業台のブロックの状態で動く。だから「作業台の近くで作る」は今の仕組みで成り立つ。
- 足りないのは次の 2 つだけ:
  - 作業台を 2 種以上（例: かまどと作業台）同時に使うレシピ。今の `station` は 1 つの名前しか持てない。
  - 作業台の周りの一定の範囲から設備を探すこと。`NeighborCondition`（`src/Core/Behavior/Condition.cs:28`）は向き・ブロック・状態しか持たず、範囲を指定する項目は無い。

## 4. 最小版: 新しい C# は要らない

- 作業台 1 種（既存の `base:workbench`）と、`station: base:workbench` のレシピ数件（既存の planks、ladder、bread で足りる）。
- 確認が要るもの: 作業台の操作から作るまでの一連の流れを、Godot 上で確かめること（未実施、NOT RUN）。
- 結論: #308 の最小版は、今の JSON と `craft` 効果だけで作れる。

## 5. 選択肢

**案 A: JSON だけで進める（今の仕組み）**
- 作業台は 1 種。レシピは順不同の材料と、作業台 1 つの組み合わせ。C# は変えない。
- 利点: 既に動く経路を使うので、リスクが小さい。mod の JSON だけで追加できる（8b に合う）。
- 欠点: 2 種以上の設備を使うレシピ、範囲内の設備、形の一致は作れない。Terraria 型の設備は後回し。（要確認）

**案 B: 一般的な仕組みを 1 つ足す（「範囲内の設備」）**
- `craft` に任意の `radius` を足し、作業台の周りの立方体（半径内の全マス）に `station` の名前のブロックがあるかを見る。レシピの `station` は複数指定できるようにする（または、設備の一覧を別に持つ）。
- 利点: 設備の組み合わせと範囲が JSON で書ける。Terraria 型の「近くの設備」に近づく。（要確認）
- 欠点: `EffectPlanner` と `BehaviorJson`、`RecipeJson` を変える。検証（範囲の上限、設備 ID の解決）とテストが要る。`WarnStationMismatches` も直す。作業量が増え、実機の確認も要る。

## 6. 選ぶ案

**案 A を選ぶ。** 理由: #308 の最小版は既に JSON で足りる（作業台とレシピの例が base にある）。今すぐ作れて、8b（機能は JSON で足す）にも合う。案 B は、2 種以上の設備や範囲のレシピが要るとわかってから、一般的な仕組みを 1 つ足すときに行う。判断の前提: 最初の版は作業台 1 種で十分。間違っていた場合の費用: 設備の組み合わせが必要になったとき、`station` を複数にする変更と、その互換の作業が要る（レシピの JSON 形式が変わる）。

次の一手: 案 A で、作業台とレシピ数件を base に揃え、読込と作成を確かめるテストを足す（テストは未実施、NOT RUN）。案 B は、Issue #308 に「範囲の設備」を求める項目が入ったときに別 Issue にする。
