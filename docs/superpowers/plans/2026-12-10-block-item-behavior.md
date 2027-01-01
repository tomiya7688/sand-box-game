# ブロック・アイテム ID と動きの仕組み（フェーズ1） Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 名前空間つき ID のレジストリ、JSON 定義の読込と検証、状態機械と信号による動き、Godot でのキーフレーム再生の最小版を作る。

**Architecture:** ID と定義の読込は Core（Godot 非依存）に置き、保存と参照は文字列 ID、実行時は数値に変換する。動きは Core の状態機械が決め（ティックで決定的）、Godot 層はそのアニメーション名を受けて再生するだけにする。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)

**Spec:** `docs/superpowers/specs/2026-12-10-block-item-behavior-design.md`（前提: `docs/superpowers/specs/2026-12-10-sandbox-core-design.md`）

## Global Constraints

- ID は `名前空間:名前`。名前空間と名前は小文字の英字、数字、`_` のみ。正規表現 `^[a-z0-9_]+:[a-z0-9_]+$`。
- ブロック ID 0 は必ず `base:air`。
- 保存データと定義ファイルは文字列 ID で書く。数値 ID は保存しない。
- 定義は 1 ファイル = 1 定義。配置: `mods/<名前空間>/blocks/*.json`、`items/*.json`、`behaviors/*.json`、`animations/*.json`。
- 定義の検証失敗（未知の項目、型の違い、重複 ID、存在しない参照）は、その定義だけ捨てて警告を出す。ゲームは落とさない。
- 状態機械の遷移は上から順に評価し、1 ティックに最大 1 回だけ遷移する。
- 条件は `timer`（ティック数）、`signal_at_least`（0〜15）、`player_interact`（真偽）。`all` と `any` で組み合わせる。
- 信号は 0〜15 の整数。ブロックの信号は、隣接 6 面のブロックが出す信号の最大値。
- `src/Core` は Godot の名前空間を参照しない。
- 識別子は英語、コメントは日本語。各タスクの終わりでコミットする。
- テストコマンド: `dotnet test tests/Core.Tests`。

## Review Focus

1. 壊れた JSON（構文エラー、未知の項目、型違い）が 1 つあっても、他の定義は読まれ、ゲームは落ちない。
2. 存在しない `places_block` や遷移先の状態名は、警告を出し、その定義だけを無効にする。
3. 同じ ID を 2 回定義すると、後の定義を捨てて警告を出す（上書きしない）。
4. 状態機械の状態は保存と読込を経ても保たれる（再起動後にずれない）。
5. 信号が隣から伝わる向きは 6 面すべて（上下も含む）で、自分自身は含まない。

---

### Task 1: 名前空間つき ID の型と検証

**Files:**
- Create: `src/Core/Ids/NamespacedId.cs`
- Create: `tests/Core.Tests/NamespacedIdTests.cs`

**Interfaces:**
- Consumes: なし
- Produces: `readonly record struct NamespacedId` — `static NamespacedId Parse(string text)`（不正なら `FormatException`）、`static bool TryParse(string text, out NamespacedId id)`、`string Namespace`、`string Name`、`override string ToString()` は `名前空間:名前`。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Theory]
[InlineData("base:stone")]
[InlineData("mymod:ruby_block2")]
public void Parse_ValidIds_RoundTrip(string text)
{
    var id = NamespacedId.Parse(text);
    Assert.Equal(text, id.ToString());
}

[Theory]
[InlineData("stone")]        // 名前空間がない
[InlineData("Base:stone")]   // 大文字
[InlineData("base:stone:x")] // コロンが多い
[InlineData("base:")]        // 名前が空
[InlineData("base:ston e")]  // 空白
public void TryParse_Invalid_ReturnsFalse(string text)
{
    Assert.False(NamespacedId.TryParse(text, out _));
}
```

- [ ] **Step 2: 失敗を確認する**

Run: `dotnet test tests/Core.Tests --filter NamespacedIdTests`
Expected: FAIL（型が未定義）

- [ ] **Step 3: 実装する**

正規表現で検証する。`Parse` は `TryParse` を使い、失敗時に `FormatException` を投げる。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter NamespacedIdTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Ids tests/Core.Tests/NamespacedIdTests.cs
git commit -m "feat(core): add namespaced id type"
```

---

### Task 2: アイテムレジストリとブロック・アイテムの対応

**Files:**
- Modify: `src/Core/Blocks/BlockRegistry.cs`（文字列 ID を `NamespacedId` で受けられるようにする。既存の `string` の API は残す）
- Create: `src/Core/Items/ItemDefinition.cs`
- Create: `src/Core/Items/ItemRegistry.cs`
- Create: `tests/Core.Tests/ItemRegistryTests.cs`

**Interfaces:**
- Consumes: Task 1 の `NamespacedId`、既存の `BlockRegistry`
- Produces:
  - `record ItemDefinition(string Name, ushort? PlacesBlock)` — `Name` は `名前空間:名前`（文字列のまま保持）、`PlacesBlock` はブロックの数値 ID。
  - `class ItemRegistry` — `ushort Register(ItemDefinition def)`（重複名は `InvalidOperationException`）、`ushort IdOf(string name)`、`bool TryIdOf(string name, out ushort id)`、`ItemDefinition Get(ushort id)`。ID は登録順に 0 から振る。
  - `BlockRegistry` は `bool TryIdOf` が既存のまま使えることを前提にする（変更は不要なら変更しない）。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void Register_AssignsIdsInOrder_AndLooksUpByName()
{
    var reg = new ItemRegistry();
    var a = reg.Register(new ItemDefinition("base:stone_item", 1));
    var b = reg.Register(new ItemDefinition("base:stick", null));
    Assert.Equal((ushort)0, a);
    Assert.Equal((ushort)1, b);
    Assert.Equal("base:stick", reg.Get(b).Name);
    Assert.True(reg.TryIdOf("base:stone_item", out var found) && found == a);
}

[Fact]
public void Register_DuplicateName_Throws()
{
    var reg = new ItemRegistry();
    reg.Register(new ItemDefinition("base:stick", null));
    Assert.Throws<InvalidOperationException>(() => reg.Register(new ItemDefinition("base:stick", null)));
}
```

- [ ] **Step 2: 失敗を確認する**

Run: `dotnet test tests/Core.Tests --filter ItemRegistryTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

`ItemRegistry` は `BlockRegistry` と同じ形（リストと辞書）で作る。`PlacesBlock` の解決は読込時（Task 3）に行うので、ここでは数値をそのまま保持するだけでよい。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests`
Expected: PASS（既存テストも通ること）

- [ ] **Step 5: コミット**

```bash
git add src/Core/Items src/Core/Blocks tests/Core.Tests/ItemRegistryTests.cs
git commit -m "feat(core): add item registry with block linkage"
```

---

### Task 3: JSON 定義の読込と検証（ブロック、アイテム）

**Files:**
- Create: `src/Core/Mods/ModLoader.cs`
- Create: `src/Core/Mods/LoadReport.cs`
- Create: `src/Core/Mods/BlockJson.cs`（JSON 用の DTO と読込）
- Create: `src/Core/Mods/ItemJson.cs`
- Create: `tests/Core.Tests/ModLoaderTests.cs`
- Create: `tests/Core.Tests/TestData/mods/base/blocks/stone.json`、`tests/Core.Tests/TestData/mods/base/items/stone_item.json`（テスト用。`base:stone` のみ）

**Interfaces:**
- Consumes: Task 1、Task 2
- Produces:
  - `class LoadReport { IReadOnlyList<string> Warnings; void Warn(string) }`
  - `class ModLoader` — `ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report)`、`void LoadMods(string modsRoot)`。`modsRoot` の下の各フォルダを mod とし、名前順に読む。
  - 1 ファイルの形式（ブロック）: `{ "id": "base:stone", "opaque": true, "color": [128,128,128] }`。`id` は必須。`opaque` は既定 true。`color` は必須で 3 要素の 0〜255。
  - 注記（#259）: 書けるキーの全体（`movable`・`liquid`・`textures`・`translucent`・`unbreakable`・`name`・`shape`・`texture`・`behavior` を含む）と既定値は `docs/modding.md` §3 の表が正。`movable` の既定は `true`、`liquid` の既定は `false`、`opaque` の既定は `liquid` が偽なら `true`、真なら `false`。
  - 1 ファイルの形式（アイテム）: `{ "id": "base:stone_item", "places_block": "base:stone" }`。`places_block` は任意。存在しないブロックを指すとその定義を捨てて警告。
  - `air` は `BlockRegistry` が自動登録済みなので、`base:air` の JSON は警告して無視する。
- 検証の方針: JSON の構文エラー、必須項目の欠落、型違い、不正な ID、重複 ID（後のものを捨てる）はすべて `LoadReport.Warn` に記録し、例外を外へ出さない。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void LoadMods_ReadsBlocksAndItems()
{
    var report = new LoadReport();
    var blocks = new BlockRegistry();
    var items = new ItemRegistry();
    new ModLoader(blocks, items, report).LoadMods(TestPaths.ModsRoot); // tests/Core.Tests/TestData/mods
    Assert.True(blocks.TryIdOf("base:stone", out _));
    Assert.True(items.TryIdOf("base:stone_item", out _));
}

[Fact]
public void BrokenJson_IsSkippedWithWarning_OthersStillLoad()
{
    // TestData/mods/bad/blocks に構文エラーの broken.json と正しい good.json を置く
    var report = new LoadReport();
    var blocks = new BlockRegistry();
    new ModLoader(blocks, new ItemRegistry(), report).LoadMods(TestPaths.ModsRootWithBroken);
    Assert.True(blocks.TryIdOf("bad:good", out _));
    Assert.NotEmpty(report.Warnings);
}

[Fact]
public void DuplicateId_KeepsFirstAndWarns()
{
    // 同じ id の定義が 2 つ（ファイル名順で先の方が残る）
    var report = new LoadReport();
    var blocks = new BlockRegistry();
    new ModLoader(blocks, new ItemRegistry(), report).LoadMods(TestPaths.ModsRootDuplicate);
    Assert.Single(report.Warnings);
}

[Fact]
public void ItemWithMissingBlock_IsSkippedWithWarning()
{
    var report = new LoadReport();
    var items = new ItemRegistry();
    new ModLoader(new BlockRegistry(), items, report).LoadMods(TestPaths.ModsRootDanglingItem);
    Assert.False(items.TryIdOf("bad:item", out _));
    Assert.NotEmpty(report.Warnings);
}
```

`TestPaths` は、テストデータの絶対パスを `AppContext.BaseDirectory` から求める小さな静的クラスにする。テストデータは `tests/Core.Tests/TestData/mods/` の下に、`base`、`bad`（broken.json と good.json）、`dup`（同じ ID の 2 ファイル）、`dangling`（存在しないブロックを指すアイテム）の 4 つを置く。

- [ ] **Step 2: 失敗を確認する**

Run: `dotnet test tests/Core.Tests --filter ModLoaderTests`
Expected: FAIL（型が未定義）

- [ ] **Step 3: 実装する**

`System.Text.Json` の `JsonDocument` で読み、型を一つずつ確認する（`JsonSerializer` の例外に頼らない）。ファイルの読込 IO エラーも `LoadReport` に記録する。mod フォルダは `Directory.GetDirectories` を名前順にソートして読む。ブロックを先に読み、アイテムはブロックの登録後に読んで `places_block` を解決する。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter ModLoaderTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Mods tests/Core.Tests/ModLoaderTests.cs tests/Core.Tests/TestData
git commit -m "feat(core): load block and item definitions from json mods with validation"
```

---

### Task 4: 状態機械の定義データと読込

**Files:**
- Create: `src/Core/Behavior/BehaviorDefinition.cs`
- Create: `src/Core/Behavior/Condition.cs`
- Create: `src/Core/Behavior/BehaviorJson.cs`
- Create: `tests/Core.Tests/BehaviorDefinitionTests.cs`
- Create: `tests/Core.Tests/TestData/mods/base/behaviors/door.json`
- Modify: `src/Core/Mods/ModLoader.cs`（`behaviors/*.json` を読む処理を追加。ブロックの `behavior` 項目で参照される）

**Interfaces:**
- Consumes: Task 3 の `ModLoader`、`LoadReport`
- Produces:
  - `record BehaviorDefinition(string Id, string Initial, IReadOnlyDictionary<string, StateDefinition> States)`
  - `record StateDefinition(string? Animation, int? Signal, IReadOnlyList<Transition> Transitions)` — `Signal` は状態が出す信号（0〜15、省略時は null）。
  - `record Transition(Condition When, string To)`
  - `abstract record Condition` — `TimerCondition(int Ticks)`、`SignalAtLeastCondition(int Level)`、`PlayerInteractCondition()`、`AllCondition(IReadOnlyList<Condition> Items)`、`AnyCondition(IReadOnlyList<Condition> Items)`。
  - `ModLoader` は `behaviors` を読み、ブロックの `behavior` 項目（任意の文字列 ID）を解決する。存在しない行動定義を指すブロックは、ブロックの `behavior` を null にして警告する（ブロック自体は残す）。
  - 検証: `initial` と遷移先 `to` が `states` に存在すること、`timer` は 1 以上、`signal_at_least` と `signal` は 0〜15。違反は定義ごと捨てて警告。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void Door_Loads_WithStatesAndTransitions()
{
    var report = new LoadReport();
    var blocks = new BlockRegistry();
    var behaviors = new BehaviorRegistry(); // Task 4 で作る辞書ラッパー
    new ModLoader(blocks, new ItemRegistry(), report, behaviors).LoadMods(TestPaths.ModsRoot);
    var door = behaviors.Get("base:door");
    Assert.Equal("closed", door.Initial);
    Assert.Equal(TypeOf<TimerCondition>(), door.States["opening"].Transitions[0].When.GetType()); // 実際は Assert.IsType を使う
}

[Fact]
public void TransitionToUnknownState_DropsDefinitionWithWarning()
{
    // TestData/mods/bad/behaviors/dangling.json（to が存在しない）
    var report = new LoadReport();
    var behaviors = new BehaviorRegistry();
    new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(TestPaths.ModsRootBadBehavior);
    Assert.False(behaviors.TryGet("bad:dangling", out _));
    Assert.NotEmpty(report.Warnings);
}

[Fact]
public void SignalOutOfRange_DropsDefinition()
{
    // signal_at_least が 16 の定義は捨てる
}
```

`BehaviorRegistry`（`TryGet(string, out BehaviorDefinition)`、`Get(string)`、`Register`）を同じ `Behavior` フォルダに作る。`SignalOutOfRange` のテストは、テストデータ `bad/behaviors/signal16.json` を置き、実際のアサーションを書く（`TryGet` が false、警告が 1 件以上）。`door.json` は上の例と同じ内容にする。`Assert.IsType<TimerCondition>(...)` を使う。

- [ ] **Step 2: 失敗を確認する**

Run: `dotnet test tests/Core.Tests --filter BehaviorDefinitionTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

条件は JSON の 1 つのキーで種類を決める（`timer`、`signal_at_least`、`player_interact`、`all`、`any`）。複数のキーが同時にあれば警告して定義を捨てる。

- [ ] **Step 4: テストが通ることを確認し、コミットする**

Run: `dotnet test tests/Core.Tests`
Expected: PASS

```bash
git add src/Core/Behavior src/Core/Mods tests/Core.Tests/BehaviorDefinitionTests.cs tests/Core.Tests/TestData
git commit -m "feat(core): load behavior state machines from json with validation"
```

---

### Task 5: ブロックごとの動きの状態（保存対象）

**Files:**
- Create: `src/Core/Behavior/BlockBehaviorState.cs`
- Modify: `src/Core/World/Chunk.cs`（ブロックごとの状態を保持する辞書を追加）
- Create: `tests/Core.Tests/BlockBehaviorStateTests.cs`

**Interfaces:**
- Consumes: Task 4 の `BehaviorDefinition`
- Produces:
  - `readonly record struct BlockBehaviorState(string CurrentState, int TicksInState, bool InteractPending, int ReceivedSignal)`
  - `Chunk` に `IDictionary<int, BlockBehaviorState> BehaviorStates`（キーはチャンク内のインデックス、Task 2 のブロック配列と同じ式）。
  - `Chunk.GetBehaviorState(int lx, int y, int lz)` と `SetBehaviorState(int lx, int y, int lz, BlockBehaviorState)`。
- 保存（Task 6）で使う。ここでは辞書の保持と取得だけを作る。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void SetAndGetBehaviorState_RoundTrips()
{
    var chunk = new Chunk(new ChunkPos(0, 0));
    chunk.SetBehaviorState(3, 20, 7, new BlockBehaviorState("open", 5, false, 0));
    var s = chunk.GetBehaviorState(3, 20, 7);
    Assert.NotNull(s);
    Assert.Equal("open", s!.Value.CurrentState);
    Assert.Equal(5, s.Value.TicksInState);
}

[Fact]
public void NoStateStored_ReturnsNull()
{
    var chunk = new Chunk(new ChunkPos(0, 0));
    Assert.Null(chunk.GetBehaviorState(0, 0, 0));
}
```

- [ ] **Step 2: 失敗を確認する → Step 3: 実装する → Step 4: 通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter BlockBehaviorStateTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Behavior/BlockBehaviorState.cs src/Core/World/Chunk.cs tests/Core.Tests/BlockBehaviorStateTests.cs
git commit -m "feat(core): store per-block behavior state in chunks"
```

---

### Task 6: 動きの状態の保存と読込（チャンク形式 v2）

**Files:**
- Modify: `src/Core/Storage/ChunkSerializer.cs`（バージョン 2 を書く。バージョン 1 も読める）
- Modify: `tests/Core.Tests/StorageTests.cs`

**Interfaces:**
- Consumes: Task 5 の `Chunk.BehaviorStates`、`BlockBehaviorState`
- Produces: 形式の変更。バージョン 2 では、ブロック配列の後に、動きの状態の件数（int）と、各状態（インデックス int、状態名の長さ付き UTF-8 文字列、`TicksInState` int、`InteractPending` byte、`ReceivedSignal` byte）を書く。
- 状態名は文字列で書く（保存データに数値 ID を残さない）。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void BehaviorState_SurvivesRoundTrip()
{
    var reg = new BlockRegistry();
    var ser = new ChunkSerializer();
    var chunk = new Chunk(new ChunkPos(1, 1));
    chunk.SetBehaviorState(2, 10, 2, new BlockBehaviorState("opening", 7, true, 9));
    var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, 1), reg);
    var s = result.Chunk!.GetBehaviorState(2, 10, 2)!.Value;
    Assert.Equal("opening", s.CurrentState);
    Assert.Equal(7, s.TicksInState);
    Assert.True(s.InteractPending);
    Assert.Equal(9, s.ReceivedSignal);
}

[Fact]
public void Version1File_StillLoads()
{
    // バージョン 1 のバイト列（Task 5 の旧形式で作ったもの）を読み、ブロックが読めることを確認する。
    // テストデータ tests/Core.Tests/TestData/chunk_v1.bin を使う。
}
```

- [ ] **Step 2: 失敗を確認する → Step 3: 実装する → Step 4: 通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter StorageTests`
Expected: PASS（既存の 4 件も含む）

- [ ] **Step 5: コミット**

```bash
git add src/Core/Storage tests/Core.Tests/StorageTests.cs tests/Core.Tests/TestData
git commit -m "feat(core): persist block behavior state (chunk format v2)"
```

---

### Task 7: 信号の伝播と状態機械のティック

**Files:**
- Create: `src/Core/Behavior/SignalCalculator.cs`
- Create: `src/Core/Behavior/BehaviorEngine.cs`
- Create: `src/Core/Behavior/ActiveBehaviorSet.cs`
- Create: `tests/Core.Tests/BehaviorEngineTests.cs`

**Interfaces:**
- Consumes: Task 4 の `BehaviorDefinition`、`Condition` 各種、Task 5 の `BlockBehaviorState`、Task 2 の `World`
- Produces:
  - `class ActiveBehaviorSet` — `void Add(WorldPos)`、`void Remove(WorldPos)`、`IReadOnlyCollection<WorldPos> Positions`。動きを持つブロックだけを登録する。全走査を避けるため。
  - `static class SignalCalculator` — `int ReceivedAt(World world, WorldPos pos, Func<WorldPos, int> emittedAt)`。隣接 6 面（自分は含まない）の信号の最大値を返す。隣が未読込なら 0。
  - `class BehaviorEngine` — `BehaviorEngine(World world, IReadOnlyDictionary<ushort, BehaviorDefinition> behaviorByBlock, ActiveBehaviorSet active)`、`void Tick()`、`void Interact(WorldPos pos)`（次のティックの `player_interact` に使う）。
  - 1 ティックの処理: 全アクティブブロックについて、(1) 受信信号を求める、(2) `TicksInState` を 1 増やす、(3) 遷移を上から評価し、最初に満たされたものへ 1 回だけ遷移する（`TicksInState` を 0 に戻す）、(4) `InteractPending` を消す。信号の出力は、今の状態の `Signal`（無ければ 0）。
  - `Signal` を持つ状態に入ったら、そのブロックの出力が変わる。隣の受信信号は次のティックで反映される。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void TimerTransition_FiresAfterTicks_OnceEachTick()
{
    // 状態 "opening"（timer 20 で "open"）に置いたブロックを 19 ティックでは遷移せず、20 ティックで遷移する
    // 実際のコードは BehaviorDefinition を直接組み立てて使う
    // Assert: 19 回目の Tick 後は CurrentState == "opening"、20 回目の後は "open"
}

[Fact]
public void InteractTransition_FiresOnlyOnNextTick()
{
    // "closed" で Interact(pos) → Tick() 1 回で "opening" に入る。Interact なしの Tick では遷移しない
}

[Fact]
public void TwoTransitionsSatisfied_OnlyFirstFiresInOneTick()
{
    // 同時に満たす 2 つの遷移のうち、上の 1 つだけが 1 ティックで採られる
}

[Fact]
public void SignalFromAnyOfSixNeighbors_IsReceived()
{
    // 上下左右前後のそれぞれで信号 5 を出すと、中心の ReceivedAt が 5 になる（6 回に分けて検証）
    // 自分自身の出力は含まれない（中心の信号 15 では ReceivedAt が 0）
}
```

各テストは、テスト用のワールドに必要なチャンク（`new Chunk(new ChunkPos(0,0))`）を追加し、`BlockRegistry` に行動を持つブロックを登録して組み立てる。`Assert` は具体的な状態名と数値で書く。

- [ ] **Step 2: 失敗を確認する → Step 3: 実装する → Step 4: 通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter BehaviorEngineTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Behavior tests/Core.Tests/BehaviorEngineTests.cs
git commit -m "feat(core): tick behavior state machines with signal propagation"
```

---

### Task 8: 動きの登録と既存の TickScheduler への接続

**Files:**
- Modify: `src/Core/Ticking/TickScheduler.cs`（全走査をやめ、`BehaviorEngine` を毎ティック呼ぶ。既存の `IBlockTicker` は残す）
- Modify: `src/Core/World/World.cs`（ブロックを置いたとき、動きを持つブロックなら `ActiveBehaviorSet` に登録。壊したら外す。`ActiveBehaviorSet` は `World` の外から渡す）
- Create: `tests/Core.Tests/BehaviorWiringTests.cs`

**Interfaces:**
- Consumes: Task 7 の `BehaviorEngine`、`ActiveBehaviorSet`、Task 2 の `World`
- Produces: `TickScheduler` のコンストラクタに `BehaviorEngine? engine = null` を追加。`null` なら動きは走らない。
- 注意: `World.SetBlock` の中で動きの登録を行うのは、`SetBlock` が唯一の編集経路であるため（既存の設計）。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void PlacingDoorBlock_RegistersItInActiveSet()
{
    // SetBlock で behavior を持つブロックを置くと、ActiveBehaviorSet.Positions に入る
    // 壊す（Air にする）と外れる
}

[Fact]
public void Scheduler_AdvancesDoorThroughStates()
{
    // TickScheduler（engine あり）を 20 ティック進めると、ドアは "opening" から "open" へ遷移する
}
```

- [ ] **Step 2〜5: 失敗確認 → 実装 → 通過確認（`dotnet test tests/Core.Tests` 全件）→ コミット**

```bash
git add src/Core/Ticking src/Core/World/World.cs tests/Core.Tests/BehaviorWiringTests.cs
git commit -m "feat(core): wire behavior engine into the tick scheduler and world edits"
```

---

### Task 9: キーフレームアニメーションの定義と読込（Core）

**Files:**
- Create: `src/Core/Animation/AnimationDefinition.cs`
- Create: `src/Core/Animation/AnimationJson.cs`
- Modify: `src/Core/Mods/ModLoader.cs`（`animations/*.json` を読む）
- Create: `tests/Core.Tests/AnimationDefinitionTests.cs`
- Create: `tests/Core.Tests/TestData/mods/base/animations/door_open.json`

**Interfaces:**
- Consumes: Task 3 の `ModLoader`、`LoadReport`
- Produces:
  - `record AnimationDefinition(string Id, float Duration, bool Loop, IReadOnlyList<Keyframe> Keyframes)`
  - `readonly record struct Keyframe(float Time, Vec3 Position, Vec3 Rotation, Vec3 Scale)`（回転は度数、`Vec3` は Task 7 の既存型）
  - `class AnimationRegistry` — `Register`、`TryGet(string id, out AnimationDefinition)`。
  - JSON 形式: `{ "id": "base:door_open", "duration": 1.0, "loop": false, "keyframes": [ { "time": 0.0, "rotation": [0,0,0] }, { "time": 1.0, "rotation": [0,90,0] } ] }`。`position` と `scale` は省略時 (0,0,0) と (1,1,1)。
  - 検証: `keyframes` は time の昇順で、先頭が 0、末尾が `duration` と一致。違反は定義ごと捨てて警告。
  - `BehaviorDefinition` の状態の `animation` 名を、読込後に `AnimationRegistry` で解決する。存在しない場合はその状態の `animation` を null にして警告。

- [ ] **Step 1〜5**: 上と同じ流れ（テストは検証の各ケースと、`door_open` の読込を REAL アサーションで書く。通過後コミット `feat(core): load keyframe animations from json`）。

---

### Task 10: Godot 層でのアニメーション再生（最小版）

**Files:**
- Create: `src/Godot/AnimatedBlockNode.cs`
- Create: `src/Godot/AnimationPlayer.cs`（キーフレームの補間だけを行う。Godot 型を使うが計算は `AnimationDefinition` から）
- Modify: `src/Core/Rendering/ChunkMesher.cs`（アニメーションを持つブロックの面は出力しない。アニメーション中のブロックは `AnimatedBlockNode` が描く）
- Modify: `src/Godot/Main.cs`（`AnimatedBlockNode` を、`ActiveBehaviorSet` の位置ごとに作る。状態が変わったら再生するアニメーションを切り替える）
- Create: `tests/Core.Tests/ChunkMesherAnimatedTests.cs`

**Interfaces:**
- Consumes: Task 9 の `AnimationDefinition`、Task 7 の `ActiveBehaviorSet`、`BehaviorEngine` の状態
- Produces:
  - Core: `ChunkMesher` に `IReadOnlySet<ushort> AnimatedBlockIds` を渡せるオーバーロード。その ID のブロックは面を出さない。
  - Godot: `AnimatedBlockNode : Node3D` — `void Play(AnimationDefinition def)`、`void _Process(double delta)` で時刻を進め、`AnimationPlayer` の補間結果を `Transform3D` に反映する。
- 注意: 描画の詳細（見た目、色）は最小限でよい。手動確認は NOT RUN として報告する。

- [ ] **Step 1: Core の失敗するテストを書く**: アニメーション対象のブロックの面が 0 枚になることを確認する（`ChunkMesherAnimatedTests`）。
- [ ] **Step 2〜4**: 失敗確認 → 実装 → `dotnet test tests/Core.Tests` 全件 PASS と、`dotnet build` 成功を確認する。
- [ ] **Step 5**: Godot 側の補間は `AnimationPlayer` に分離し、Core のテストで補間値（例: time 0.5 で rotation Y が 45）を REAL アサーションで確認する。コミット: `feat: play keyframe animations for animated blocks`

---

### Task 11: 本体のサンプル mod と起動時の読込（統合）

**Files:**
- Create: `mods/base/blocks/stone.json`、`mods/base/blocks/grass.json`、`mods/base/blocks/door.json`
- Create: `mods/base/items/stone_item.json`、`mods/base/items/door_item.json`
- Create: `mods/base/behaviors/door.json`（設計書 2.4 の例と同じ）
- Create: `mods/base/animations/door_open.json`、`mods/base/animations/door_close.json`
- Modify: `src/Godot/Main.cs`（起動時に `ModLoader.LoadMods("res://mods")` の実パスを渡し、ハードコードのブロック登録を置き換える。読込の警告は `GD.PushWarning` で出す）
- Modify: `src/Core/Generation/FlatTerrainGenerator.cs`（`base:stone` と `base:grass` は、読込済みのレジストリから ID を引く。ハードコードの登録を消す。R17 の登録は、この変更で不要になる）

**Interfaces:**
- Consumes: Task 3〜10 のすべて
- Produces: 起動時に `mods/` を読み、警告を出し、ゲームが動く。
- 注意: `res://mods` は Godot の実パスへ変換して渡す（`ProjectSettings.GlobalizePath`）。

- [ ] **Step 1: 失敗するテスト（Core 側）**: `mods/` 実データを読んで、`base:door` が状態機械として読まれ、`base:door_open` のアニメーションが解決されることを確認する（`ModLoaderRealDataTests`）。
- [ ] **Step 2〜4**: 失敗確認 → 実データ作成 → `dotnet test tests/Core.Tests` 全件 PASS。
- [ ] **Step 5**: `dotnet build` が成功し、ヘッドレスでメインシーンを `--quit-after 300` で動かしてエラーが出ないことを確認する（前回と同じ手順、Godot は `/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64`）。コミット: `feat: ship base mod with door behavior and load mods at startup`

---

## Self-Review（作成者による確認）

- **仕様の網羅**: 設計書 2.1（ID 方式）→ Task 1, 2。2.2（アイテム）→ Task 2, 3。2.3（JSON）→ Task 3, 4, 9, 11。2.4（状態機械、信号、アニメーション）→ Task 4, 5, 6, 7, 8, 9, 10。2.5（C# 逃げ道）は本フェーズでは扱わない（設計書 4 章の範囲外ではないが、拡張点の登録 API は後続フェーズで作る。今回は `IBlockBehavior` のインターフェースを作らないことを明記する）。2.6（mod フォルダ）→ Task 3, 11。
- **型の整合**: `BehaviorRegistry` は Task 4 で定義し、Task 4 のテストで使う。`ModLoader` のコンストラクタは Task 3 で `(BlockRegistry, ItemRegistry, LoadReport)`、Task 4 で `BehaviorRegistry` を追加する。Task 4 の Step 1 の例は 4 引数で書いており、Task 3 の 3 引数と食い違う。Task 4 の実装で 4 引数のオーバーロードを追加し、3 引数版は残すこと。Task 9 のアニメーション解決は `ModLoader` に `AnimationRegistry` を追加する形になるため、同様にオーバーロードで対応する。
- **Review Focus**: 1 は Task 3 の BrokenJson テスト、2 は Task 3 の ItemWithMissingBlock と Task 4 の TransitionToUnknownState、3 は Task 3 の DuplicateId、4 は Task 6 の BehaviorState_SurvivesRoundTrip、5 は Task 7 の SignalFromAnyOfSixNeighbors。
- **プレースホルダ**: Task 8〜11 の一部の Step は、テストの中身を「実装時に書く」と書いている。実装者は Task 7 と同じ形式で、具体的な値のアサーションを書くこと（空のテストは不可）。

---

## 実行方法

この計画は、ユーザー指示（「好きに決めてくれ」）により、**Subagent-driven** で実行します。ブランチは `ccr-59a6814a-w3dcsv` のまま進め、統合（マージや PR）はユーザーの指示があるまで行いません。
