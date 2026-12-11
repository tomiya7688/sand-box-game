# ギミック フェーズ 3b（ブロックの移動 / ピストン）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** JSON だけでピストンを書けるようにする。状態に入ったときの作用 `on_enter`（`push` / `retract`）、ブロック定義の `movable`、ワールドを書き換えずに保存形式を変えない移動 `World.MoveBlocks`、`Tick` の処理順の固定（(Y, Z, X) 昇順）、見た目だけの移動記録 `MotionTracker` と Godot 層の描画、見本のピストン・粘着ピストン・ピストンの頭を足す。

**Architecture:** 作用は `StateEffect`（`PushEffect`、`RetractEffect`）の派生レコードで表し、`BehaviorJson` が `on_enter` を場所つきエラーで読む。実行は 2 段: `EffectPlanner` が、ワールドを書き換えずに「移動の列」と「置く・消す」の計画を作る（複数の作用は、ブロック ID の上書き表の上で順に計画する）。計画が作れなければ失敗。`BehaviorEngine` は遷移の条件が真になったとき、遷移先の `on_enter` の計画を先に作り、失敗ならその遷移を飛ばして次を評価する。成功なら計画を実行する（移動は `World.MoveBlocks`、置く・消すは `World.SetBlock`）。実行した位置は「そのティックに触れた位置」として記録し、同じティックでは進めない。移動の見た目は Core の `MotionTracker`（保存しない）が `(from, to, blockId, startTick, ticks)` を持ち、Godot 層はその間だけ移動先のマスをメッシュから外して滑らせる。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)

**Spec:** `docs/superpowers/specs/2026-12-12-gimmicks-design.md`（3b の範囲は §5、作用と処理順 §6.2、描画 §6.4、見本 §6.5、互換性 §7、テスト §8、エンジン上の確認 §9）。前提の 3a は実装済み（`NeighborDir`、`DirectionMath`、`NotCondition`、`NeighborCondition`、`NeverCondition`、`JsonPath`、`ModCheck`、レバー・ボタンの見本）。

## Global Constraints

- `src/Core` は Godot の名前空間を参照しない。`tools/ModCheck` も Godot に依存しない。
- **チャンク形式は SBCH v3 のまま変えない。** `src/Core/Storage/ChunkSerializer.cs` は変更しない（各タスクの最後に `git diff --stat` で確かめる）。移動は保存済みの欄（ブロック、向き、動きの状態）を付け替えるだけで、移動中の状態は保存しない。移動の途中で保存・終了すると、再読込後は移動後の位置にある。
- 値の範囲（設計書 §6.2）: `limit` は 1〜12 の整数、`ticks` は 1〜20 の整数、`pull` は 0 か 1。`movable` の既定は true。ピストン本体と頭は `"movable": false`。空気は列の終わり。
- 失敗する `push`: 列の長さが `limit` を超える、列に `movable: false` のブロックがある、列の先が未読込チャンクか高さ範囲外。失敗した作用を持つ遷移は「満たされなかった」ものとして飛ばし、次の遷移を評価する。部分的に実行された状態は作らない（ワールドは一切変わらない）。
- 処理順: `Tick` は有効集合の位置を (Y, Z, X) の昇順に並べて処理する。そのティックに動かされたブロックは、同じティックではもう進めない。2 つのピストンが同じブロックを押すときは、先に処理された方が勝つ。条件は従来どおりティック開始時のワールドを見る。既存の扉などの動きは変わらない。
- `World.MoveBlocks` は `SetBlock` と違い、動きの状態を初期化せずブロック ID・向き・動きの状態をまとめて移し、有効集合の位置を付け替える。関わる全チャンク（境界を越えるなら隣のチャンクも）に `MeshDirty` と `SaveDirty` を立てる。
- `MotionTracker`（Core、保存しない）は `(from, to, blockId, startTick, ticks)` を持つ。期限が過ぎたもの、チャンクが解放されたものは捨てる。
- 存在しないブロックを指す `fill` / `clear` は、警告を出して null にする（定義全体は捨てない）。新しいキー（`on_enter`、`movable`）はすべて任意。未知のキーで定義ごと捨てる方針（F-I5）は、`on_enter` の入れ子の中でも変えない。
- ID 形式は変えない（`^[a-z0-9_]+:[a-z0-9_]+$`）。方向: north = -Z、south = +Z、east = +X、west = -X、up = +Y、down = -Y。向き（`Facing`）は北を基準に時計回りに 90 度ずつ。相対方向は `Facing` で回し、向きを持たないブロックでは front = north。
- 識別子は英語、コメントは日本語。各タスクの終わりでコミットする。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`（各ステップに全文を書く）。Godot 層の確認は `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj`（警告 0・エラー 0）と `/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300`。エンジン上の見た目は未実施（NOT RUN）と書く。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も同じコミットへ進める（CLAUDE.md §4）。新しいファイルを足したら `bash tools/license-check/check.sh` が通ること（`src/`、`tests/`、`tools/`、`mods/base/` は [ENGINE] の行で分類済み）。
- Core テストの数: 基準は 730 件（コミット ce79c16）。この計画が足すのは各タスクに列挙したテストだけで、合計 101 件。最終の期待値は 730 + 101 = **831**。Theory は行ごとに 1 件と数える。

## Decisions

- a. 作用の列は何個でもよい。**判断:** 計画は「ブロック ID の上書き表」の上で順に作り、2 つ目以降の作用は 1 つ目の結果を見る（例: `push` で頭を置いた直後の `retract` が頭を消せる）。1 つでも失敗すれば計画全体が失敗。理由: 設計書の「遷移先の `on_enter` が全部成功するかを先に確かめ、部分実行を作らない」を、ワールドを巻き戻す仕組みなしで満たせる。間違っていた場合の費用: 上書き表はブロック ID しか持たないので、将来「状態」を見る作用を足すときは表を広げる。
- b. **判断:** 必須のキーは `push` が `dir`・`limit`・`ticks`、`retract` が `dir`・`ticks`。任意は `fill`、`clear`、`pull`（既定 0）。理由: 設計書の例がすべて書いており、既定値を黙って決めると mod 作者が気づきにくい。間違っていた場合の費用: 既定値を足すのは後方互換な変更で安い。
- c. `push` の意味: `dir`（相対方向は自分の `Facing` で回す）の隣 c1 から、空気に当たるまでのブロックを 1 マス外へ動かす。数えるのは動かすブロックの数。c1 が空気なら動かすものは 0 個で成功し、`fill` があれば c1 に置く。**判断:** 列の端（空気のはずのマス）が未読込・高さ範囲外なら失敗。列の途中で未読込に当たった場合も、そのマスの先は動かせないので失敗。`fill` は c1 に、ピストン自身の `Facing` で置く（`World.SetBlock(pos, id, facing)`。向きを持つ形のブロックだけ保存される）。理由: 頭を本体と同じ向きに置くのが自然で、設計書に反しない。間違っていた場合の費用: 頭の向きを別に指定したくなったら `fill_facing` のようなキーを足す。
- d. `retract` の意味: `dir` の隣 c1 が `clear` のブロックなら消す。**判断:** c1 が `clear` でない・未読込・高さ範囲外・`clear` が null（参照解決で消えた）の場合は何もせず成功（失敗にしない）。`pull` が 1 のときは、c1 を消した場合に限り、その先 c2 のブロックを 1 つ c1 へ動かす。c2 が空気・未読込・`movable: false` なら引かない（頭は消える）。理由: 設計書は `retract` の失敗を定めていない。引き戻しの途中で手前が壊れていても、ピストンが詰まらないほうが mod 作者に扱いやすい。間違っていた場合の費用: 「頭が無いのに縮もうとした」を失敗にしたくなったら `retract` に失敗条件を足す。
- e. **判断:** `on_enter` は「遷移で状態に入ったとき」だけ実行する。ブロックを置いたとき・チャンクを読み込んだときの初期状態では実行しない。理由: 設計書は「状態に入ったとき」と書き、保存済みの伸びた状態を再読込するたびに押し出さないため。間違っていた場合の費用: 初期状態で作用を走らせたい要望が出たら別の仕組みが要る。
- f. **判断:** 失敗した遷移は、毎ティック再評価される（条件が真のままなら毎ティック計画を作り直す）。理由: 設計書どおり「満たされなかったもの」として扱う。間違っていた場合の費用: 詰まったピストン 1 つにつき毎ティック最大 `limit` 個ぶんの読み取りがかかる。
- g. **判断:** 「そのティックに触れた位置」は、`MoveBlocks` の移動元と移動先、`SetBlock` で置いた・消した位置のすべて。触れた位置は同じティックでは処理を飛ばす（`TicksInState` も `InteractPending` も変えない）。動かされる前に処理された位置のブロックは、すでに進んだ状態のまま動かされる。理由: 設計書の「動かされたブロックは、同じティックではもう進めない」を、列がずれて別のブロックが同じ位置に来る場合も含めて決定的にする。間違っていた場合の費用: `fill` で置いたブロックの最初のティックが 1 つ遅れる。
- h. **判断:** `BehaviorEngine` に単調増加のティック数 `TickCount`（保存しない）を持たせ、`MotionTracker` の `startTick` に使う。`Tick` の最初に `TickCount` を 1 増やし、期限切れの記録を捨て、捨てた記録の移動先のチャンクに `MeshDirty` を立てる。理由: 移動の期限を Core で決めてテストするため。`TickScheduler` の `TickCount`（保存される）とは別物で、混ぜない。間違っていた場合の費用: 2 つのカウンタを持つ分かりにくさだけ。
- i. **判断:** Godot 層の滑らせる時間は、記録を初めて見たフレームからの実時間（`ticks / 20` 秒）で数える。理由: ティックの端数は `TickScheduler` が公開していない。間違っていた場合の費用: 描画が遅れたフレームで見た目の移動と記録の期限が数十ミリ秒ずれるだけ。
- j. **判断:** 滑らせるブロックは、色つきの箱（または `shape` のパーツ）を描く `AnimatedBlockNode` で描く。模様（atlas のテクスチャ）は移動中の 1〜20 ティックの間は付かない。アニメーションを持つブロックは、既存の動くブロックのノードを移動先に作り、`Slide` の分だけずらす。理由: 既存のノードを使い回し、メッシュの二重描画を避ける。間違っていた場合の費用: 移動中に一瞬だけ模様が消えて見える。
- k. **判断:** `World.MoveBlocks` は、先に全部を検証してから書き換える（移動元が空気・移動先が埋まっている・未読込・高さ範囲外なら、何も変えずに例外）。呼び出し側は「移動先が空く順」（列の遠い側から）に並べる。理由: 部分的に動いたワールドを作らない。間違っていた場合の費用: 並べ順を間違えた呼び出しが例外になる（静かに壊れるより安い）。
- l. **判断:** 見本は、ピストン（`base:piston`）、粘着ピストン（`base:sticky_piston`、`pull: 1`）、頭（`base:piston_head`、挙動なし・アイテムなし）の 3 ブロック。本体・頭は `movable: false`。理由: 設計書 §6.5 のピストンと頭に、`pull` を実データで確かめる粘着を足す。間違っていた場合の費用: 粘着の定義 3 ファイルの保守。
- m. **判断:** 見本の確認用の台本 `tests/visual/scenarios/piston.json` を足す。実行は画面が要るので未実施（NOT RUN）。理由: CLAUDE.md §7 と §5。
- n. **判断:** `EffectPlanner` は `public`（テストから直接呼ぶ）。`PlannedEdit` 系は `public` の読み取り専用レコード。理由: `InternalsVisibleTo` を足さない。間違っていた場合の費用: 公開面が少し広い。

## Review Focus

1. 失敗した `push` を持つ遷移が飛ばされ、次の遷移が評価され、ワールドが 1 マスも変わらない。Task 6、7。
2. 処理順（(Y, Z, X) 昇順）と「触れた位置は進めない」。動かされる前に処理されたブロックは進んだ状態で動く。2 つのピストンが同じブロックを押すと先の方が勝つ。Task 7。
3. `MoveBlocks` が向き・動きの状態を付け替え、移動元に状態を残さない（保存で孤児にならない）。境界をまたぐとき両方のチャンクに `SaveDirty` / `MeshDirty`。Task 4、10。
4. 保存形式が v3 のまま。移動後の保存・再読込が移動後の位置と状態を持つ。Task 4、10。
5. 既存の扉・レバー・ボタンの動きがソート導入で変わらない。条件はティック開始時のワールドを見る。Task 7（既存テスト全件）。
6. mod JSON だけでピストンが書ける（C# を書かない）。場所つきエラー、`fill` / `clear` の参照解決。Task 2、3、10。
7. Godot 層で、移動先のマスがメッシュから外れ、記録が消えたら再メッシュされる（穴・二重描画がない）。Task 8、9。見た目は NOT RUN。

### Task 1: ブロック定義の `movable`

実装モデル: `haiku`（1 つのキーを足す機械的な変更。brief に値とテストを全部書く）

**Files:**
- Modify: `src/Core/Blocks/BlockDefinition.cs`、`src/Core/Mods/BlockJson.cs`
- Test: `tests/Core.Tests/BlockMovableJsonTests.cs`

**Interfaces:**
- Consumes: 既存の `BlockJson.Parse`、`ModLoader`。
- Produces:
  - `BlockDefinition` の末尾に `bool Movable = true` を足す（`public record BlockDefinition(string Name, bool IsOpaque, Color32 Color, string? Behavior = null, BlockShape? Shape = null, string? Texture = null, bool Movable = true);`）。`base:air` を含む既存の生成箇所は変えない。
  - JSON: ブロックの任意キー `"movable": true|false`。真偽値以外は `movable が真偽値ではありません` で定義ごと捨てる。`Allowed` に `movable` を足す。

- [ ] **Step 1: 失敗するテスト**（`BlockMovableJsonTests`。既存の `ModLoaderTests` と同じ一時 mod の補助で `blocks/x.json` を書いて `ModLoader` で読む）:
  - `Movable_DefaultsToTrue`: `movable` なしのブロック → `BlockRegistry.Get(id).Movable == true`。
  - `Movable_FalseIsParsed`: `"movable": false` → `Movable == false`。
  - `Movable_NonBoolean_WarnsAndDropsBlock`: `"movable": "no"` → 警告が 1 つで `movable` を含み、そのブロックは登録されない。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter BlockMovableJsonTests` → FAIL（`Movable` が未定義でビルドできない）
- [ ] **Step 3: 実装**: 上記 Produces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（733 件 = 730 + 3）
- [ ] **Step 5: コミット**: `git add src/Core/Blocks/BlockDefinition.cs src/Core/Mods/BlockJson.cs tests/Core.Tests/BlockMovableJsonTests.cs && git commit -m "feat(core): add movable flag to block definitions"` → `git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`

### Task 2: 作用の型と `on_enter` の JSON 読込

実装モデル: `haiku`（型、規則、パス、テストの値がすべて決まっている。brief にコードを全部書く）

**Files:**
- Create: `src/Core/Behavior/StateEffect.cs`、`tests/Core.Tests/OnEnterJsonTests.cs`
- Modify: `src/Core/Behavior/BehaviorDefinition.cs`、`src/Core/Behavior/BehaviorJson.cs`

**Interfaces:**
- Consumes: Task 1 は不要。3a の `JsonPath`、`NeighborDir`、`JsonKeys.TryFindUnknown`、`NamespacedId.TryParse`。
- Produces:
  - `public abstract record StateEffect;`、`public sealed record PushEffect(NeighborDir Dir, int Limit, string? Fill, int Ticks) : StateEffect;`、`public sealed record RetractEffect(NeighborDir Dir, string? Clear, int Pull, int Ticks) : StateEffect;`（`Fill` / `Clear` はブロック名の文字列。ID への解決は実行時）。定数 `public static class EffectLimits { public const int MaxPushLimit = 12; public const int MaxTicks = 20; }`。
  - `StateDefinition` に本体のプロパティ `public IReadOnlyList<StateEffect> OnEnter { get; init; } = Array.Empty<StateEffect>();` を足す（位置引数は増やさない。既存の `new StateDefinition(a, s, ts)` はそのまま通る。`with` で `OnEnter` も複製される）。
  - JSON: 状態の任意キー `on_enter`（配列）。要素は `{"push": {...}}` か `{"retract": {...}}` のどちらか 1 つのキーだけ。`push` のキーは `dir`（必須。`NeighborDir` の 10 語）、`limit`（必須。1〜12 の整数）、`fill`（任意。ID 形式）、`ticks`（必須。1〜20 の整数）。`retract` のキーは `dir`（必須）、`clear`（任意。ID 形式）、`pull`（任意。0 か 1。既定 0）、`ticks`（必須）。未知のキーは `Error(その作用のパス, "未知のキーです: x")` で定義ごと捨てる。`StateAllowed` に `on_enter` を足す。
  - 場所（`JsonPath`）: `states.<状態>.on_enter[<i>].push.limit` の形。範囲外の文言は `1〜12 の整数である必要があります`（`limit`）、`1〜20 の整数である必要があります`（`ticks`）、`0 か 1 である必要があります`（`pull`）。

- [ ] **Step 1: 失敗するテスト**（`OnEnterJsonTests`。一時 mod の `behaviors/x.json` を `ModLoader` で読み、`BehaviorRegistry` の定義と、警告の文字列を調べる。状態 `s` に `"on_enter": [...]` を入れた定義を使う）:
  - `Push_ParsesAllFields`（Fact）: `{"push":{"dir":"front","limit":12,"fill":"base:piston_head","ticks":2}}` → `PushEffect(NeighborDir.Front, 12, "base:piston_head", 2)` が 1 つ。
  - `Retract_ParsesAllFields`（Fact）: `{"retract":{"dir":"east","clear":"base:piston_head","pull":1,"ticks":3}}` → `RetractEffect(NeighborDir.East, "base:piston_head", 1, 3)`。
  - `Retract_PullDefaultsToZero`（Fact）: `pull` なし → `Pull == 0`。`clear` なし → `Clear == null`。
  - `OnEnter_Absent_IsEmpty`（Fact）: `on_enter` なしの状態 → `OnEnter.Count == 0`。
  - `OnEnter_Errors_CarryPath`（Theory、11 行。警告は 1 つで、各行の文字列で終わる／含む）:
    1. `push.limit` が 0 → `states.s.on_enter[0].push.limit: 1〜12 の整数である必要があります`（末尾まで完全一致）
    2. `push.limit` が 13 → `states.s.on_enter[0].push.limit`
    3. `push.ticks` が 0 → `states.s.on_enter[0].push.ticks`
    4. `push.ticks` が 21 → `states.s.on_enter[0].push.ticks`
    5. `push.dir` が `"sideways"` → `states.s.on_enter[0].push.dir`
    6. `retract.pull` が 2 → `states.s.on_enter[0].retract.pull`
    7. `push.fill` が `"Bad"` → `states.s.on_enter[0].push.fill`
    8. `push` の中に `"colour": 1` → `states.s.on_enter[0].push: 未知のキーです: colour`
    9. 1 つの要素に `push` と `retract` の両方 → `states.s.on_enter[0]`
    10. `on_enter` が配列でない（`{}`）→ `states.s.on_enter`
    11. `push` に `limit` が無い → `states.s.on_enter[0].push.limit`
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter OnEnterJsonTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Produces のとおり。`ParseState` に `ParseOnEnter(JsonElement, string path, out string error)` を足す。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（748 件 = 733 + 15。既存の `BehaviorDefinitionTests`、`JsonErrorPathTests` の文言は変えない）
- [ ] **Step 5: コミット**: `git add src/Core/Behavior tests/Core.Tests/OnEnterJsonTests.cs && git commit -m "feat(core): parse on_enter push and retract effects"` → 作業ブランチと main へ push

### Task 3: `fill` / `clear` の参照解決

実装モデル: `haiku`（既存の `ResolveBehaviorBlocks` と同じ形の書き換え。brief に規則とテストの値を書く）

**Files:**
- Modify: `src/Core/Mods/ModLoader.cs`
- Test: `tests/Core.Tests/EffectReferenceTests.cs`

**Interfaces:**
- Consumes: Task 2 の `PushEffect`、`RetractEffect`、`StateDefinition.OnEnter`。既存の `ResolveBehaviorBlocks`（ブロックの読込後に実行される）。
- Produces: `fill` / `clear` が `BlockRegistry` に無いブロックを指していたら、警告 `行動定義 {id}: states.{状態}.on_enter[{i}].push.fill が存在しないブロックを指しています: {名前}`（`clear` なら `retract.clear`）を出し、その値を null に置き換える。定義は捨てない（`BehaviorRegistry.Replace`）。`transitions` の書き換えと同じ関数の中で、`OnEnter` も複製して書き換える。

- [ ] **Step 1: 失敗するテスト**（`EffectReferenceTests`。一時 mod で行動定義とブロックを書く）:
  - `MissingFill_WarnsAndBecomesNull`: `fill` が `t:nope` → 警告が 1 つで `states.extending.on_enter[0].push.fill` と `t:nope` を含む。登録された定義の `PushEffect.Fill == null`、`limit`・`ticks`・`dir` は元のまま、定義は残る。
  - `MissingClear_WarnsAndBecomesNull`: `clear` が `t:nope` → 同様に `retract.clear` を含む警告、`Clear == null`、`Pull` は元のまま。
  - `ExistingFillAndClear_NoWarning`: 参照先のブロックが名前順で後ろの mod にあっても警告 0 で、値は変わらない。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter EffectReferenceTests` → FAIL（警告が出ない）
- [ ] **Step 3: 実装**: 上記 Produces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（751 件 = 748 + 3）
- [ ] **Step 5: コミット**: `git add src/Core/Mods/ModLoader.cs tests/Core.Tests/EffectReferenceTests.cs && git commit -m "feat(core): resolve fill and clear block references after blocks load"` → 作業ブランチと main へ push

### Task 4: `World.MoveBlocks`

実装モデル: `sonnet`（ワールドの書き換え。有効集合・向き・動きの状態・ダーティフラグ・チャンク境界・検証の順序という判断が要る。保存の整合に関わる）

**Files:**
- Modify: `src/Core/World/World.cs`
- Test: `tests/Core.Tests/MoveBlocksTests.cs`

**Interfaces:**
- Consumes: 既存の `Chunk`（`Get`/`Set`、`GetFacing`/`SetFacing`/`ClearFacing`、`GetBehaviorState`/`SetBehaviorState`/`ClearBehaviorState`）、`ActiveBehaviorSet`、`BindBehaviors`、`ChunkSerializer`（テストで往復）。
- Produces: `public void MoveBlocks(IReadOnlyList<(WorldPos From, WorldPos To)> moves)`。
  - 検証（書き換えの前に全部。違反は何も変えずに例外）: 各座標の Y が 0〜255（`ArgumentOutOfRangeException`）、両方のチャンクが読込済み（`InvalidOperationException`）。順に模擬して、移動元が空気でないこと、移動先が空いていること（元から空気、またはこの呼び出しの前の移動で空いた）を確かめる（`InvalidOperationException`）。空の列は何もしない（ダーティも立てない）。
  - 実行: 列の順に、1 組ずつ「移動元の ID・向き（あれば）・動きの状態（あれば）を読む → 移動元を空気にし、向き・状態を消し、有効集合から外す → 移動先へ ID・向き・状態をそのまま書く → 動きの定義を持つブロックなら移動先を有効集合へ足す（状態が無ければ初期状態を作る）」。`SetBlock` の `UpdateBehavior`（状態の初期化）は通らない。
  - ダーティ: 移動元・移動先のチャンクに `MeshDirty = true` と `SaveDirty = true`。`SetBlock` にある境界の隣チャンク（辺・角）の `MeshDirty` の立て方を、private の補助メソッド（例: `MarkBoundaryNeighborsDirty(ChunkPos cp, int lx, int lz)`）に取り出して `SetBlock` と共有する（`SetBlock` の挙動は変えない）。移動元・移動先の両方に適用する。

- [ ] **Step 1: 失敗するテスト**（`MoveBlocksTests`。`BlockRegistry` に `test:b`（向きを持つ形）、`test:plain`、動きを持つ `test:mover` を登録し、`BindBehaviors` で結び付けた `World` に、チャンク (0,0) と (1,0) を追加する）:
  1. `MoveBlocks_MovesIdFacingAndState`: 向きと動きの状態（`TicksInState` 7、`ReceivedSignal` 3、`InteractPending` true）を持つブロックを移す → 移動先の ID・`GetFacing`・`GetBehaviorState` が元と同じ（状態は初期化されていない）。
  2. `MoveBlocks_ClearsSourceCompletely`: 移動元が空気、`GetFacing` が null、`GetBehaviorState` が null、`Chunk.BehaviorStates` と `Chunk.Facings` に移動元の添字が残らない。
  3. `MoveBlocks_ReRegistersActiveSet`: 移動元が有効集合から外れ、移動先が入る。
  4. `MoveBlocks_BlockWithoutBehavior_CreatesNoState`: 動きを持たないブロックを移しても、移動先に状態が作られない。有効集合は変わらない。
  5. `MoveBlocks_ColumnFarEndFirst_ShiftsAll`: (5,5,5)〜(7,5,5) の 3 個を、(7→8)、(6→7)、(5→6) の順で渡す → 3 個とも 1 つ東へ。(5,5,5) は空気、各ブロックの向きと状態も一緒に移る。
  6. `MoveBlocks_AcrossChunkBoundary_MarksBothChunksDirty`: (15,5,5) → (16,5,5)。両チャンクの `SaveDirty` と `MeshDirty` が true（事前に両方 false にしておく）。
  7. `MoveBlocks_AtBoundary_MarksSideNeighborMeshDirty`: チャンク (0,0) の端 (0,5,5) から (1,5,5) へ移す → 西隣のチャンク (-1,0) を追加してあれば、その `MeshDirty` が true。
  8. `MoveBlocks_DestinationOccupied_ThrowsAndChangesNothing`: 移動先が埋まっている → `InvalidOperationException`。ブロック、向き、状態、有効集合、ダーティフラグが何も変わらない。
  9. `MoveBlocks_SourceAir_ThrowsAndChangesNothing`: 移動元が空気 → `InvalidOperationException`、何も変わらない。
  10. `MoveBlocks_UnloadedChunk_ThrowsAndChangesNothing`: 移動先が未読込チャンク → `InvalidOperationException`、何も変わらない（2 組目だけが違反でも、1 組目が適用されていない）。
  11. `MoveBlocks_YOutOfRange_Throws`: 移動先の Y が 256 → `ArgumentOutOfRangeException`。
  12. `MoveBlocks_Empty_IsNoOp`: 空の列 → 何も変わらず、ダーティも立たない。
  13. `MoveBlocks_SaveAndReload_KeepsMovedBlockAndState`: 境界をまたいで移した後、両チャンクを `ChunkSerializer` で `Serialize` → `Deserialize` する → 移動先のブロック・向き・状態が往復後も同じで、移動元は空気・向きなし・状態なし。`git diff --stat src/Core/Storage` が空であること（v3 のまま）を Step 4 で確かめる。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter MoveBlocksTests` → FAIL（`MoveBlocks` が未定義）
- [ ] **Step 3: 実装**: 上記 Produces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（764 件 = 751 + 13。`ChunkBoundaryRemeshTests`、`WorldTests` を含む既存テストの期待値は変えない）。`git diff --stat src/Core/Storage` → 出力なし
- [ ] **Step 5: コミット**: `git add src/Core/World/World.cs tests/Core.Tests/MoveBlocksTests.cs && git commit -m "feat(core): add World.MoveBlocks that relocates block, facing and behavior state"` → 作業ブランチと main へ push

### Task 5: `MotionTracker` と滑らせる量

実装モデル: `haiku`（小さな Core クラス。API、期限の数え方、テストの値がすべて決まっている）

**Files:**
- Create: `src/Core/Behavior/MotionTracker.cs`、`tests/Core.Tests/MotionTrackerTests.cs`

**Interfaces:**
- Consumes: `WorldPos`、`ChunkPos`、`Vec3`（`SandBox.Core`。既存）。
- Produces:
  - `public readonly record struct MotionRecord(WorldPos From, WorldPos To, ushort BlockId, long StartTick, int Ticks)` と、メソッド `public Vec3 SlideOffset(double elapsedTicks)`: `t = clamp(elapsedTicks / Ticks, 0, 1)`、戻り値は `(From - To) * (1 - t)`（座標ごとの float）。移動先のマスの中心から見た、見た目の位置のずれ。
  - `public sealed class MotionTracker`: `IReadOnlyList<MotionRecord> Records`、`int Version`（記録が増減するたびに 1 増える）、`void Add(MotionRecord r)`（`Ticks` が 1〜20 でなければ `ArgumentOutOfRangeException`）、`IReadOnlyList<MotionRecord> Prune(long currentTick)`（`currentTick >= StartTick + Ticks` の記録を捨て、捨てたものを返す）、`int RemoveChunk(ChunkPos chunk)`（`From` か `To` がそのチャンクの記録を捨て、数を返す）、`bool TryFindTo(WorldPos to, out MotionRecord record)`（移動先が一致する記録のうち最後に足されたもの）。

- [ ] **Step 1: 失敗するテスト**（`MotionTrackerTests`）:
  1. `Add_StoresRecord`: 足した記録が `Records` に入る。
  2. `Prune_RemovesExpiredAndReturnsThem`: `StartTick` 10、`Ticks` 2 → `Prune(11)` では残り、`Prune(12)` で捨てられ、戻り値にその記録が入る。
  3. `Prune_NothingExpired_DoesNotChangeVersion`: 捨てるものが無ければ `Version` が変わらない。
  4. `RemoveChunk_DropsRecordsTouchingChunk`: `From` がチャンク A、`To` がチャンク B の記録は、A でも B でも捨てられる。どちらにも関係ない記録は残る。戻り値は捨てた数。
  5. `Add_InvalidTicks_Throws`（Theory、2 行）: `Ticks` が 0、21 → `ArgumentOutOfRangeException`。
  6. `Version_IncreasesOnEveryChange`: `Add`、`Prune`（捨てたとき）、`RemoveChunk`（捨てたとき）のたびに増える。
  7. `TryFindTo_FindsByDestination`: 移動先で引ける。同じ移動先が 2 つあれば後に足した方。無ければ false。
  8. `SlideOffset_AtStart_IsFromMinusTo`: `elapsedTicks` 0 → `(From - To)`。
  9. `SlideOffset_AtHalf_IsHalf`: `Ticks` 2、`elapsedTicks` 1 → 半分。
  10. `SlideOffset_PastEnd_IsZero`: `elapsedTicks` が `Ticks` 以上 → (0,0,0)。負の値は 0 と同じ扱い（開始時のずれ）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter MotionTrackerTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Produces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（775 件 = 764 + 11。Theory の 2 行を含む。`SlideOffset` は 8〜10 の 3 件）
- [ ] **Step 5: コミット**: `git add src/Core/Behavior/MotionTracker.cs tests/Core.Tests/MotionTrackerTests.cs && git commit -m "feat(core): add MotionTracker for visual-only block motion records"` → 作業ブランチと main へ push

### Task 6: `EffectPlanner`（作用の計画）

実装モデル: `sonnet`（push / retract の意味、失敗条件、複数の作用の順次計画、チャンク境界と高さの扱いという判断が要る）

**Files:**
- Create: `src/Core/Behavior/EffectPlanner.cs`、`tests/Core.Tests/EffectPlannerTests.cs`

**Interfaces:**
- Consumes: Task 1 の `BlockDefinition.Movable`、Task 2 の `PushEffect`、`RetractEffect`、3a の `DirectionMath.Resolve`/`Offset`、`World`（`GetBlock`、`GetChunk`、`GetFacing`、`Registry`）。
- Produces（すべて `public`。Decisions n）:
  - `public sealed record PlannedMove(WorldPos From, WorldPos To, ushort BlockId, int Ticks);`
  - `public abstract record PlannedEdit;`、`public sealed record MoveEdit(IReadOnlyList<PlannedMove> Moves) : PlannedEdit;`（列の遠い側から先に並べる）、`public sealed record PlaceEdit(WorldPos Pos, ushort BlockId, Facing Facing) : PlannedEdit;`（`BlockId` 0 は消す）
  - `public sealed class EffectPlanner { public EffectPlanner(World world); public IReadOnlyList<PlannedEdit>? TryPlan(WorldPos origin, IReadOnlyList<StateEffect> effects); }` — 失敗なら null。成功なら（空でもよい）編集の列。**ワールドを一切書き換えない。**
  - 規則（Decisions a、c、d）: 向きは `world.GetFacing(origin) ?? Facing.North`、`dir` は `DirectionMath.Resolve(dir, facing)`。読み取りは「ブロック ID の上書き表」を先に見て、無ければ `world.GetBlock`。マスが「読み込める」とは Y が 0〜255 でチャンクが読込済み。`push`: c1 から空気（上書き表の値が 0）に当たるまで数える。途中で読み込めないマスに当たる・`Movable == false`・数が `limit` を超える・空気のマスが読み込めない場合は失敗。成功なら列の遠い側から 1 マスずつずらす `MoveEdit` を作り（`Ticks` は作用の `ticks`）、上書き表を更新し、`Fill` が null でなく `Registry.TryIdOf` で引けるなら c1 へ `PlaceEdit`（向きは piston の向き）。動かすものが 0 個なら `MoveEdit` は作らない。`retract`: c1 が読み込めて `Clear` の ID と一致するときだけ、c1 を消す `PlaceEdit(c1, 0, North)`。`Pull == 1` なら、さらに c2 が読み込めて空気でなく `Movable` なら c2 → c1 の `MoveEdit` を足す。それ以外は何もせず成功。

- [ ] **Step 1: 失敗するテスト**（`EffectPlannerTests`。`BlockRegistry` に `test:stone`、`test:wall`（`Movable = false`）、`test:head`（向きを持つ形）を登録し、チャンク (0,0)・(1,0) を読込済みの `World` を作る。ピストンは (5,5,5) に `test:wall` を `Facing.East` で置く。`push` の `dir` は `Front`）:
  1. `Push_OneBlock_MovesAndPlacesFill`: (6,5,5) に石 → `MoveEdit` が `(6→7)`、`BlockId` と `Ticks`（作用の値）を持ち、`PlaceEdit(6,5,5, head)` が続く。
  2. `Push_ExactlyLimitBlocks_Succeeds`: `limit` 3、石 3 個 → 成功。`MoveEdit` の並びは (8→9)、(7→8)、(6→7)。
  3. `Push_LimitPlusOne_Fails`: `limit` 3、石 4 個 → null。
  4. `Push_ContainsImmovable_Fails`: 列の途中に `test:wall` → null。
  5. `Push_EmptyColumn_OnlyPlacesFill`: c1 が空気 → `MoveEdit` なし、`PlaceEdit` が 1 つ。
  6. `Push_EmptyColumn_NullFill_IsEmptySuccess`: 空気で `Fill == null` → 空の列（null ではない）。
  7. `Push_NullOrUnknownFill_MovesButPlacesNothing`: 石 1 個で `Fill == null` → `MoveEdit` だけ。`Fill` が登録されていない名前でも同じ（置かずに成功）。
  8. `Push_EndCellOutOfHeight_Fails`: 上向き（`Up`）で、ピストンが y=255、c1 が範囲外 → null。ピストンが y=254 で c1 (y=255) に石 → 端のマスが範囲外 → null。
  9. `Push_EndCellInUnloadedChunk_Fails`: チャンク (1,0) を読み込まず、(15,5,5) に石 → null。
  10. `Push_AcrossChunkBoundary_Succeeds`: ピストン (13,5,5)、石 (14,5,5)、(15,5,5)、チャンク (1,0) 読込済み → (15→16)、(14→15)。
  11. `Push_RelativeDir_UsesFacing`: ピストン `Facing.South` の `front`（south = +Z）で、(5,5,6) の石が (5,5,7) へ。`Facing.North` の `right`（east）で (6,5,5) の石が (7,5,5) へ。
  12. `Push_FillInheritsPistonFacing`: 頭の `PlaceEdit.Facing` がピストンの `Facing`。
  13. `TryPlan_NeverMutatesWorld`: 成功した計画と失敗した計画のどちらでも、計画の前後で対象マスのブロック・向き・状態・ダーティフラグが同じ。
  14. `Retract_ClearsMatchingBlock`: c1 が頭 → `PlaceEdit(c1, 0, North)` が 1 つ。
  15. `Retract_NeighborNotClear_IsEmptySuccess`: c1 が石 → 空の列。c1 が空気でも同じ。
  16. `Retract_PullOne_MovesBlockBeyond`: c1 が頭、c2 が石、`Pull` 1 → 消す `PlaceEdit` の後に `MoveEdit`（c2 → c1）。
  17. `Retract_PullOne_BeyondImmovable_ClearsOnly`: c2 が `test:wall` → 消すだけ。
  18. `Retract_PullOne_BeyondAirOrUnloaded_ClearsOnly`: c2 が空気、または未読込チャンク → 消すだけ。
  19. `Retract_PullZero_DoesNotPull`: `Pull` 0 で c2 が石 → 消すだけ。
  20. `Retract_NullClear_IsEmptySuccess`: `Clear == null` → 空の列。
  21. `MultipleEffects_PlannedSequentially`: `[push（頭を置く）, retract（頭を消す）]` を 1 つの列で渡す → 成功し、`PlaceEdit` が 2 つ（置く、消す）。2 つ目の `retract` は 1 つ目の結果（c1 が頭）を見ている。
  22. `MultipleEffects_SecondFails_WholePlanFails`: `[push 成功, push 失敗]` → 全体で null。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter EffectPlannerTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Produces のとおり。上書き表は `Dictionary<WorldPos, ushort>`。読み込めるかの判定は private の 1 メソッドにまとめる。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（797 件 = 775 + 22）。`EffectPlannerTests` の実際の件数が 22 であることを `dotnet test tests/Core.Tests --filter EffectPlannerTests` の合計で確かめる（違えば、このタスクの件数と最終の期待値を直してから先へ進む）
- [ ] **Step 5: コミット**: `git add src/Core/Behavior/EffectPlanner.cs tests/Core.Tests/EffectPlannerTests.cs && git commit -m "feat(core): plan push and retract effects without mutating the world"` → 作業ブランチと main へ push

### Task 7: `BehaviorEngine` への統合（処理順・作用の実行・失敗した遷移の読み飛ばし）

実装モデル: `sonnet`（処理順、触れた位置の扱い、失敗した遷移、記録の期限、既存の動きを壊さないという判断が要る）

**Files:**
- Create: `src/Core/Behavior/WorldPosOrder.cs`、`tests/Core.Tests/TickOrderTests.cs`、`tests/Core.Tests/PistonEngineTests.cs`
- Modify: `src/Core/Behavior/BehaviorEngine.cs`

**Interfaces:**
- Consumes: Task 2 の `StateDefinition.OnEnter`、Task 4 の `World.MoveBlocks`、Task 5 の `MotionTracker`、Task 6 の `EffectPlanner`、既存の `World.SetBlock`。
- Produces:
  - `public sealed class WorldPosOrder : IComparer<WorldPos> { public static readonly WorldPosOrder Instance = new(); public int Compare(WorldPos a, WorldPos b); }` — Y、Z、X の昇順（負の座標も数値順）。
  - `BehaviorEngine`: `public MotionTracker Motions { get; }`（エンジンが所有）、`public long TickCount { get; }`（`Tick` の最初に 1 増やす。保存しない。Decisions h）。コンストラクタの引数は変えない。
  - `Tick` の変更: (1) `TickCount++`、`Motions.Prune(TickCount)` が返した記録の `To` と `From` のチャンク（読込済みなら）へ `MeshDirty = true`。(2) 位置の写しを `WorldPosOrder.Instance` で並べ替える。(3) 受信信号と隣の情報を集める処理は今のまま（ティック開始時の値）。(4) 位置ごとに、「触れた位置」の集合（`HashSet<WorldPos>`）に入っていれば飛ばす。(5) `Step` は、遷移の条件が真になったとき、遷移先の `OnEnter` が空でなければ `EffectPlanner.TryPlan` を呼び、null ならその遷移を飛ばして次の遷移を評価する。成功なら計画を実行する: `MoveEdit` は `World.MoveBlocks` を呼び、各 `PlannedMove` について `Motions.Add(new MotionRecord(From, To, BlockId, TickCount, Ticks))` を行い、`From` と `To` を触れた位置に足す。`PlaceEdit` は `World.SetBlock(pos, id, facing)`（`BlockId` 0 は消す）を呼び、その位置を触れた位置に足す。(6) 受信信号の辞書は `TryGetValue` で引き、無ければ 0 とする。
  - コンストラクタの検証（`Validate`）に、作用の範囲（`Limit` 1〜12、`Ticks` 1〜20、`Pull` 0〜1。`PushEffect.Limit`、`Ticks`、`RetractEffect.Pull`、`Ticks`）を足す。違反は `ArgumentException`（`ArgumentOutOfRangeException` でも可）。直接組み立てた定義を受け付けるため。
  - 作用の実行は遷移したとき（`on_enter`）だけ（Decisions e）。

- [ ] **Step 1: 失敗するテスト**（`BehaviorEngineTests.Rig` と同じ形の補助を持つ。コードで定義を組む。ピストン用: `idle`（遷移 `signal_at_least 1 → extending`）、`extending`（`OnEnter = [PushEffect(Front, 12, "test:head", 2)]`、遷移 `timer 2 → extended`）、`extended`（遷移 `not signal_at_least 1 → retracting`）、`retracting`（`OnEnter = [RetractEffect(Front, "test:head", 0, 2)]`、遷移 `timer 2 → idle`）。本体と頭は `Movable = false`、石は `Movable = true`。信号源は 3a の `src` と同じ形）:
  - `TickOrderTests`:
    1. `WorldPosOrder_SortsByYThenZThenX`: 座標 `(X,Y,Z)` で `(5,1,0)`、`(0,0,9)`、`(3,0,2)`、`(1,0,2)`、`(0,1,0)` を並べ替えると `(1,0,2)`、`(3,0,2)`、`(0,0,9)`、`(0,1,0)`、`(5,1,0)` の順（Y が最優先、次に Z、最後に X）。
    2. `WorldPosOrder_NegativeCoordinates`: `(-1,0,0)` が `(0,0,0)` より前、`(0,0,-1)` が `(0,0,0)` より前。
  - `PistonEngineTests`:
    3. `Push_MovesBlocksAndPlacesHeadInSameTick`: 信号源に隣接するピストン（`Facing.East`）の前に石。1 ティック目で信号源が、2 ティック目でピストンが `extending` に入り、その 2 ティック目に石が 1 マス東へ移り、頭が置かれている。
    4. `PushFailure_SkipsTransitionAndEvaluatesNext`: `idle` に `signal_at_least 1 → extending` と、その次の遷移 `signal_at_least 1 → blocked` を置く。列に `Movable = false` を置いて `push` を失敗させる → `blocked` に入る。
    5. `PushFailure_LeavesWorldUnchanged`: 失敗したとき、列のブロック・頭になるマス・有効集合・ダーティフラグが変わらない。
    6. `PushFailure_WithoutAlternative_RetriesNextTick`: 次の遷移が無い定義で、失敗中は `idle` のまま。障害物を取り除いた次のティックに `extending` に入り、押し出す。
    7. `Retract_RemovesHead`: `extended` から信号が消えて `retracting` に入るティックに、頭が消える。
    8. `StickyRetract_PullsBlock`: `Pull = 1` の定義で、頭の先の石が頭の位置へ引き戻される。
    9. `FullCycle_WithTimers`: 押し出し → `extended`（`extending` に入ってから 2 ティック後）→ 信号を消す → `retracting` → `idle`（2 ティック後）の各ティックの状態名を確かめる。
    10. `MovedBlock_DoesNotAdvanceInSameTick`: 常に真の遷移（`signal_at_least 0 → b`）を持つブロック X を、ピストンより後に処理される位置に置いて押す → そのティックには X は `a` のまま（`TicksInState` も変わらない）。次のティックに、移動先で `b` になる。
    11. `BlockProcessedBeforeMove_KeepsItsAdvance`: X がピストンより前に処理される位置（Z がより小さい）にあるとき、X はそのティックに `b` へ進んだ後で動かされる。移動先の状態が `b`。
    12. `TwoPistons_LowerYWins`: 同じブロック B を、下のピストン（Y が小さい）が上へ、横のピストンが北へ押す設定。B は上へ動き、横のピストンは空の列に頭を置く。
    13. `TwoPistons_SameYLowerZWins`: Y が同じで Z が違う 2 つが同じ B を押す。Z が小さい方が勝つ。
    14. `Push_RecordsMotion`: `Motions.Records` に `(From, To, BlockId, StartTick = TickCount, Ticks = 2)` が入る。
    15. `Motion_ExpiresAndRemeshes`: 記録の期限（`Ticks` 2）を過ぎたティックで `Motions.Records` が空になり、移動先のチャンクの `MeshDirty` が true になる（事前に false にしておく）。
    16. `Fill_WithBehavior_DoesNotAdvanceSameTick`: 動きを持つ `fill` のブロックは、置かれたティックには進まない。
    17. `Neighbor_SeesStartOfTickWorld`: `neighbor` 条件で「前のマスが石」を見るブロックが、同じティックにピストンが石を押し出しても、そのティックには反応しない（次のティックに反応する）。
    18. `PendingInteract_SurvivesMove`: `InteractPending` を立てたブロックが、そのティックに動かされると、移動先で `InteractPending` が残り、次のティックの `player_interact` で使われる。
    19. `AcrossChunkBoundary_ContinuesAtNewPosition`: 境界をまたいで動かされたタイマー持ちのブロックが、移動先で `TicksInState` を続け、期限で遷移する。有効集合は新しい位置にある。
    20. `Constructor_RejectsOutOfRangeEffects`: `Limit` 0、13、`Ticks` 0、21、`Pull` 2 の定義を渡すと、それぞれ例外（1 つのテストの中で 5 回検査する）。
  - 既存のテスト（`BehaviorEngineTests`、`NeighborConditionTests`、`GimmickSamplesTests`、`TickSchedulerTests`）は期待値を変えずに通すこと。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter "TickOrderTests|PistonEngineTests"` → FAIL
- [ ] **Step 3: 実装**: 上記 Produces のとおり。`Step` から世界を書き換えるので、`Tick` の中で「触れた位置」の集合を作って `Step` に渡す。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（817 件 = 797 + 20。既存の扉・レバー・ボタン・`neighbor` のテストを含む）。落ちた既存テストは、期待値を変えずに実装側を直す
- [ ] **Step 5: コミット**: `git add src/Core/Behavior tests/Core.Tests/TickOrderTests.cs tests/Core.Tests/PistonEngineTests.cs && git commit -m "feat(core): run on_enter effects in fixed tick order and skip failed transitions"` → 作業ブランチと main へ push

### Task 8: `ChunkMesher` の「隠すマス」

実装モデル: `haiku`（既存のメッシャーに 1 つの引数を足し、読み取りを 1 つの補助に通す。brief に規則とテストを書く）

**Files:**
- Modify: `src/Core/Rendering/ChunkMesher.cs`
- Test: `tests/Core.Tests/ChunkMesherHiddenTests.cs`

**Interfaces:**
- Consumes: 既存の `ChunkMesher.Build(world, pos, registry, animatedBlockIds)`、`MeshData`。
- Produces: `public MeshData Build(World world, ChunkPos pos, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds, IReadOnlySet<WorldPos> hiddenCells)`。4 引数の `Build` は空の集合を渡してこれを呼ぶ。`hiddenCells` のマスは、面を出さず、隣の面の判定（隣が覆うか）と AO の読み取りでも空気として扱う（`world.GetBlock` の呼び出しを、隠すマスなら 0 を返す private の補助に通す）。`ShapeResolver` の接続の判定は変えない。

- [ ] **Step 1: 失敗するテスト**（`ChunkMesherHiddenTests`。既存の `ChunkMesherTests` と同じ補助で、石（不透明）と、形のあるブロック（塀や階段と同じ形の定義）を登録する）:
  1. `HiddenBlock_EmitsNoFaces`: 石 1 個を隠すと、メッシュの頂点数が石なしの場合と同じ（0 個）。
  2. `HiddenBlock_ExposesNeighborFace`: 石 2 個が隣り合い、片方を隠す → 隠さなかった石の、隠したマスに向く面が出る（隠さないときは出ない）。
  3. `EmptyHiddenSet_SameAsFourArgBuild`: 空の集合は 4 引数の `Build` と頂点数・頂点列が同じ。
  4. `HiddenShapedBlock_EmitsNothing`: 形のあるブロックを隠すと、そのブロックの面が出ない。
  5. `HiddenCellInNeighborChunk_ExposesBoundaryFace`: 隣のチャンクにある石を隠すと、このチャンクの境界の石の面（隣のチャンクに向く面）が出る。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ChunkMesherHiddenTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Produces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（822 件 = 817 + 5。`ChunkMesher*Tests`、`AmbientOcclusionTests` の期待値は変えない）
- [ ] **Step 5: コミット**: `git add src/Core/Rendering/ChunkMesher.cs tests/Core.Tests/ChunkMesherHiddenTests.cs && git commit -m "feat(core): let the chunk mesher treat hidden cells as air"` → 作業ブランチと main へ push

### Task 9: Godot 層（移動の描画）

実装モデル: `sonnet`（`Main` の毎フレームの順序、メッシュの再構築、ノードの寿命、`AnimatedBlockNode` の拡張という複数ファイルの統合）

**Files:**
- Modify: `src/Godot/Main.cs`、`src/Godot/ChunkNode.cs`、`src/Godot/AnimatedBlockNode.cs`
- Test: なし（Godot 層は Core のテストで確かめられない。移動記録の期限・捨て方・滑らせる量は Task 5、7、メッシュの隠しは Task 8 のテストで確かめ済み。ここは `dotnet build` とヘッドレス起動だけ。見た目は NOT RUN）

**Interfaces:**
- Consumes: Task 5 の `MotionTracker`（`Records`、`Version`、`RemoveChunk`、`TryFindTo`）と `MotionRecord.SlideOffset`、Task 7 の `BehaviorEngine.Motions`、Task 8 の `ChunkMesher.Build(..., hiddenCells)`、既存の `_animatedBlockIds`、`SyncAnimatedBlocks`、`ShapeResolver.StaticParts`。
- Produces:
  - `ChunkNode.Rebuild(World, ChunkPos, BlockRegistry, IReadOnlySet<ushort> animatedBlockIds, IReadOnlySet<WorldPos> hiddenCells)`。
  - `AnimatedBlockNode` に `public Vector3 Slide { get; set; }`（既定 0）。`Rest` と `Apply` の結果の `origin` に `Slide` を足す。
  - `Main`: (1) `_Process` の最初のほうで（メッシュの再構築の前に）、`_engine.Motions.Version` が前回と違えば、`_hiddenCells`（`BlockId` が `_animatedBlockIds` に入っていない記録の `To`）を作り直し、増えた・消えた記録の `From` と `To` のチャンクの `MeshDirty` を立てる。(2) `ChunkNode.Rebuild` に `_hiddenCells` を渡す。(3) `SyncAnimatedBlocks` の後に、各記録について、記録を初めて見た時刻（`Time.GetTicksMsec()`）から `elapsedTicks = 秒 * BehaviorEngine.TicksPerSecond` を求め、`SlideOffset` を `Slide` に反映する。アニメーションを持つブロック（`_animatedBlockIds` に入る）は `_animatedNodes[To]` の `Slide` を更新し、それ以外は記録ごとの一時的な `AnimatedBlockNode`（`Setup` のみ、`Play` しない。`_motionNodes`）を作って `Slide` を更新する。期限が過ぎた・消えた記録の一時ノードは解放する。記録が消えたアニメーションのノードの `Slide` は 0 に戻す。(4) `_manager.OnUnloading` で `_engine.Motions.RemoveChunk(chunk.Pos)` を呼び、そのチャンクに関わる一時ノードを解放する。
- 変えないもの: ワールドを書き換える経路。保存。`Core` への参照のみで Godot の型を `Core` に持ち込まない。

- [ ] **Step 1: 失敗するテストの代わりに**: Core の既存テスト全件が通る状態から始める（`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 822 件 PASS）。Godot 層に自動テストが無いことを理由に、この層に判断の入る計算（滑らせる量、期限、隠すマスの扱い）を書かない（Core にあるものを呼ぶだけにする）。
- [ ] **Step 2: 実装**: 上記 Produces のとおり。
- [ ] **Step 3: ビルドと起動を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 警告 0・エラー 0。`/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラーなし、警告なし
- [ ] **Step 4: Core が通ることを確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（822 件のまま）
- [ ] **Step 5: コミット**: `git add src/Godot && git commit -m "feat(godot): hide moving cells and slide moved blocks while motion records live"` → 作業ブランチと main へ push

手動確認（**NOT RUN**。実行環境に画面が無い）: ピストンの押し出し・引き戻しでブロックが滑らかに動いて見えること。移動中にメッシュの穴・二重描画が出ないこと。チャンク境界をまたぐ押し出しの見た目。アニメーションを持つブロック（扉など）を押したとき、ノードの原点が同じ時間で移ること。

### Task 10: 見本（ピストン・粘着ピストン・頭）と統合テスト・確認用の台本

実装モデル: `sonnet`（JSON の作成と、実データを通したタイミング・保存の検証。長さの限界、粘着、再読込という判断がある）

**Files:**
- Create（`mods/base/`）: `behaviors/piston.json`、`behaviors/sticky_piston.json`、`blocks/piston.json`、`blocks/sticky_piston.json`、`blocks/piston_head.json`、`items/piston_item.json`、`items/sticky_piston_item.json`
- Create: `tests/Core.Tests/PistonSamplesTests.cs`、`tests/visual/scenarios/piston.json`
- Modify: なし（`GimmickSamplesTests` などの既存テストは変えない）

**Interfaces:**
- Consumes: Task 1〜9 のすべて、`ModLoader`、`World.BindBehaviors`、`BehaviorEngine`、`ChunkSerializer`、`ModCheckRunner`。
- Produces: 実データのみ。

| ID | 内容 |
|---|---|
| `base:piston`（behavior も同名） | shape: group `piston`、`facing: true`、center `[0,0,0]-[1,1,1]`、腕なし。`opaque: false`、color `[130,110,80]`、`movable: false`。状態: `idle`（遷移 `signal_at_least 1 → extending`）、`extending`（`on_enter`: `push` の `dir` `front`、`limit` 12、`fill` `base:piston_head`、`ticks` 2。遷移 `timer 2 → extended`）、`extended`（遷移 `not signal_at_least 1 → retracting`）、`retracting`（`on_enter`: `retract` の `dir` `front`、`clear` `base:piston_head`、`pull` 0、`ticks` 2。遷移 `timer 2 → idle`）。initial `idle`。 |
| `base:sticky_piston`（behavior も同名） | `base:piston` と同じ shape と状態。ブロックの color は `[110,140,90]`。`retracting` の `pull` だけ 1。 |
| `base:piston_head` | shape: group `piston_head`、`facing: true`、center `[0,0,0]-[1,1,0.25]`（北向き基準。front = north 側の板）、腕なし。`opaque: false`、color `[170,150,110]`、`movable: false`。behavior なし。アイテムなし。 |
| items | `base:piston_item`（`places_block` が `base:piston`）、`base:sticky_piston_item`（`base:sticky_piston`）。 |

- [ ] **Step 1: 失敗するテスト**（`PistonSamplesTests`。実 `mods/` を `ModLoaderRealDataTests` と同じ方法で探して読み、チャンク (0,0) と (1,0) を持つ `World` に `BindBehaviors` で結び付け、`BehaviorEngine` を組み立てる。ピストン (5,5,5)、レバー `base:lever` (5,5,6)（隣接。`Interact` で信号 15）。`base:stone` が押される側。状態は `Chunk.GetBehaviorState` または `BehaviorEngine.CurrentStateName` で読む。ティックの数え方: レバーは `Interact` の次のティックに `on`、ピストンはその次のティック（2 ティック目）に `extending`、`extending` に入った 2 ティック後（4 ティック目）に `extended`）:
  1. `RealMods_PistonSamplesLoadWithoutWarnings`: 警告 0。`base:piston`、`base:sticky_piston`、`base:piston_head` が登録され、前 2 つの行動定義が登録され、アイテム 2 つが登録されている。ピストン 2 つと頭が `Movable == false`、`base:stone` が `Movable == true`。`extending` の `PushEffect.Fill == "base:piston_head"`、`retracting` の `RetractEffect.Clear == "base:piston_head"`、粘着の `Pull == 1`（普通は 0）。
  2. `Piston_PushesStoneWhenLeverOn`: ピストン `Facing.East`、石 (6,5,5)。レバーを `Interact` → 2 ティック目にピストンが `extending`、石が (7,5,5)、頭 (`base:piston_head`) が (6,5,5)。4 ティック目に `extended`。
  3. `Piston_RetractsWhenLeverOff`: 上の続きでレバーを戻す（`Interact`）→ レバーが `off` になった次のティックにピストンが `retracting` に入り頭が消える（(6,5,5) が空気）。2 ティック後に `idle`。石は (7,5,5) のまま（普通のピストンは引かない）。
  4. `Piston_PushesTwelveStones_Succeeds`: 石 12 個（x=6..17、チャンク境界をまたぐ）→ 全部が 1 つ東へ動き、頭が (6,5,5)。
  5. `Piston_ThirteenStones_StaysIdleAndWorldUnchanged`: 石 13 個 → 信号が来てもピストンは `idle` のまま、石の位置は変わらず、頭は置かれない。
  6. `StickyPiston_PullsBlockBack`: 粘着ピストンと、(6,5,5) の石を押し出した後（石 (7,5,5)、頭 (6,5,5)）にレバーを戻す → 頭が消え、石が (6,5,5) へ戻る。
  7. `Piston_FacingNorth_PushesNorth`: ピストン `Facing.North`（front = -Z）→ (5,5,4) の石が (5,5,3) へ。レバーは (6,5,5) など隣接する別の位置に置く。
  8. `Piston_SaveAndReload_KeepsExtendedStateAndHead`: `extended` まで進めたチャンク 2 つを `ChunkSerializer` で往復して新しい `World` に入れる → ピストンが `extended`、頭が (6,5,5)、石が (7,5,5)、ピストンの向きが `East`。保存形式の版は変わらない（`git diff --stat src/Core/Storage` が空）。
  9. `ModCheck_RealMods_ReturnsZero`: `ModCheckRunner.Run(new[] { 実 mods のパス }, new StringWriter())` が 0。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter PistonSamplesTests` → FAIL（`base:piston` が未登録）
- [ ] **Step 3: 実装**: 上の表のとおり JSON を作る。テストで落ちたら、タイミングの数え方（遷移したティックの `TicksInState` は 0、次のティックから 1 ずつ増え、`timer N` は N ティック目に遷移する）を確かめて JSON を直す。テストの期待値は変えない。確認用の台本 `tests/visual/scenarios/piston.json` も作る: `setup` はプレイヤー `[8.5, 10.0, 11.5]`、yaw 0、pitch -10、ブロックは `base:piston` `[8,9,8]` facing north、`base:stone` `[8,9,7]`、`base:lever` `[8,9,9]`。手順は `snap` の `01-start`（`block_at` 石 `[8,9,7]`、`state_at` ピストン `idle`）→ `click right` → `snap` の `02-extended`（`within_seconds` 3。`state_at` ピストン `extended`、`block_at` 石 `[8,9,6]`、`block_at` 頭 `[8,9,7]` が `base:piston_head`）→ `click right` → `snap` の `03-retracted`（`within_seconds` 3。`state_at` ピストン `idle`、`block_at` `[8,9,7]` が `base:air`）。形式は `tests/visual/scenarios/door.json` と同じ。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（831 件 = 822 + 9）。`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- mods; echo $?` → `0`。`bash tools/license-check/check.sh` → 通る。`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 警告 0・エラー 0。`/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラーなし、警告なし。`git diff --stat ce79c16 -- src/Core/Storage` → 出力なし
- [ ] **Step 5: コミット**: `git add mods/base tests/Core.Tests/PistonSamplesTests.cs tests/visual/scenarios/piston.json && git commit -m "feat(mods): add piston, sticky piston and piston head samples"` → 作業ブランチと main へ push

手動確認（**NOT RUN**。実行環境に画面が無い。完了報告ではこの状態のまま挙げる）: `tests/visual/scenarios/piston.json` の実行（`tools/visual-check/run.sh`）。ピストンの押し出し・引き戻しの滑らかさ。移動中のメッシュの穴・二重描画の有無。チャンク境界をまたぐ押し出しの見た目。頭が瞬時に現れる見た目（頭は滑らない。Decisions j の範囲外）。レバーとピストンの隣接配置の操作感。

## 範囲外（この計画に含めない）

- 動くブロックがプレイヤーを押す・持ち上げること（設計書 §10）。信号の減衰と配線。mod の C# 拡張。
- 移動中の状態の保存（保存形式 v4）。移動中に保存・終了すると、見た目の移動だけが失われる。
- ブロックの設置・破壊など `push` / `retract` 以外の作用。ピストンでピストンを動かすこと（本体と頭は `movable: false`）。
- `fill` の頭を滑らせて出す描画。

## Self-Review（作成者による確認）

- **設計書 3b の網羅**: §6.2 の `push` / `retract`、`limit`・`ticks`・`pull` の範囲、失敗条件、失敗した遷移の読み飛ばし、`movable`、`World.MoveBlocks`、処理順の固定と「動かされたブロックは進めない」、`MotionTracker` → Task 1〜7。§6.4 の描画（メッシュから外して滑らせる、アニメーションを持つブロックのノードを移す）→ Task 8、9。§6.5 のピストンと頭の見本、`fill` / `clear` の参照解決 → Task 3、10。§7 の v3 のまま、互換 → Global Constraints と Task 4、10 のテスト。§8 の 3b のテスト項目（1 個・`limit` ちょうど・超過・`movable: false`・高さ範囲外・未読込・境界越え、失敗時にワールド不変、状態と向きが一緒に移る、有効集合、両チャンクのダーティ、`retract`、先に処理された方が勝つ、保存・再読込、`MotionTracker` の期限と解放）→ Task 4〜7、10。§9 の NOT RUN 項目 → Task 9、10。
- **型の整合**: `StateEffect`、`PushEffect`、`RetractEffect`、`StateDefinition.OnEnter` は Task 2 で定義し、Task 3（解決）、Task 6（計画）、Task 7（検証と実行）、Task 10（実データ）が同じ名前で使う。`PlannedMove`、`MoveEdit`、`PlaceEdit` は Task 6 で定義し Task 7 が実行する。`MotionRecord`、`MotionTracker` は Task 5 で定義し、Task 7（足す・捨てる）、Task 9（読む）が使う。`ChunkMesher.Build(..., hiddenCells)` は Task 8 で定義し Task 9 が呼ぶ。`WorldPosOrder` は Task 7。
- **順序の依存**: Task 2 は独立（Task 1 に依存しない）。Task 3 は Task 2。Task 4、5、8 は他に依存しない。Task 6 は Task 1、2。Task 7 は Task 2、4、5、6。Task 9 は Task 5、7、8。Task 10 は全部。
- **テスト件数**: 3 + 15 + 3 + 13 + 11 + 22 + 20 + 5 + 0 + 9 = 101 件。730 + 101 = 831。Task 6 の 22 件は Step 4 で実測して確かめ、違えば先へ進む前に直す。
- **台帳に残すもの**: Decisions a〜n。ステップごとの実測の件数。Godot 層と台本の NOT RUN。
- **プレースホルダ**: なし。
