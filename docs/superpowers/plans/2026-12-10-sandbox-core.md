# サンドボックス共通基盤 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Godot 4 + C# で、無限に広がるボクセル地形を生成・表示・編集・保存できる共通基盤を作る。

**Architecture:** データと計算はすべて Godot 非依存の `Core`（純粋な C#）に置き、xUnit で検証する。`Godot` 層は Core のデータを `ArrayMesh` や入力に変換するだけにする。チャンク単位で読み込み・生成・メッシュ化・保存を行い、編集は `World.SetBlock` を唯一の経路とする。

**Tech Stack:** Godot 4.x（C# / .NET 8）、xUnit、System.IO.Compression（GZip）

**Spec:** `docs/superpowers/specs/2026-12-10-sandbox-core-design.md`

## Global Constraints

- 実行環境は Godot 4.x + C#（.NET）。GDScript は使わない。
- `src/Core` は `Godot` の名前空間を一切参照しない。
- チャンクは 16 × 256 × 16 ブロック。高さ範囲は y = 0〜255。
- ブロック ID は `ushort`。ID 0 は必ず Air。
- 保存時のブロックは ID ではなく名前（例: `base:stone`）で書く。
- 読込半径の初期値は 8 チャンク。ティックは 20 回/秒（固定間隔）。
- テストは xUnit。`tests/Core.Tests` に置き、`Godot` を起動せずに実行できること。
- 識別子は英語、コメントと設計文書は日本語。
- 各タスクの終わりに必ずコミットする。

## Review Focus

1. **負の座標がチャンク境界をまたぐ**: `x = -1` は chunk `-1`、local `15` になること。`x = -16` も chunk `-1` になること。
2. **壊れたチャンクファイルの読込**: 途中で切れたファイルや不正なヘッダは例外で落ちず、ファイルを削除せず警告として返すこと。
3. **保存中の異常終了**: 書き込み途中で失敗しても、既存のチャンクファイルが壊れていないこと。
4. **未知のブロック名を含む保存データ**: 削除されたモッドのブロック名は Air として読み込み、他のブロックは正しく読めること。
5. **チャンク境界での編集**: 境界のブロックを壊すと、隣のチャンクも再メッシュ要求を受けること。

---

### Task 1: 座標型とソリューション構成

**Files:**
- Create: `project.godot`
- Create: `src/Core/Core.csproj`
- Create: `src/Core/WorldPos.cs`
- Create: `src/Core/ChunkPos.cs`
- Create: `tests/Core.Tests/Core.Tests.csproj`
- Create: `tests/Core.Tests/CoordinateTests.cs`
- Create: `.gitignore`

**Interfaces:**
- Consumes: なし
- Produces:
  - `readonly record struct WorldPos(int X, int Y, int Z)` — `ChunkPos Chunk`、`int LocalX`、`int LocalZ` を持つ
  - `readonly record struct ChunkPos(int CX, int CZ)` — `static ChunkPos FromWorld(WorldPos)`、`WorldPos ToWorldOrigin()`
  - 定数 `Chunk.SizeX = 16`、`Chunk.SizeY = 256`、`Chunk.SizeZ = 16` は Task 3 で `Chunk` に定義する。Task 1 では `WorldPos` 内に `internal const int ChunkSize = 16;` を置き、Task 3 で参照する。

- [ ] **Step 1: 座標の失敗するテストを書く**

`tests/Core.Tests/CoordinateTests.cs`:

```csharp
[Theory]
[InlineData(0, 0, 0)]
[InlineData(15, 0, 15)]
[InlineData(16, 1, 1)]
[InlineData(-1, -1, -1)]
[InlineData(-16, -1, -1)]
[InlineData(-17, -2, -2)]
public void FromWorld_UsesFloorDivision(int x, int z, int expectedChunk)
{
    var chunk = ChunkPos.FromWorld(new WorldPos(x, 0, z));
    Assert.Equal(expectedChunk, chunk.CX);
}

[Fact]
public void LocalCoordinates_AreAlwaysWithinChunk()
{
    var pos = new WorldPos(-1, 5, -1);
    Assert.Equal(15, pos.LocalX);
    Assert.Equal(15, pos.LocalZ);
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests`
Expected: FAIL（`WorldPos` などが未定義）

- [ ] **Step 3: `WorldPos` と `ChunkPos` を実装する**

`src/Core/WorldPos.cs` と `src/Core/ChunkPos.cs` に上の Interfaces どおりに実装する。
負の値の割り算は `Math.DivRem` ではなく、`Math.Floor` 相当の整数演算（`(x >> 4)` が使える）を使う。
`LocalX` は `x & 15` で求める。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add project.godot src/Core tests/Core.Tests .gitignore
git commit -m "feat(core): add world and chunk coordinate types"
```

---

### Task 2: ブロック定義とレジストリ

**Files:**
- Create: `src/Core/Blocks/BlockDefinition.cs`
- Create: `src/Core/Blocks/BlockRegistry.cs`
- Create: `tests/Core.Tests/BlockRegistryTests.cs`

**Interfaces:**
- Consumes: Task 1 のなし（独立）
- Produces:
  - `record BlockDefinition(string Name, bool IsOpaque, Color32 Color)` — `Color32` は Core 内の `readonly record struct Color32(byte R, byte G, byte B)` として定義する（Godot の Color に依存しないため）。
  - `class BlockRegistry` — `ushort Register(BlockDefinition def)`、`ushort IdOf(string name)`（未登録なら例外）、`BlockDefinition Get(ushort id)`、`bool TryIdOf(string name, out ushort id)`
  - 規約: 生成時に `base:air`（ID 0、IsOpaque=false）を自動登録する。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void AirIsAlwaysIdZero()
{
    var reg = new BlockRegistry();
    Assert.Equal((ushort)0, reg.IdOf("base:air"));
    Assert.False(reg.Get(0).IsOpaque);
}

[Fact]
public void RegisterDuplicateName_Throws()
{
    var reg = new BlockRegistry();
    reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
    Assert.Throws<InvalidOperationException>(() =>
        reg.Register(new BlockDefinition("base:stone", true, new Color32(0, 0, 0))));
}

[Fact]
public void TryIdOf_UnknownName_ReturnsFalse()
{
    var reg = new BlockRegistry();
    Assert.False(reg.TryIdOf("base:unknown", out _));
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter BlockRegistryTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

`BlockRegistry` は `List<BlockDefinition>` と `Dictionary<string, ushort>` を持つ。ID は登録順に 0 から振る。ID の上限（`ushort.MaxValue`）を超えたら例外。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter BlockRegistryTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Blocks tests/Core.Tests/BlockRegistryTests.cs
git commit -m "feat(core): add block definitions and registry"
```

---

### Task 3: チャンクとワールド（ブロックの読み書き）

**Files:**
- Create: `src/Core/World/Chunk.cs`
- Create: `src/Core/World/ChunkState.cs`
- Create: `src/Core/World/World.cs`
- Create: `tests/Core.Tests/WorldTests.cs`

**Interfaces:**
- Consumes: `WorldPos`、`ChunkPos`（Task 1）、`BlockRegistry`（Task 2）
- Produces:
  - `enum ChunkState { Empty, Generated, MeshDirty, SaveDirty, Clean }`（`Empty` は未生成。`MeshDirty` と `SaveDirty` はフラグとして扱い、同時に立ちうる）
  - `class Chunk` — `ChunkPos Pos`、`ushort Get(int lx, int y, int lz)`、`void Set(int lx, int y, int lz, ushort id)`、`ChunkState State`、`bool MeshDirty`、`bool SaveDirty`。配列は `ushort[16 * 256 * 16]`（インデックスは `(y * 16 + lz) * 16 + lx` とする）。
  - `class World` — `World(BlockRegistry registry)`、`ushort GetBlock(WorldPos p)`（未読込チャンクは Air）、`void SetBlock(WorldPos p, ushort id)`（対象チャンクの `MeshDirty` と `SaveDirty` を立てる。境界のブロックなら隣のチャンクの `MeshDirty` も立てる）、`Chunk? GetChunk(ChunkPos)`、`void AddChunk(Chunk)`、`bool RemoveChunk(ChunkPos)`、`IEnumerable<Chunk> LoadedChunks`
  - 範囲外（y < 0 or y > 255）の `SetBlock` は例外。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void SetBlock_OnBorder_MarksNeighborMeshDirty()
{
    var reg = new BlockRegistry();
    var stone = reg.Register(new BlockDefinition("base:stone", true, default));
    var world = new World(reg);
    world.AddChunk(new Chunk(new ChunkPos(0, 0)));
    world.AddChunk(new Chunk(new ChunkPos(-1, 0)));
    world.GetChunk(new ChunkPos(-1, 0))!.MeshDirty = false;

    world.SetBlock(new WorldPos(0, 10, 5), stone); // 境界 x=0 は隣の chunk(-1,0) にも影響
    Assert.True(world.GetChunk(new ChunkPos(-1, 0))!.MeshDirty);
}

[Fact]
public void GetBlock_UnloadedChunk_ReturnsAir()
{
    var world = new World(new BlockRegistry());
    Assert.Equal((ushort)0, world.GetBlock(new WorldPos(100, 10, 100)));
}

[Fact]
public void SetBlock_OutOfHeight_Throws()
{
    var world = new World(new BlockRegistry());
    world.AddChunk(new Chunk(new ChunkPos(0, 0)));
    Assert.Throws<ArgumentOutOfRangeException>(() => world.SetBlock(new WorldPos(0, 256, 0), 1));
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter WorldTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

`SetBlock` は、ローカル座標が 0 または 15 のとき、対応する隣接チャンク（`ChunkPos` を ±1）が読み込まれていれば、その `MeshDirty` も立てる。隣が読み込まれていない場合は何もしない。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter WorldTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/World tests/Core.Tests/WorldTests.cs
git commit -m "feat(core): add chunk and world block access with dirty tracking"
```

---

### Task 4: チャンク管理と平地の生成

**Files:**
- Create: `src/Core/World/IWorldGenerator.cs`
- Create: `src/Core/Generation/FlatTerrainGenerator.cs`
- Create: `src/Core/World/ChunkManager.cs`
- Create: `tests/Core.Tests/ChunkManagerTests.cs`

**Interfaces:**
- Consumes: Task 3 の `World`、`Chunk`、`ChunkPos`
- Produces:
  - `interface IWorldGenerator { Chunk Generate(ChunkPos pos, long seed); }`
  - `class FlatTerrainGenerator : IWorldGenerator` — コンストラクタ `(BlockRegistry registry, int surfaceY)`。y < surfaceY を `base:stone`、y == surfaceY を `base:grass`、それ以上は Air。
  - `class ChunkManager` — コンストラクタ `(World world, IWorldGenerator generator, long seed, int loadRadius)`（既定 8）、`void Update(ChunkPos center, int maxGeneratePerFrame)`。半径外のチャンクは `RemoveChunk` する（`SaveDirty` のものは解放前に `OnUnloading` イベントで通知する）。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void Update_LoadsChunksWithinRadius()
{
    var reg = new BlockRegistry();
    var world = new World(reg);
    var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60), seed: 1, loadRadius: 2);
    mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 100);
    Assert.NotNull(world.GetChunk(new ChunkPos(2, 2)));
    Assert.Null(world.GetChunk(new ChunkPos(3, 0)));
}

[Fact]
public void Update_RespectsPerFrameBudget()
{
    var reg = new BlockRegistry();
    var world = new World(reg);
    var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 60), seed: 1, loadRadius: 2);
    mgr.Update(new ChunkPos(0, 0), maxGeneratePerFrame: 3);
    Assert.Equal(3, world.LoadedChunks.Count());
}

[Fact]
public void Generator_IsDeterministic()
{
    var reg = new BlockRegistry();
    var gen = new FlatTerrainGenerator(reg, 60);
    var a = gen.Generate(new ChunkPos(4, -2), 1);
    var b = gen.Generate(new ChunkPos(4, -2), 1);
    Assert.Equal(a.Get(3, 60, 3), b.Get(3, 60, 3));
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter ChunkManagerTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

`Update` は、中心から半径内で未読込のチャンクを、近い順に `maxGeneratePerFrame` 個まで生成して `World.AddChunk` する。その後、半径外のチャンクを解放する。`FlatTerrainGenerator` は乱数を使わないため、シードは受け取るだけでよい。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter ChunkManagerTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/World src/Core/Generation tests/Core.Tests/ChunkManagerTests.cs
git commit -m "feat(core): add chunk manager and flat terrain generator"
```

---

### Task 5: 保存と読込（原子的書き込み、破損への対応）

**Files:**
- Create: `src/Core/Storage/ChunkSerializer.cs`
- Create: `src/Core/Storage/WorldSaveService.cs`
- Create: `tests/Core.Tests/StorageTests.cs`

**Interfaces:**
- Consumes: Task 3 の `Chunk`、Task 2 の `BlockRegistry`
- Produces:
  - `class ChunkSerializer` — `byte[] Serialize(Chunk chunk, BlockRegistry registry)`、`LoadResult Deserialize(byte[] data, ChunkPos expected, BlockRegistry registry)`
  - `readonly record struct LoadResult(Chunk? Chunk, IReadOnlyList<string> Warnings, bool Corrupt)`
  - 形式: ヘッダ（マジック `SBCH`、バージョン 1 の `byte`、CX と CZ の `int`）、ブロック名の辞書（件数と各名前）、GZip で圧縮したブロック配列（ID を辞書のインデックスで書く）。
  - `class WorldSaveService` — `WorldSaveService(string rootDir)`、`void SaveChunk(Chunk, BlockRegistry)`（一時ファイルに書いてから `File.Move(..., overwrite: true)`）、`LoadResult LoadChunk(ChunkPos, BlockRegistry)`（ファイルが無ければ `Chunk` は null）。破損時もファイルは削除しない。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void RoundTrip_PreservesBlocks()
{
    var reg = new BlockRegistry();
    var stone = reg.Register(new BlockDefinition("base:stone", true, default));
    var chunk = new Chunk(new ChunkPos(1, -1));
    chunk.Set(3, 20, 7, stone);

    var ser = new ChunkSerializer();
    var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, -1), reg);
    Assert.False(result.Corrupt);
    Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
}

[Fact]
public void TruncatedFile_IsReportedAsCorrupt_NotThrown()
{
    var reg = new BlockRegistry();
    var ser = new ChunkSerializer();
    var bytes = ser.Serialize(new Chunk(new ChunkPos(0, 0)), reg);
    var result = ser.Deserialize(bytes[..10], new ChunkPos(0, 0), reg);
    Assert.True(result.Corrupt);
    Assert.Null(result.Chunk);
}

[Fact]
public void UnknownBlockName_LoadsAsAirWithWarning()
{
    // 保存時は "mod:gone" を使い、読込時の登録には含めない
    var saveReg = new BlockRegistry();
    var gone = saveReg.Register(new BlockDefinition("mod:gone", true, default));
    var chunk = new Chunk(new ChunkPos(0, 0));
    chunk.Set(0, 0, 0, gone);
    var ser = new ChunkSerializer();
    var bytes = ser.Serialize(chunk, saveReg);

    var loadReg = new BlockRegistry();
    var result = ser.Deserialize(bytes, new ChunkPos(0, 0), loadReg);
    Assert.False(result.Corrupt);
    Assert.Equal((ushort)0, result.Chunk!.Get(0, 0, 0));
    Assert.Single(result.Warnings);
}

[Fact]
public void SaveChunk_FailureMidWrite_KeepsPreviousFile()
{
    // 一時ファイルの書込を途中で失敗させ、元のファイルが残ることを確認する
    // 実装: WorldSaveService に書込フックを注入できる内部コンストラクタを用意する
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter StorageTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

`Deserialize` は全体を `try` で囲み、読めない場合は `Corrupt = true` と `Chunk = null` を返す。例外を外へ投げない。
`SaveChunk` は `path + ".tmp"` に書き、成功したら `File.Move(tmp, path, overwrite: true)`。失敗時は `.tmp` を消し、例外を呼び出し元へ返す。
最後のテストは、書込フックを注入できる内部コンストラクタ（`Func<Stream, Task>` など）で失敗を起こして実装する。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter StorageTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Storage tests/Core.Tests/StorageTests.cs
git commit -m "feat(core): add chunk serialization with atomic save and corruption handling"
```

---

### Task 6: ティックの仕組み

**Files:**
- Create: `src/Core/Ticking/IBlockTicker.cs`
- Create: `src/Core/Ticking/TickScheduler.cs`
- Create: `tests/Core.Tests/TickSchedulerTests.cs`

**Interfaces:**
- Consumes: Task 3 の `World`
- Produces:
  - `interface IBlockTicker { void Tick(World world, WorldPos pos, ushort id); }`
  - `class TickScheduler` — コンストラクタ `(World world, BlockRegistry registry, int ticksPerSecond = 20)`、`void Advance(double deltaSeconds)`、`void RegisterTicker(ushort blockId, IBlockTicker ticker)`、`long TickCount { get; }`
  - 読み込み中のチャンクのブロックのみを対象にする。1 ティックで全ブロックを走査するのは避け、後の最適化（ランダムティック）は今回の範囲外。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void Advance_RunsFixedNumberOfTicks()
{
    var reg = new BlockRegistry();
    var sched = new TickScheduler(new World(reg), reg, ticksPerSecond: 20);
    sched.Advance(0.5);
    Assert.Equal(10, sched.TickCount);
}

[Fact]
public void Advance_CarriesRemainderBetweenCalls()
{
    var reg = new BlockRegistry();
    var sched = new TickScheduler(new World(reg), reg, ticksPerSecond: 20);
    sched.Advance(0.03);
    sched.Advance(0.03);
    Assert.Equal(1, sched.TickCount);
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter TickSchedulerTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

`Advance` は内部の蓄積時間に `deltaSeconds` を足し、`1.0 / ticksPerSecond` ごとに 1 ティック進める。1 回の `Advance` で進めるティック数の上限（例: 10）を設け、描画が極端に遅れても追いつき続けないようにする。ティック内ではチャンクを列挙し、登録された `blockId` のブロックに対して `IBlockTicker.Tick` を呼ぶ。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter TickSchedulerTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Ticking tests/Core.Tests/TickSchedulerTests.cs
git commit -m "feat(core): add fixed-step tick scheduler and block ticker interface"
```

---

### Task 7: メッシュデータ生成（隣接面カリング）

**Files:**
- Create: `src/Core/Rendering/MeshData.cs`
- Create: `src/Core/Rendering/ChunkMesher.cs`
- Create: `tests/Core.Tests/ChunkMesherTests.cs`

**Interfaces:**
- Consumes: Task 3 の `World`、`Chunk`、Task 2 の `BlockRegistry`
- Produces:
  - `class MeshData` — `List<Vector3>`（Core 独自の `readonly record struct Vec3(float X, float Y, float Z)` を使う）、`List<Color32>` 相当の頂点色、`List<int>` インデックス。
  - `class ChunkMesher` — `MeshData Build(World world, ChunkPos pos, BlockRegistry registry)`。境界の隣接チャンクが未読込の場合は、その面を描く。

**設計上の判断（計画での決定）:** 設計書では `ChunkMesher` を `Godot` 層に置いたが、面の生成ロジックは純粋なデータなので `Core` に置く。`Godot` 層は `MeshData` を `ArrayMesh` に変換するだけにする。これにより面カリングをテストできる。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void SingleBlock_EmitsSixFaces()
{
    var reg = new BlockRegistry();
    var stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 2, 3)));
    var world = new World(reg);
    var chunk = new Chunk(new ChunkPos(0, 0));
    chunk.Set(5, 5, 5, stone);
    world.AddChunk(chunk);

    var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
    Assert.Equal(6 * 4, mesh.Vertices.Count);
    Assert.Equal(6 * 6, mesh.Indices.Count);
}

[Fact]
public void TwoAdjacentOpaqueBlocks_HideSharedFaces()
{
    var reg = new BlockRegistry();
    var stone = reg.Register(new BlockDefinition("base:stone", true, default));
    var world = new World(reg);
    var chunk = new Chunk(new ChunkPos(0, 0));
    chunk.Set(5, 5, 5, stone);
    chunk.Set(6, 5, 5, stone);
    world.AddChunk(chunk);

    var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
    Assert.Equal(10 * 4, mesh.Vertices.Count); // 6 + 6 - 2 面
}

[Fact]
public void BorderFace_WithUnloadedNeighbor_IsDrawn()
{
    var reg = new BlockRegistry();
    var stone = reg.Register(new BlockDefinition("base:stone", true, default));
    var world = new World(reg);
    var chunk = new Chunk(new ChunkPos(0, 0));
    chunk.Set(0, 5, 5, stone); // x=0 の面は隣 (-1,0) が未読込なので描く
    world.AddChunk(chunk);

    var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);
    Assert.Equal(6 * 4, mesh.Vertices.Count);
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter ChunkMesherTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

各ブロックの 6 面について、隣のブロックが不透明なら面を省く。隣がチャンク外のときは、そのチャンクが読込済みならそのブロックを見て、未読込なら面を描く。頂点の色は、ブロック定義の `Color` を面ごとにそのまま使う（陰影は後で入れる）。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter ChunkMesherTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Rendering tests/Core.Tests/ChunkMesherTests.cs
git commit -m "feat(core): build chunk mesh data with face culling"
```

---

### Task 8: Godot 側の表示（シーンと描画）

**Files:**
- Create: `src/Godot/Main.cs`
- Create: `src/Godot/ChunkNode.cs`
- Create: `src/Godot/MeshConverter.cs`
- Create: `src/Godot/PlayerController.cs`
- Create: `scenes/Main.tscn`
- Create: `src/Godot/Godot.csproj`（または `project.godot` が参照する既存の `.csproj`）

**Interfaces:**
- Consumes: Task 4 の `ChunkManager`、Task 7 の `ChunkMesher`、`MeshData`
- Produces:
  - `static class MeshConverter { ArrayMesh ToArrayMesh(MeshData data) }`
  - `partial class ChunkNode : MeshInstance3D` — `void Rebuild(World world, ChunkPos pos, BlockRegistry registry)`。`MeshDirty` が立ったチャンクだけ呼ぶ。
  - `partial class Main : Node3D` — `_Ready` で `ChunkManager` を作り、`_Process` で `Update` と、`MeshDirty` なチャンクの `ChunkNode.Rebuild` を呼ぶ。1 フレームに作り直すチャンク数に上限を設ける（初期値 4）。

- [ ] **Step 1: 手動確認の手順を書く**

検証は Godot エディタで行う。確認項目:
- F5 で起動し、平地の緑（草）と茶色（石）の層が見える。
- プレイヤー（カメラ）を動かすと、新しいチャンクが現れ、遠いチャンクが消える。
- 起動時にエラーがログに出ない。

- [ ] **Step 2: ビルドを確認する**

Run: `dotnet build src/Godot`
Expected: エラーなし。

- [ ] **Step 3: 実装する**

`MeshConverter` は `MeshData` の頂点と色と面インデックスを `Godot.Collections.Array` に詰めて `ArrayMesh.AddSurfaceFromArrays` に渡す。`Main` は `ChunkManager` の `OnUnloading` で `ChunkNode` を `QueueFree` する。

- [ ] **Step 4: 手動確認を行い、結果を報告する**

Godot が環境で使えない場合は、ビルドのみ確認し、手動確認が未実施であることを明記する。

- [ ] **Step 5: コミット**

```bash
git add src/Godot scenes
git commit -m "feat(godot): render chunks via mesh converter and chunk nodes"
```

---

### Task 9: プレイヤー操作、破壊と設置

**Files:**
- Create: `src/Core/Input/VoxelRaycast.cs`
- Create: `tests/Core.Tests/VoxelRaycastTests.cs`
- Modify: `src/Godot/PlayerController.cs`
- Modify: `src/Godot/Main.cs`

**Interfaces:**
- Consumes: Task 3 の `World`、`WorldPos`
- Produces:
  - `readonly record struct RayHit(WorldPos Block, WorldPos Adjacent)` — `Block` は当たったブロック、`Adjacent` は当たった面の外側（設置先）。
  - `static class VoxelRaycast { RayHit? Cast(World world, Vec3 origin, Vec3 direction, float maxDistance, Func<ushort, bool> isSolid) }`（DDA。`Vec3` は Task 7 の型を使う）
  - 破壊は `World.SetBlock(hit.Block, 0)`、設置は `World.SetBlock(hit.Adjacent, selectedId)`。`Main` は `MeshDirty` を見て再メッシュを呼ぶ。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void Cast_HitsFirstSolidBlockAlongRay()
{
    var reg = new BlockRegistry();
    var stone = reg.Register(new BlockDefinition("base:stone", true, default));
    var world = new World(reg);
    var chunk = new Chunk(new ChunkPos(0, 0));
    chunk.Set(5, 5, 5, stone);
    world.AddChunk(chunk);

    var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), 20,
        id => id != 0);
    Assert.NotNull(hit);
    Assert.Equal(new WorldPos(5, 5, 5), hit!.Value.Block);
    Assert.Equal(new WorldPos(4, 5, 5), hit.Value.Adjacent);
}

[Fact]
public void Cast_ReturnsNull_WhenBeyondMaxDistance()
{
    var reg = new BlockRegistry();
    var stone = reg.Register(new BlockDefinition("base:stone", true, default));
    var world = new World(reg);
    var chunk = new Chunk(new ChunkPos(0, 0));
    chunk.Set(15, 5, 5, stone);
    world.AddChunk(chunk);

    var hit = VoxelRaycast.Cast(world, new Vec3(0.5f, 5.5f, 5.5f), new Vec3(1, 0, 0), 3,
        id => id != 0);
    Assert.Null(hit);
}

[Fact]
public void Cast_FromInsideSolidBlock_ReportsThatBlock()
{
    // 視点がブロック内にある場合の扱いを固定する（Adjacent は Block と同じ位置にしない）
    // 実装時に決めて、このテストで仕様として固定すること
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter VoxelRaycastTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

DDA（Amanatides-Woo）で、各軸の境界までの距離を比較しながら進む。当たった面の法線から `Adjacent` を求める。最後のテストは、視点がブロック内にある場合に「そのブロックを返し、Adjacent は設置不可として扱える値（例: Block と同じ座標）を返す」などの仕様を決めて固定する。決めた内容は計画の判断として `VoxelRaycast.cs` のコメントに残す。

`PlayerController` は、左クリックで破壊、右クリックで設置（選択中の ID、初期値は `base:stone`）を行い、編集後に `World.SetBlock` を呼ぶ。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter VoxelRaycastTests`
Expected: PASS

- [ ] **Step 5: 手動確認し、コミットする**

Godot で、視線の先のブロックを壊し、隣接チャンクの境界で壊したときに隣の面も更新されることを確認する（Review Focus 5）。

```bash
git add src/Core/Input tests/Core.Tests/VoxelRaycastTests.cs src/Godot
git commit -m "feat: add voxel raycast and block break/place"
```

---

### Task 10: 定期保存、終了時保存、ワールド情報

**Files:**
- Create: `src/Core/Storage/WorldInfo.cs`
- Create: `src/Core/Storage/WorldInfoStore.cs`
- Modify: `src/Core/World/ChunkManager.cs`
- Create: `tests/Core.Tests/WorldInfoTests.cs`
- Modify: `src/Godot/Main.cs`

**Interfaces:**
- Consumes: Task 5 の `WorldSaveService`、Task 4 の `ChunkManager`、Task 6 の `TickScheduler`
- Produces:
  - `record WorldInfo(long Seed, double PlayerX, double PlayerY, double PlayerZ, long TickCount)`
  - `static class WorldInfoStore { void Save(string path, WorldInfo info); WorldInfo? Load(string path); }`。`Load` は壊れた JSON のとき `null` を返し、ファイルは消さない。
  - `ChunkManager.SaveDirtyChunks(WorldSaveService save, BlockRegistry registry)`: `SaveDirty` のチャンクを保存し、成功したものだけ `SaveDirty` を下ろす。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void WorldInfo_RoundTrip()
{
    var path = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");
    WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
    var loaded = WorldInfoStore.Load(path);
    Assert.Equal(42, loaded!.Seed);
    File.Delete(path);
}

[Fact]
public void WorldInfo_BrokenJson_ReturnsNullAndKeepsFile()
{
    var path = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");
    File.WriteAllText(path, "{ broken");
    Assert.Null(WorldInfoStore.Load(path));
    Assert.True(File.Exists(path));
    File.Delete(path);
}

[Fact]
public void SaveDirtyChunks_ClearsFlagOnlyOnSuccess()
{
    // 保存に失敗したチャンクは SaveDirty が立ったまま残ることを確認する
    // 失敗は WorldSaveService の内部フック（Task 5）で発生させる
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter WorldInfoTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

`Main` は 30 秒ごとと終了時（`NotificationWMCloseRequest`）に `SaveDirtyChunks` と `WorldInfoStore.Save` を呼ぶ。`TickScheduler` と `ChunkManager` の状態は、`TickCount` のみ保存する。

- [ ] **Step 4: テストが通ることを確認する**

Run: `dotnet test tests/Core.Tests --filter WorldInfoTests`
Expected: PASS

- [ ] **Step 5: コミット**

```bash
git add src/Core/Storage src/Core/World/ChunkManager.cs tests/Core.Tests/WorldInfoTests.cs src/Godot/Main.cs
git commit -m "feat: add periodic and exit saving with world info"
```

---

### Task 11: 地形ノイズ生成（後回しの項目）

**Files:**
- Create: `src/Core/Generation/NoiseTerrainGenerator.cs`
- Create: `tests/Core.Tests/NoiseTerrainTests.cs`

**Interfaces:**
- Consumes: Task 4 の `IWorldGenerator`、Task 2 の `BlockRegistry`
- Produces: `class NoiseTerrainGenerator : IWorldGenerator` — コンストラクタ `(BlockRegistry registry)`。同じシードと座標から同じ結果を返す。

- [ ] **Step 1: 失敗するテストを書く**

```csharp
[Fact]
public void SameSeedAndPosition_ProduceSameChunk()
{
    var reg = new BlockRegistry();
    var gen = new NoiseTerrainGenerator(reg);
    var a = gen.Generate(new ChunkPos(3, 3), 12345);
    var b = gen.Generate(new ChunkPos(3, 3), 12345);
    for (int y = 0; y < 256; y += 17)
        Assert.Equal(a.Get(4, y, 4), b.Get(4, y, 4));
}
```

- [ ] **Step 2: テストが失敗することを確認する**

Run: `dotnet test tests/Core.Tests --filter NoiseTerrainTests`
Expected: FAIL

- [ ] **Step 3: 実装する**

乱数は座標とシードから作るハッシュ値を使う（`System.Random` の共有インスタンスは使わない）。高さは格子ノイズを複数オクターブ重ねて求め、表層は草、その下 3 ブロックは土、それ以下は石とする。

- [ ] **Step 4: テストが通ることを確認し、コミットする**

Run: `dotnet test tests/Core.Tests`
Expected: 全テスト PASS

```bash
git add src/Core/Generation/NoiseTerrainGenerator.cs tests/Core.Tests/NoiseTerrainTests.cs
git commit -m "feat(core): add deterministic noise terrain generator"
```

---

## Self-Review（作成者による確認）

- **仕様の網羅:** 設計書の 5.1〜5.10 を確認した。座標（5.2）→ Task 1、ブロック（5.3）→ Task 2、チャンク（5.4）と編集の経路（5.7）→ Task 3、生成（5.5）→ Task 4 と 11、描画（5.6）→ Task 7 と 8、操作（5.7）→ Task 9、ティック（5.8）→ Task 6、保存（5.9）→ Task 5 と 10、拡張ポイント（5.10）→ Task 2・4・6 のインターフェースで満たす。
- **差分:** 設計書は `ChunkMesher` を Godot 層としたが、計画では面生成を Core に移した（Task 7 に明記）。Core/Godot 分離の方針に合わせるため。
- **型の整合:** `Vec3` は Task 7 で定義し Task 9 で使う。`Color32` は Task 2 で定義し Task 7 で使う。`LoadResult` は Task 5 で定義。`ChunkState` は Task 3 で定義するが、実際のフラグは `MeshDirty` と `SaveDirty` の 2 つで扱う。`ChunkState` は表示用に残すか、Task 3 の実装時に削るか決めること。
- **未確定の箇所（実装時に決める）:** Task 5 の書込失敗テスト用のフック方法、Task 9 の視点がブロック内にある場合の仕様。どちらも決めた内容をコードのコメントに残すこと。
- **プレースホルダ:** 「実装時に決める」と書いた箇所は上の 2 点のみ。その他は具体的に指定してある。

## 実行方法の選択

計画を保存しました: `docs/superpowers/plans/2026-12-10-sandbox-core.md`

確認してほしい点は次のとおりです。
- タスクは 11 個。Core（Task 1〜7、10〜11 の一部）を先に作り、Godot 層（Task 8〜9）を後に作る順です。
- Task 1 で `project.godot` と `.csproj` を作ります。Godot エディタで開く手動確認（Task 8、9）は、この環境では行えない可能性があります。その場合は手動確認が未実施であることを報告します。

実行方法は次の 2 つです。

- **Subagent-driven**: タスクごとに新しいサブエージェントが実装し、別のレビュアーが確認してから次へ進みます。各タスクが前のタスクのインターフェースに依存しているため、誤りが後段に波及しにくくなります。コストは高くなります。
- **Native**: 私がこのセッションで全タスクを順に実装し、最後に全体を 1 回レビューします。速くて安価ですが、途中での独立した確認はありません。

**推奨は Subagent-driven です。** タスク同士がインターフェースで強く依存しており、途中の型の食い違いが後で大きな手戻りになるためです。

どちらで進めますか。計画の内容も問題なければ、そのまま実装を始めます。

