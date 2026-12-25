# 生存の数値（体力・空腹・ベッド・作業台）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 体力と空腹を mod の JSON で定義した数値にし、時間で減る・食べて回復する・倒れてリスポーンする・ベッドで地点を決める・作業台で作る、をゲーム内で動かす。

**Architecture:** `mods/<ns>/stats/*.json` を読む汎用の数値の仕組みを Core に足す。行動定義とアイテムの `use` は、同じ条件 `stat` と効果 `stat` / `set_spawn` を使う。数値は `TickScheduler` のワールドティックで進め、`world.json` に任意項目で保存する。ベッド・作業台・食べ物は `mods/base` の JSON だけで書く。Godot 層は配線と表示だけ。

**Tech Stack:** C# / .NET 8、Godot 4.3 Mono、xUnit、`tools/visual-check/run.sh`（Xvfb）。

**Spec:** `docs/superpowers/specs/2026-12-28-survival-stats-design.md`（Ruling を含めて正。食い違う点は `2026-12-26-player-state-design.md` より優先）

## Global Constraints

- ブロック・アイテム・数値の ID を C# に書かない（CLAUDE.md 8b）。`PlayerController` の既存の `"base:stone"`（初期選択）は Task 9 で消し、アイテムの JSON の `start_selected` に移す。
- 体力 `base:health`: 0〜20、初期値 20。空腹 `base:hunger`: 0〜20、初期値 20。
- 空腹は `every` 1200 で -1。体力は、空腹 0 の間 `every` 80 で -1、空腹 18 以上の間 `every` 80 で +1。回復で空腹は追加で減らさない。
- `every` は、保存されるワールドのティック番号が割り切れたティックに適用する（20 ティック = 1 秒）。
- 体力 0 になった時点ではリスポーンしない。0 になってから 60 ティック（3 秒）後に、リスポーン地点へ移し、全数値を初期値に戻す。所持品は残す。
- 食べ物の回復量: 生の作物・果実 +3、生の肉・魚 +2、パンなどの加工食品 +5、焼いた肉・魚 +8、複数の材料の料理 +10。空腹だけを回復する。空腹 20 では食べられない（`use.when`）。超えた分は 20 に丸める。
- リスポーン地点の順: (1) `set_spawn` で設定した地点（ブロックの 1 マス上）、(2) ワールドの初期地点。ベッドの有無は確かめない。
- 初期地点: x=0、z=0 の列の一番上の空気でないブロックの 1 マス上。一度だけ決めて `world.json` に保存する。古い保存は最初の読込で一度だけ決める。
- 読めない世界（復旧待ち）では、今のとおり `world.json` を書かない。`WorldGenSelection` と地形の出力は変えない。
- 画面の確認をしていない項目は「NOT RUN」と書く。画像を開かずに見た目を判断しない。

## この計画の判断

- Ruling: 数値の定義に任意の `label`（画面の名前。省略時は ID）を足し、base は「体力」「空腹」にする — ID をそのまま出すと読めず、C# に名前を書けない — 項目を 1 つ消すだけ。
- Ruling: `change[].when` は `stat` と `all` / `any` / `not` だけ。`stat` 条件は `at_least` と `at_most` の少なくとも一方（両方なら範囲） — 使う場面がこれだけ — 条件の種類を足すときに検査を広げる。
- Ruling: 1 ティック内の `change` の条件は、すべてティック開始時の値で判定してから適用する — ファイル順で結果が変わらない — 閾値の切り替わりが 1 回分遅れて見える。
- Ruling: 倒れている間（`at_min.respawn` を持つ数値が下限）は、時間の増減・`stat` 効果・アイテム使用を止める。移動とブロック操作は止めない — 回復で生き返るのを防ぐ — 倒れている 3 秒間に操作できるのが不自然なら、入力を止める。
- Ruling: リスポーンの残り時間は保存しない。下限のまま読み込んだら 60 ティックを数え直す — 保存項目を増やさない — 再起動で最大 3 秒延びる。
- Ruling: ワールドに無い ID の保存値は捨てずに持ち続ける — mod を一時的に外しても値が消えない — `world.json` に使わない項目が残る。
- Ruling: `stat` の `add` は -9999〜9999（0 以外）、`every` と `after` は 1〜72000 — 既存の個数と timer の上限にそろえる — 上限を直すだけ。
- Ruling: `player_interact` を条件に持つ行動定義のブロックだけが右クリックを取る（player-state 設計 §3） — ほかの動くブロックの面に置ける・食べられる — 右クリックで反応しない動くブロックの上に置けてしまう。
- Ruling: `use` は、狙う先が無くても使える。`use` が成立しなければ設置に進む — 食べるのに壁を狙う必要がない — 満腹で食べ物兼ブロックを右クリックすると置いてしまう。
- Ruling: アイテムバーは、置くアイテム（今の順）の後ろに `use` だけのアイテムを並べ、ホイールで 10 件目以降も選べるようにする — 今の数字キーの対応と台本を変えずに、食べ物を持てる — インベントリ画面を作るときに作り直す。
- Ruling: 食べ物は `base:wheat`（生の作物 +3）と `base:bread`（加工食品 +5）。パンは作業台で小麦 3 個から 1 個 — 今ゲーム内で手に入る材料は収穫した小麦だけ。3 個は Minecraft が基準（記憶） — レシピの JSON を直す。
- Ruling: 作業台のレシピはパン 1 件。作業台とベッドは、ほかの設置アイテムと同じくバーから置く（材料なし） — 木や羊毛を手に入れる手段がまだ無い — 入手手段ができたらレシピを足す。
- Ruling: ベッドは ID `base:wooden_bed`（高さ 0.5625 の箱 1 つ）、アイテムは `base:wooden_bed_item` — アイテムはファイル名順に並ぶので、`bed_item.json` だと今の数字キーの枠がずれる — ID とファイル名を直す。
- Ruling: リスポーン時のカメラは地点の (x+0.5, y+3, z+0.5) — 今の開始位置の目の高さと同じ — 天井の低い場所のベッドではブロックの中から見える。
- Ruling: 0,0 の列が全部空気のときの初期地点は、開始位置の目の高さから 3 下 — 空の生成器（確認用）でも値が決まる — 通常の地形では起きない。
- Ruling: 数値は画面右上に `体力 20/20  空腹 20/20` の 1 行で出し、倒れている間は末尾に `（倒れた。まもなく復帰）` を付ける — 左上は他の表示で埋まっている — 見た目は後で作り直せる。
- Ruling: 初期選択のブロックを C# に書かず、アイテムの任意項目 `"start_selected": true` で決める。`mods/base/items/stone_item.json` に付け、`PlayerController` の `"base:stone"` は消す — 8b は特定のブロック ID を C# に書くことを禁じ、どの mod からも同じ形で指定できる。`door.json` は開始時の選択が石であることを確かめるので、選ばれるものは変えない — アイテムの項目が 1 つ増える。不要になれば項目と読込を消し、先頭のアイテムを選ぶ形にする。
- Ruling: 重複した ID と未知の stat / item 名は、警告して該当する単位だけを読み飛ばし、読込は続ける。単位は Task 3 の表のとおり — 既存の読込（ブロック、アイテム、行動定義）と同じで、player-state 設計の「警告して無効にする」に合う — 後の mod で base の数値を上書きできない。必要になれば上書きの指定を足す。
- Ruling: 保存する地点の X / Y / Z は、それぞれ -30000000〜30000000（両端を含む）を有効とする — 設計書に上限の記載が無く、`WorldInfoStore.MaxAbsCoordinate`（プレイヤー位置の上限）と同じ値にすれば規則が 1 つで済む — 上限を変えるときは定数を 1 つ直す。範囲外の地点を持つ `world.json` は全体が読めない扱いになる。
- Ruling: アイテムバーは、置くアイテム（登録順、同じブロックは 1 枠）、`use` だけのアイテム（登録順）の順に並べる。初期選択は、並びの中で最初の `start_selected` のアイテム、無ければ先頭、並びが空なら選択なし — 設計書に並びと初期選択の記載が無く、今の枠と開始時の選択（石）を変えずに済む — 並びか選択が不便なら `ItemBarSlots` と JSON を直す。保存形式には影響しない。
- Ruling: テスト用の ID は `t:hp`、`t:food` のままにする — mod のデータと同じ `名前空間:名前` の形で、`t` は既存のテストでも使う名前空間。`base:` にすると実データの ID と紛れる — 不便ならテスト内の文字列を置き換えるだけで、実データには影響しない。
- Ruling: リスポーンは、体力 0 と同時ではなく 60 ティック（3 秒）後に行う — 設計書は「空腹」の節で「0 になれば `Respawn()`」、「飢餓ダメージ」の節で「60 ティック後」と食い違う。後者は即時を明示して否定し、player-state 設計の `at_min.respawn.after: 60` を正としている — 待ち時間が合わなければ `health.json` の `after` を直す。0 にはできない（1 以上）ので、即時にするなら検査の下限も直す。

## Review Focus

- 空腹 18 と回復が同じティックに重なる（1200 は 80 の倍数） → 開始時の値で判定（Task 4）。
- 倒れている間の食事・回復 → 生き返らない（Task 4、5）。
- `take` が足りない `use` / 作業台 → 何も変わらない（Task 2、5）。
- 重複した ID → 警告して後の定義を読み飛ばす（Task 3、5）。存在しない stat / item を指す遷移・`use` → ただで `give` されず、警告して無効（Task 3、5）。
- 古い `world.json`（新項目なし） → 読めて、値は初期値、初期地点は一度だけ決まる（Task 7、8）。
- 復旧待ちのワールド → `world.json` を書かない（今の動きのまま。Task 8）。
- 数値の定義が 1 つも無い mods → 表示が空で、例外が出ない（Task 4、8）。

## Known gaps

- ダメージ源は飢餓だけ。移動や行動で空腹は減らない。
- 所持数の画面は無い（`2026-12-25-inventory-screen-design.md` の範囲）。置いてもアイテムは減らない。
- 食べるアニメーション・長押し・音は無い。
- 死亡と食事は時間がかかるため、台本での画面確認はしない（Core のテストで確かめる）。

---

### Task 1: 数値の定義と `PlayerState`（Core）

**Files:**
- Create: `src/Core/Player/StatDefinition.cs`、`src/Core/Player/StatRegistry.cs`
- Modify: `src/Core/Player/PlayerState.cs`、`src/Core/Behavior/Condition.cs`
- Test: Create `tests/Core.Tests/PlayerStatTests.cs`、Delete `tests/Core.Tests/PlayerStateRespawnTests.cs`

**Interfaces — Produces:**
- `record StatChange(int Every, int Add, Condition? When)`
- `record StatDefinition(string Id, string? Label, int Min, int Max, int Initial, IReadOnlyList<StatChange> Change, int? RespawnAfter)`
- `class StatRegistry { void Register(StatDefinition); bool TryGet(string id, out StatDefinition def); IReadOnlyList<StatDefinition> All; void Replace(StatDefinition); }`（`All` は ID の序数順、`Register` は重複で `InvalidOperationException`）
- `record StatCondition(string Stat, int? AtLeast, int? AtMost) : Condition`
- `PlayerState(WorldPos worldSpawn, IReadOnlyDictionary<string,int>? inventory = null, StatRegistry? statDefs = null, IReadOnlyDictionary<string,int>? savedStats = null, WorldPos? bedSpawn = null)`
- `IReadOnlyDictionary<string,int> Stats`、`int Stat(string id)`（無ければ 0）、`void AddStat(string id, int add)`（定義が無い・倒れている間は何もしない。min〜max に丸める）
- `WorldPos WorldSpawn`、`WorldPos? BedSpawn`、`void SetBedSpawn(WorldPos pos)`、`WorldPos RespawnPosition => BedSpawn ?? WorldSpawn`
- `bool IsDead`（`RespawnAfter` を持つ定義の値が `Min` 以下）、`int? RespawnIn { get; set; }`
- `void Respawn()`（全定義を `Initial` に戻し、`RespawnIn = null`、`Position = RespawnPosition`）
- 削除: `InitialHealth`、`MaxHealthValue`、`Health`、`MaxHealth`、`ReduceHealth`。持ち物の API は変えない。

- [ ] **Step 1: 失敗するテストを書く**（定義はテスト専用の `t:hp`（0〜20、初期 20、`RespawnAfter` 60）と `t:food`（0〜20、初期 20）。以下の表の hp / food は、この 2 つの略）

```
NewPlayer_UsesInitialValues                 : Stat("t:hp") == 20、Stat("t:food") == 20
SavedStats_AreClampedAndUnknownKept         : saved {t:hp: 99, t:food: -5, t:gone: 7} → 20、0、7
AddStat_ClampsToRange                       : food -30 → 0、+99 → 20
AddStat_UnknownId_IsIgnored                 : AddStat("t:none", 1) の後も Stats に無い
AddStat_WhileDead_IsIgnored                 : hp を -20 → IsDead。+5 しても 0、food も変わらない
Respawn_ResetsStatsKeepsInventory           : 値が初期値、持ち物は残る、Position == RespawnPosition
RespawnPosition_PrefersBedSpawn             : SetBedSpawn 前は WorldSpawn、後は BedSpawn
NoStatDefinitions_IsNotDead                 : statDefs なしで IsDead == false、Respawn() が例外にならない
```

- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter PlayerStatTests` → コンパイル失敗
- [ ] **Step 3:** 上の Interfaces を実装し、古いテストファイルを削除する
- [ ] **Step 4:** `dotnet test tests/Core.Tests` → 全部成功
- [ ] **Step 5:** `git add -A src/Core tests/Core.Tests && git commit -m "feat: プレイヤーの数値を定義つきの汎用の値にする"`

### Task 2: 条件 `stat`、効果 `stat` / `set_spawn`（行動定義）

**Files:**
- Modify: `src/Core/Behavior/BehaviorJson.cs`、`StateEffect.cs`、`EffectPlanner.cs`、`BehaviorEngine.cs`
- Create: `src/Core/Behavior/PlayerConditions.cs`
- Test: Create `tests/Core.Tests/StatBehaviorTests.cs`

**Interfaces — Consumes:** Task 1。
**Produces:**
- `record StatEffect(string Stat, int Add) : StateEffect`、`record SetSpawnEffect : StateEffect`
- `record StatEdit(string Stat, int Add) : PlannedEdit`、`record SpawnEdit(WorldPos Pos) : PlannedEdit`（`Pos` は origin の 1 マス上）
- JSON: 条件 `{"stat": {"id": "...", "at_least": n, "at_most": n}}`（`at_*` は少なくとも一方）、効果 `{"stat": {"id": "...", "add": n}}`、`{"set_spawn": {}}`。未知キーは定義ごと拒否。
- `BehaviorJson.ParseCondition` / `ParseEffect` を internal にする（Task 3、5 が使う）
- `static class PlayerConditions`: `bool Stat(StatCondition c, PlayerState p)`、`bool? Evaluate(Condition c, PlayerState p)`（`has` / `stat` / `all` / `any` / `not` / never だけ。他は null）
- `EffectPlanner.TryPlanPlayer(IReadOnlyList<StateEffect> effects, PlayerState actor)`（take / give / stat だけ。`take` が足りなければ null）と `static void ApplyPlayer(PlannedEdit edit, PlayerState actor)`（`ItemEdit` / `StatEdit` / `SpawnEdit`）。`TryPlan` と `BehaviorEngine.ApplyPlan` も同じものを使う
- `BehaviorEngine.UsesInventory` を `NeedsActor` に改名し、`StatCondition` を含める。`onEnter` の判定に `StatEffect`、`SetSpawnEffect` を足す
- `BehaviorDefinition.UsesPlayerInteract`（どれかの遷移条件に `player_interact` があれば true。`not` の中も数える）

- [ ] **Step 1: 失敗するテストを書く**（`InventoryMechanismTests.cs` のワールドの作り方に合わせる）

```
Parse_StatCondition_AndEffects              : 3 つの JSON が上の record になる
Parse_StatWithoutBounds_IsRejected          : {"stat":{"id":"t:hp"}} は定義ごと拒否
Parse_StatAddZeroOrOutOfRange_IsRejected    : 0、10000
Parse_SetSpawnWithKeys_IsRejected           : {"set_spawn":{"y":1}}
Interact_StatEffect_ChangesActorStat        : food 10 → +5 → 15
Interact_SetSpawn_SetsOneAboveBlock         : (3,9,4) のブロック → BedSpawn == (3,10,4)
StatTransition_WithoutActor_IsSkipped       : timer だけで set_spawn する遷移は起きない
StatCondition_False_BlocksTransition        : at_least 18 で food 17 は遷移しない
UsesPlayerInteract_IsTrueOnlyWithCondition  : timer だけの定義は false
```

- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter StatBehaviorTests` → 失敗
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** `dotnet test tests/Core.Tests` → 全部成功
- [ ] **Step 5:** `git add src/Core tests/Core.Tests && git commit -m "feat: 行動定義に数値の条件と効果、リスポーン地点の設定を足す"`

### Task 3: `stats/*.json` の読込と参照の解決、base の体力と空腹

**Files:**
- Create: `src/Core/Mods/StatJson.cs`、`mods/base/stats/health.json`、`mods/base/stats/hunger.json`
- Modify: `src/Core/Mods/ModLoader.cs`
- Test: Create `tests/Core.Tests/StatLoadTests.cs`

**Interfaces — Consumes:** `StatRegistry`、`BehaviorJson.ParseCondition`。
**Produces:** `public StatRegistry Stats { get; } = new();`（`ModLoader`。コンストラクタは変えない）。`LoadMods` は stats を行動定義より先に読み、全 mod の後で `change[].when` の未知の stat を持つ `change` を警告して捨てる。`ResolveBehaviorItems` は未知の stat を指す条件・`on_enter` を持つ遷移も `NeverCondition` にする。

重複と未知の名前（どれも警告にファイル名か行動定義の ID と、問題の名前を書き、例外は出さない）:

| 場面 | 読み飛ばす単位 | 残るもの |
|---|---|---|
| `stats` の ID が重複（同じ mod でも別の mod でも） | 後に読んだ定義 | 先に読んだ定義 |
| `change[].when` が未知の stat を指す | その `change` 1 件 | 定義と他の `change` |
| 行動定義の条件か遷移先の `on_enter` が未知の stat / item を指す | その遷移 1 件（`not` の中でも条件全体を `NeverCondition` にする） | 定義と他の遷移 |
| アイテムの ID が重複（Task 5） | 後に読んだアイテム（`use` も使わない） | 先に読んだアイテム |
| `use` の `when` か `effects` が未知の stat / item を指す（Task 5） | `use` 全体 | アイテムと `places_block` |

base の中身（そのまま書く）:

```json
{ "id": "base:health", "label": "体力", "min": 0, "max": 20, "initial": 20,
  "change": [
    { "every": 80, "add": 1,  "when": { "stat": { "id": "base:hunger", "at_least": 18 } } },
    { "every": 80, "add": -1, "when": { "stat": { "id": "base:hunger", "at_most": 0 } } } ],
  "at_min": { "respawn": { "after": 60 } } }
```
```json
{ "id": "base:hunger", "label": "空腹", "min": 0, "max": 20, "initial": 20,
  "change": [ { "every": 1200, "add": -1 } ] }
```

- [ ] **Step 1: 失敗するテストを書く**（一時フォルダの作り方は `InventoryReferenceTests.cs`、実データは `BaseWheatCropTests.RealModsRoot`。一時の mod フォルダ名は、ID の名前空間に合わせて `t` にする）

```
RealBase_LoadsHealthAndHunger_WithoutWarnings : 上の値がすべて一致し、警告 0
Stat_InvalidRange_IsRejected                  : min>=max、initial が範囲外、every 0、after 0、未知キー
Stat_DuplicateId_WarnsAndKeepsFirst           : t:hp を a.json（max 20）と b.json（max 10）に書く → 警告 1 件（b.json と t:hp を含む）、max は 20
Stat_DuplicateId_AcrossMods_KeepsFirst        : 後の mod の同じ ID も同じ扱い
Stat_ChangeWhenUsesOtherCondition_IsRejected  : {"timer":1}
Stat_ChangeWhenUnknownStat_DropsThatChange    : t:none → 警告 1 件（t:none を含む）、他の change は残る
Behavior_UnknownStatRef_DisablesTransition    : 条件、not の中の条件、on_enter の 3 通り。警告に t:none、同じ状態の他の遷移は動く
Behavior_UnknownItemRef_DisablesTransition    : take / give が t:none を指す → 警告に t:none、遷移せず何も増えない
```

- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter StatLoadTests` → 失敗
- [ ] **Step 3:** 実装し、2 つの JSON を足す
- [ ] **Step 4:** `dotnet test tests/Core.Tests && tools/license-check/check.sh` → 成功
- [ ] **Step 5:** `git add src/Core mods/base/stats tests/Core.Tests && git commit -m "feat: 数値の定義を mod の JSON から読み、体力と空腹を足す"`

### Task 4: 数値を毎ティック進める

**Files:**
- Create: `src/Core/Player/StatSystem.cs`、`src/Core/Player/StatText.cs`
- Modify: `src/Core/Ticking/TickScheduler.cs`
- Test: Create `tests/Core.Tests/StatSystemTests.cs`

**Interfaces — Produces:**
- `static bool StatSystem.Tick(StatRegistry defs, long worldTick, PlayerState p)` — このティックでリスポーンしたら true
- `static string StatText.Line(StatRegistry defs, PlayerState p)` — ID 順に `label 値/最大` を空白 2 つでつなぎ、倒れていれば `（倒れた。まもなく復帰）` を付ける。定義が無ければ空文字
- `public event Action<long>? TickScheduler.Ticked;` — `engine.Tick` の直後、ticker の有無に関係なく 1 ティックに 1 回

`Tick` の規則: `RespawnIn` があれば 1 減らし、0 なら `Respawn()` して true（その間、増減は止まる）。無ければ、開始時の値で全 `change` を判定し（`worldTick % Every == 0`）、適用する。適用後に `IsDead` なら `RespawnIn = 倒れた数値の RespawnAfter`。

- [ ] **Step 1: 失敗するテストを書く**（定義は `mods/base` を読んで使う）

```
Hunger_DropsOnlyOnMultiplesOf1200        : tick 1199 は 20、1200 で 19
Starving_LosesHealthEvery80              : hunger 0 → tick 80 で 19。1600 で 0
Regen_AtHunger18_NotAt17                 : health 10 → 11 / 10
RegenAndDecay_SameTick_UsesStartValues   : hunger 18、tick 1200 → health +1、hunger 17
Death_RespawnsAfter60Ticks               : 0 になった tick の 59 後は false、60 後に true。全値が初期値、持ち物は残る、Position は RespawnPosition
Dead_DoesNotRegen                        : hunger 20、health 0 → 80 の倍数を通っても 0
LoadedDead_CountsDownAgain               : savedStats health 0 → 最初の Tick で RespawnIn 60
Text_ShowsLabelsAndDeath                 : "体力 20/20  空腹 20/20"
Scheduler_RaisesTickedOncePerTickWithWorldTick : startTick 100、2 ティック分の Advance → 101、102
```

- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter StatSystemTests` → 失敗
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** `dotnet test tests/Core.Tests` → 全部成功
- [ ] **Step 5:** `git add src/Core tests/Core.Tests && git commit -m "feat: 数値を時間で増減させ、倒れたら復帰させる"`

### Task 5: アイテムの `use`

**Files:**
- Create: `src/Core/Items/ItemUseRunner.cs`
- Modify: `src/Core/Items/ItemDefinition.cs`、`src/Core/Mods/ItemJson.cs`、`src/Core/Mods/ModLoader.cs`
- Test: Create `tests/Core.Tests/ItemUseTests.cs`

**Interfaces — Consumes:** `PlayerConditions`、`EffectPlanner.TryPlanPlayer` / `ApplyPlayer`。
**Produces:**
- `record ItemUse(Condition? When, IReadOnlyList<StateEffect> Effects)`、`record ItemDefinition(string Name, ushort? PlacesBlock, ItemUse? Use = null)`
- `static bool ItemUseRunner.TryUse(ItemDefinition item, PlayerState actor)` — `Use` なし・倒れている・`when` が偽・`take` 不足なら何も変えず false
- `use` の JSON: `when`（任意、`has` / `stat` / `all` / `any` / `not`）、`effects`（必須、1 件以上、`take` / `give` / `stat`）。違反はアイテムごと拒否。未知の item / stat を指す `use` は、全アイテムを読んだ後に `Use = null` にして警告（アイテムは残す）

- [ ] **Step 1: 失敗するテストを書く**

```
Use_EatsOneAndRestoresHunger           : bread 2、food 10 → true、bread 1、food 15
Use_ClampsAtMax                        : food 18、+5 → 20
Use_WhenFull_DoesNothing               : food 20 → false、個数そのまま
Use_WithoutItem_DoesNothing            : take 不足 → false、food そのまま
Use_WhileDead_DoesNothing
Load_UseWithOtherEffectOrCondition_IsRejected : set_spawn、timer、player_interact
Load_UseWithUnknownRef_DisablesUseOnly : 未知の item（take / give / has）と未知の stat（when / effects）のそれぞれで、警告 1 件（t:none を含む）、Use == null、places_block は残る
Load_DuplicateItemId_WarnsAndKeepsFirst : 同じ ID で add が 3 と 5 → 警告 1 件、先の 3 が残る
```

- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter ItemUseTests` → 失敗
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** `dotnet test tests/Core.Tests` → 全部成功
- [ ] **Step 5:** `git add src/Core tests/Core.Tests && git commit -m "feat: アイテムを使う定義を足す"`

### Task 6: base の食べ物・作業台・ベッド（JSON だけ）

**Files:**
- Modify: `mods/base/items/wheat_item.json`
- Create: `mods/base/items/bread_item.json`、`mods/base/blocks/workbench.json`、`mods/base/behaviors/workbench.json`、`mods/base/items/workbench_item.json`、`mods/base/blocks/wooden_bed.json`、`mods/base/behaviors/wooden_bed.json`、`mods/base/items/wooden_bed_item.json`
- Test: Create `tests/Core.Tests/BaseSurvivalDataTests.cs`

中身（そのまま書く。`src/` は変えない）:

```json
{ "id": "base:wheat", "use": {
  "when": { "not": { "stat": { "id": "base:hunger", "at_least": 20 } } },
  "effects": [ { "take": { "item": "base:wheat", "count": 1 } },
               { "stat": { "id": "base:hunger", "add": 3 } } ] } }
```
`bread_item.json` は同じ形で ID `base:bread`、`add` 5。

```json
{ "id": "base:workbench", "opaque": true, "color": [150, 105, 60], "behavior": "base:workbench" }
```
```json
{ "id": "base:workbench", "initial": "idle", "states": {
  "idle": { "transitions": [ { "when": { "all": [ { "player_interact": true },
      { "has": { "item": "base:wheat", "count": 3 } } ] }, "to": "bread" } ] },
  "bread": { "on_enter": [ { "take": { "item": "base:wheat", "count": 3 } },
                           { "give": { "item": "base:bread", "count": 1 } } ],
             "transitions": [ { "when": { "timer": 1 }, "to": "idle" } ] } } }
```
```json
{ "id": "base:wooden_bed", "opaque": false, "color": [170, 50, 50], "behavior": "base:wooden_bed",
  "shape": { "group": "bed", "center": { "min": [0, 0, 0], "max": [1, 0.5625, 1] }, "arms": [] } }
```
```json
{ "id": "base:wooden_bed", "initial": "idle", "states": {
  "idle": { "transitions": [ { "when": { "player_interact": true }, "to": "used" } ] },
  "used": { "on_enter": [ { "set_spawn": {} } ],
            "transitions": [ { "when": { "timer": 1 }, "to": "idle" } ] } } }
```
```json
{ "id": "base:workbench_item", "places_block": "base:workbench" }
{ "id": "base:wooden_bed_item", "places_block": "base:wooden_bed" }
```

- [ ] **Step 1: 失敗するテストを書く**（実データを `BehaviorEngine` で動かす。準備は `BaseWheatCropTests` に合わせる）

```
RealBase_LoadsWithoutWarnings
Workbench_With3Wheat_MakesOneBread      : wheat 3 → wheat 0、bread 1
Workbench_With2Wheat_ChangesNothing
Bed_Interact_SetsSpawnAboveBed
Harvest_Craft_Eat_RoundTrip             : 収穫を 3 回 → 作る → 食べて food が 5 増える
ExistingBarSlots_AreUnchanged           : ItemBarSlots.FromItems の先頭 9 件のブロック名が追加前と同じ（button〜stairs の順を書き下す）
```

- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter BaseSurvivalDataTests` → 失敗
- [ ] **Step 3:** JSON を足す
- [ ] **Step 4:** `dotnet test tests/Core.Tests && dotnet run --project tools/ModCheck -- mods && tools/license-check/check.sh` → 成功（ブロック数やアイテム数を固定した既存テストが落ちたら、期待値を足した分だけ直す）
- [ ] **Step 5:** `git add mods/base tests/Core.Tests && git commit -m "feat: 作業台・ベッド・食べ物を mod の JSON で足す"`

### Task 7: 保存の項目と初期地点（Core）

**Files:**
- Modify: `src/Core/Storage/WorldInfo.cs`、`src/Core/Storage/WorldInfoStore.cs`
- Create: `src/Core/Generation/WorldSpawnFinder.cs`
- Test: Create `tests/Core.Tests/WorldInfoSurvivalTests.cs`

**Interfaces — Produces:**
- `record SavedPosition(int X, int Y, int Z)`
- `WorldInfo` の末尾に任意項目 `IReadOnlyDictionary<string,int>? Stats = null, SavedPosition? WorldSpawn = null, SavedPosition? BedSpawn = null`（null は書かない）。`WorldInfoFile` と `ToFile` にも同じ 3 項目
- `FindInvalidValue`: `WorldSpawn` と `BedSpawn` の X / Y / Z のどれかが -30000000〜30000000（両端を含む）の外なら読めない扱い（保存も拒否）。既存の `MaxAbsCoordinate` を使う。int のまま `Math.Abs` を呼ぶと `int.MinValue` で例外になるので、double に変えてから比べる
- `static WorldPos? WorldSpawnFinder.Find(Chunk origin)` — `ChunkPos(0,0)` のチャンクの (0,y,0) を上から見て、最初の空気でないマスの 1 マス上。全部空気なら null

- [ ] **Step 1: 失敗するテストを書く**

```
SaveLoad_RoundTripsStatsAndSpawns
Load_OldFileWithoutNewFields_IsOkWithNulls
Save_OmitsNullFields                      : JSON に "Stats" などが無い
Save_KeepsUnknownKeys_WithNewFields
Load_SpawnAtLimit_IsOk                    : X / Y / Z のそれぞれで 30000000 と -30000000 は読める（両方の地点）
Load_SpawnOutOfRange_IsUnreadable         : X / Y / Z のそれぞれで 30000001、-30000001、int.MinValue は読めない（両方の地点）
Save_SpawnOutOfRange_IsRejected           : 30000001 は保存されず、元のファイルが残る
SpawnFinder_TopNonAirPlusOne              : y=8 の地面 → 9、上に浮いたブロックがあればその上
SpawnFinder_TopCell255_Returns256
SpawnFinder_AllAir_ReturnsNull
```

- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter WorldInfoSurvivalTests` → 失敗
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** `dotnet test tests/Core.Tests` → 全部成功
- [ ] **Step 5:** `git add src/Core tests/Core.Tests && git commit -m "feat: 数値とリスポーン地点を world.json に保存する"`

### Task 8: ゲーム本体の配線と表示

**Files:**
- Modify: `src/Godot/Main.cs`、`src/Godot/GraphicsHud.cs`
- Test: Create `tests/Core.Tests/MainSurvivalWiringTests.cs`（`MainSaveInventoryWiringTests.cs` と同じ、ソースを読む形式）

**Interfaces — Consumes:** `ModLoader.Stats`、`StatSystem.Tick`、`StatText.Line`、`TickScheduler.Ticked`、`WorldSpawnFinder.Find`、`WorldInfo.Stats/WorldSpawn/BedSpawn`。
**Produces:** `GraphicsHud.SetStatLine(string text)`（右上の `Label`、空文字なら隠す、変わったときだけ書き換える）。

配線:
- `_generator` の作成を、新しいワールドの最初の `WorldInfoStore.Save` より前に移す。
- 初期地点: 保存値 `WorldSpawn` があれば使う。無ければ `WorldSpawnFinder.Find(_generator.Generate(new ChunkPos(0, 0), _seed))`、null なら (0, `FloorToInt(playerStart.Y) - 3`, 0)。最初の `world.json` にも書く。古い保存は次の定期保存・終了時の保存で書かれる。
- `new PlayerState(worldSpawn, load.Info?.Inventory, loader.Stats, load.Info?.Stats, bedSpawn)`
- `_ticks.Ticked += tick => { if (StatSystem.Tick(..)) { var s = _playerState.RespawnPosition; _player.Position = new Vector3(s.X + 0.5f, s.Y + 3, s.Z + 0.5f); } };`
- `_Process` で `_hud?.SetStatLine(StatText.Line(..))`
- `SaveWorldInfo` の `new WorldInfo` に `Stats`、`WorldSpawn`、`BedSpawn` を渡す（`Stats` は `new Dictionary<string,int>(_playerState.Stats)`）

- [ ] **Step 1: 失敗するテストを書く**

```
Main_PassesStatsAndSpawnsToPlayerState
Main_CreatesGeneratorBeforeFirstWorldInfoSave
Main_FindsWorldSpawnOnlyWhenNotSaved       : `?? WorldSpawnFinder.Find` 相当の 1 か所
Main_FirstAndPeriodicSave_CarryWorldSpawn
Main_SaveWorldInfo_CarriesStatsAndBedSpawn
Main_TicksStatsAndMovesPlayerOnRespawn
```

`MainSaveInventoryWiringTests`、`MainWorldGenWiringTests`、`MainSaveGateWiringTests` は変えずに成功させる。
- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter MainSurvivalWiringTests` → 失敗
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** `dotnet test tests/Core.Tests && dotnet build SandBoxGame.csproj` → 成功
- [ ] **Step 5:** `git add src/Godot tests/Core.Tests && git commit -m "feat: ゲームで数値を進め、表示と保存と復帰をつなぐ"`

### Task 9: アイテムの選択と使用（操作）

**Files:**
- Modify: `src/Core/Input/ItemBarSlots.cs`、`src/Core/Input/ControlsHelp.cs`、`src/Core/Items/ItemDefinition.cs`、`src/Core/Mods/ItemJson.cs`、`src/Core/Mods/ModLoader.cs`、`src/Godot/PlayerController.cs`、`src/Godot/Main.cs`、`mods/base/items/stone_item.json`
- Test: Modify `tests/Core.Tests/ItemBarSlotsTests.cs`、Create `tests/Core.Tests/PlayerUseWiringTests.cs`

**Interfaces — Consumes:** `ItemUseRunner.TryUse`、`BehaviorDefinition.UsesPlayerInteract`。
**Produces:**
- `static List<ushort> ItemBarSlots.FromItems(IReadOnlyList<ItemDefinition> items)` — 戻り値は**アイテム ID**（番号）。置くアイテムを登録順（同じブロックは 1 枠）、その後ろに `use` だけのアイテム（登録順）。どちらも無いアイテムは入れない
- アイテムの JSON に任意の `start_selected`（真偽値。省略と null は false、真偽値以外はアイテムごと拒否）。`ItemDefinition` の末尾に `bool StartSelected = false`
- `static int ItemBarSlots.InitialIndex(IReadOnlyList<ushort> selectable, IReadOnlyList<ItemDefinition> items)` — 並びの中で最初の `StartSelected` の位置。無ければ 0、並びが空なら -1
- `static int ItemBarSlots.Cycle(int count, int current, int step)` — 端で回り込む。`current` が -1 なら 0
- `PlayerController.Setup(world, registry, engine, ItemRegistry items, IReadOnlyList<ushort> selectable, actor, Func<ushort, bool> takesRightClick)`。`_selectedId` は選択中のアイテムになる

規則:
- 右クリック: (1) 視線の先が `takesRightClick`（行動定義の `UsesPlayerInteract`）なら `Interact`、(2) 選択中のアイテムの `TryUse`（視線の先が無くてもよい）、(3) `PlacesBlock` があれば設置。予告は (1) と `PlacesBlock` なしで出さない。
- ホイール上下で前後のアイテム（構造物モード中は無効）。数字キー、中クリック（`PlacesBlock` が一致するアイテム）は今と同じ動き。初期選択は `ItemBarSlots.InitialIndex` の位置（-1 なら選択なし）。`PlayerController` の `TryIdOf("base:stone", ...)` と、その警告は消す。
- `stone_item.json` は `{ "id": "base:stone_item", "places_block": "base:stone", "start_selected": true }` にする。
- `SelectedBlockName` は置くブロックの名前（置けないアイテムはアイテム名）。バーと選択行の名前も同じ規則。
- `ControlsHelp.Lines()` に「ホイール: アイテムを切り替え」を足し、右クリックの行を「置く・使う」にする。

- [ ] **Step 1: 失敗するテストを書く**

```
FromItems_PlaceItemsFirstThenUseOnly_DedupByBlock
FromItems_ItemWithNeither_IsExcluded
Cycle_WrapsBothWays                       : (3, 2, 1) → 0、(3, 0, -1) → 2、(3, -1, 1) → 0、(0, -1, 1) → -1
InitialIndex_PrefersFirstStartSelected    : 指定が 2 件なら並びで先の方、指定なし → 0、空 → -1
Load_StartSelected_ParsesBoolOnly         : true / 省略 / null / "yes"（拒否）
RealBase_InitialSelection_PlacesStone     : base の items の JSON を読み、`"start_selected": true` のアイテムの ID と読込後の初期選択のアイテムが一致する（C# にブロック ID は書かない。比べるのは JSON の値どうし）
Controller_HasNoBlockIdLiteral            : PlayerController のコード（コメントを除く）に "base: で始まる文字列が無い
Controller_RightClickOrder                : EditBlock 内で Interact → ItemUseRunner.TryUse → SetBlock の順
Controller_UsesPlayerInteractPredicate    : `.Behavior is not null` が PlayerController に残っていない
Controller_HandlesWheel
```

`ControlsHelp` の行数を固定したテストがあれば直す。Task 6 の `ExistingBarSlots_AreUnchanged` は新しい `FromItems` の形に直す（確かめる中身は同じ）。
- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter "ItemBarSlots|PlayerUseWiring"` → 失敗
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** `dotnet test tests/Core.Tests && dotnet build SandBoxGame.csproj` → 成功
- [ ] **Step 5:** `git add src mods/base/items/stone_item.json tests/Core.Tests && git commit -m "feat: 持っているアイテムを右クリックで使い、ホイールで切り替える"`

### Task 10: 画面の確認と記録

**Files:**
- Create: `tests/visual/scenarios/visual-survival.json`
- Modify: `docs/superpowers/specs/2026-12-28-survival-stats-design.md`、`docs/superpowers/features/sandbox-common-features.md`

- [ ] **Step 1:** 台本を作る（形式は `tests/visual/scenarios/door.json`）。`setup.blocks` に `base:workbench` と `base:wooden_bed` を並べ、撮影は `01-hud`（右上の数値の行と下のバー）、`02-blocks`（作業台とベッドを斜め上から）。ベッドを右クリックし、`state_at` で状態を確かめる
- [ ] **Step 2:** `tools/visual-check/run.sh tests/visual/scenarios/visual-survival.json <出力先>` → 終了 0。2 枚を開き、数値の行の重なり・読みやすさ、2 ブロックの見分けを 1 行ずつ報告する。問題は直すか Issue にする
- [ ] **Step 3:** 既存の台本のうち `door.json`、`piston.json`、`visual-button.json` を実行 → 終了 0（右クリックと数字キーが変わっていないこと）
- [ ] **Step 4:** 設計書の「実装はしていない（NOT RUN）」を事実に直し、「空腹」の節の「体力が 0 になれば `Respawn()`」を「0 になって 60 ティック後に `Respawn()`」に直す。台本で確かめていない項目（死亡、食事、ホイール、保存の再読込）は「NOT RUN」と書く。機能一覧の該当行を `実装済` にし、`python3 tools/feature-checklist/check.py` を通す
- [ ] **Step 5:** `dotnet test tests/Core.Tests && tools/license-check/check.sh` → 成功。`git add tests docs && git commit -m "test: 生存の数値の画面確認の台本と記録を足す"`
