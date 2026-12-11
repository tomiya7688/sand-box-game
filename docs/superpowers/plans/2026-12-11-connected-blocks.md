# 接続と向きの自動化 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 塀、ガラス板、階段を、隣のブロックに合わせた形で描く。形は mod の JSON で書き、階段の向きだけを保存する。

**Architecture:** 形のデータ（`BlockShape`）を `BlockDefinition` に持たせる。`ShapeResolver` が隣接から描くパーツ（箱）を決め、`ChunkMesher` が箱を描く。向きは `Chunk.Facings` に持ち、チャンク形式 v3 で保存する。接続は保存せず、メッシュ化のたびに計算する。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)

**Spec:** `docs/superpowers/specs/2026-12-11-connected-blocks-design.md`

## Global Constraints

- `src/Core` は Godot の名前空間を参照しない。
- 定義の検証失敗（未知のキー、型違い、範囲外）は、その定義だけ捨てて警告を出す。ローダーから例外を外へ出さない。
- 未知のキーは `shape` の内側（`center`、`arms[]`、`when`）でも定義ごと捨てる（フェーズ1 の F-I5）。
- ID 形式は変えない（`^[a-z0-9_]+:[a-z0-9_]+$`）。形ごとに ID を増やさない。
- 接続は保存しない。保存するのは向きだけ（形式 v3。v1、v2 も読める）。
- 方向: north = -Z、south = +Z、east = +X、west = -X、up = +Y、down = -Y。
- 識別子は英語、コメントは日本語。各タスクの終わりでコミットする。テスト: `dotnet test tests/Core.Tests`。

## Decisions

- a. `shape` は `group`、`facing`（省略時 false）、`center`、`arms`（省略時 空）。`when` を省いた腕は常に描く。理由: 階段の上段を 1 つの `center` で書けないため。
- b. 接続は「隣の `Shape.Group` が `neighbor_group` と等しい」だけ。未読込の隣は `World.GetBlock` が Air を返すので接続なし。理由: 規則を最小にし、既存の未読込の扱いに乗る。
- c. `shape` を持つブロックは `IsOpaque` に関わらず隣の面を隠さない。箱の面はブロック境界にあり、隣が「不透明・形なし・非アニメ」の場合だけ省く。理由: 完全に覆うのは立方体だけで、穴を出さない。
- d. チャンクは 16×256×16 の柱なので、上下の隣は同じチャンクにある。既存の境界処理で 6 方向は網羅済み。追加で `AddChunk` が読込済みの横 4 チャンクを再メッシュ対象にする。理由: 未読込で途切れた接続を「一時的」にとどめる。
- e. 向きは `Chunk.Facings`（添字→`Facing`）に疎に持ち、v3 で状態の節の後に「件数、(添字 int32, 向き 1 バイト)」を書く。値 0..3 以外、添字範囲外、重複は破損。`HasFacing` でないブロックの向きは書かない。理由: v2 の状態の節と同じ形で、mod 削除の残りを持ち越さない。
- f. 階段の JSON は north 向きで書き、メッシャーは自分の向きの分だけ箱、`dir`、`when.facing` を時計回り（上から見て）に回す。`when.facing` は自分から見た相対の向き。内角だけ作り、外角は作らない。理由: mod 作者は 1 方向だけ書けばよい。
- g. 実データは塀（`fence`）、ガラス板（`pane`）、階段（`stairs`）の 3 ブロックと 3 アイテム。塀とガラス板はつながらない。理由: 設計書 4.1 の例どおりの group 名にする。
- h. 向きは視線の水平成分で決め、`|dx| > |dz|` なら east/west、それ以外は north/south（同値と零ベクトルは Z 軸側、零は north）。判定は Core の `FacingMath` に置く。理由: ヘッドレスで確かめられる。
- i. 統合テストは実 `mods/` を読み、`World.SetBlock` と `ShapeResolver` と `ChunkMesher` を通す。理由: JSON から描画データまでの経路全体を 1 本で確かめる。
- 追加: 2 引数の `SetBlock(p, id)` は `Facing.North` で置く。視線の当たり判定は `IsOpaque || Shape is not null` にする（不透明でない塀も壊せるように、ブロックの升全体で当てる）。

## Review Focus

1. 形を持つブロックの隣で、面の穴が出ない（`opaque: true` の形ブロックでも隣の面を隠さない）。Task 3。
2. 未読込の隣は接続なしで、隣が読み込まれると再メッシュされる。Task 2、4。
3. v2 ファイルが読め、v3 で保存し直せる。不正な向きは `Corrupt` で、例外は出ない。Task 5。
4. 向きの回転（箱、`dir`、相対 `facing`）が north 以外の向きでも正しい。Task 6。
5. `shape` の内側の未知のキーや範囲外の値で、その定義だけが捨てられ、他の定義は読まれる。Task 1、7。

### Task 1: 形のデータ型と JSON の読込・検証

**Files:**
- Create: `src/Core/Blocks/BlockShape.cs`、`src/Core/Mods/ShapeJson.cs`、`tests/Core.Tests/ShapeJsonTests.cs`
- Modify: `src/Core/Blocks/BlockDefinition.cs`、`src/Core/Mods/BlockJson.cs`（`Allowed` に `shape` を追加し `ShapeJson.Parse` を呼ぶ）

**Interfaces:**
- Consumes: 既存の `BlockJson`、`JsonKeys.TryFindUnknown`、`Vec3`
- Produces:
  - `public enum Direction : byte { North, East, South, West, Up, Down }`、`public enum Facing : byte { North = 0, East = 1, South = 2, West = 3 }`
  - `public readonly record struct Box(Vec3 Min, Vec3 Max)`
  - `public sealed record ArmCondition(string NeighborGroup, Direction Dir, Facing? NeighborFacing)`
  - `public sealed record ShapeArm(ArmCondition? When, Box Part)`
  - `public sealed record BlockShape(string Group, bool HasFacing, Box Center, IReadOnlyList<ShapeArm> Arms)`
  - `public record BlockDefinition(string Name, bool IsOpaque, Color32 Color, string? Behavior = null, BlockShape? Shape = null)`
  - `internal static class ShapeJson { public static BlockShape? Parse(JsonElement el, out string error); }`

- [ ] **Step 1: 失敗するテスト**（`ShapeJsonTests`。`ModLoaderTests.LoadTemp` と同じ一時 mod の補助を持つ）:
  - `Fence_ParsesShape`: 設計書 4.1 の JSON を読み、警告 0、`Group == "fence"`、`HasFacing == false`、`Center == new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f))`、`Arms.Count == 4`、`Arms[2].When == new ArmCondition("fence", Direction.East, null)`、`Arms[2].Part == new Box(new Vec3(0.625f, 0, 0.4375f), new Vec3(1, 1, 0.5625f))`。
  - `Stairs_ParsesFacingAndAlwaysArm`: `"facing": true`、`when` なしの腕と `"when": {"neighbor_group":"stairs","dir":"south","facing":"east"}` の腕 → `HasFacing == true`、`Arms[0].When == null`、`Arms[1].When!.NeighborFacing == Facing.East`。
  - `InvalidShape_DropsDefinitionWithWarning`（Theory。`shape` 部分を差し替える）: min > max（`[0.6,0,0]`〜`[0.5,1,1]`）、min == max（`[0.5,0,0]`〜`[0.5,1,1]`）、範囲外（max `[1,1.5,1]`）、`"dir":"northeast"`、`"group":""`、`"neighbor_group":""`、`when.facing` が `"up"`、腕に未知のキー `"colour"`、`shape` に未知のキー `"grup"`。各ケースで `blocks.TryIdOf("t:x", out _) == false` かつ `Assert.Single(report.Warnings)`。
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter ShapeJsonTests` → FAIL（型が未定義）
- [ ] **Step 3: 実装**: `ShapeJson.Parse` で各オブジェクトの未知のキーを `JsonKeys.TryFindUnknown` で調べ、`min`/`max` は 3 要素の数値で各成分 0〜1、全成分で min < max を検証する。`dir` は 6 方向名、`when.facing` は 4 方向名のみ受ける。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS（既存の `ModLoaderTests` を含む）
- [ ] **Step 5: コミット**: `git add src/Core/Blocks src/Core/Mods tests/Core.Tests/ShapeJsonTests.cs && git commit -m "feat(core): parse and validate block shapes"`

### Task 2: 接続の規則と隣の参照

**Files:**
- Create: `src/Core/Rendering/ShapeResolver.cs`、`tests/Core.Tests/ShapeResolverTests.cs`

**Interfaces:**
- Consumes: Task 1 の型、`World.GetBlock`
- Produces: `public static class ShapeResolver { public static IReadOnlyList<Box> Resolve(World world, WorldPos pos, BlockRegistry registry); }` — 形が無ければ空。あれば `Center`、続けて条件を満たす腕を JSON の順で返す（ブロック内 0〜1 の座標）。`NeighborFacing` 付きの条件は Task 6 まで不一致とする。

- [ ] **Step 1: 失敗するテスト**（`ShapeResolverTests`。C# で設計書 4.1 と同じ塀を登録し、C = center、E = east 腕、W = west 腕とする）:
  - `Alone_ReturnsCenterOnly`: (5,5,5) の塀 → `[C]`。
  - `SameGroupNeighbour_AddsArm`: (5,5,5) と (6,5,5) の塀 → (5,5,5) は `[C, E]`、(6,5,5) は `[C, W]`。
  - `OtherGroup_NoArm`: (6,5,5) が group `"pane"` のブロック → `[C]`。
  - `UnloadedNeighbour_NotConnected`: チャンク (0,0) の (15,5,5) の塀、チャンク (1,0) 未読込 → `[C]`。(1,0) をローカル (0,5,5) に塀を入れて `AddChunk` → `[C, E]`。
  - `BlockWithoutShape_ReturnsEmpty`: 石の位置 → 空。
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter ShapeResolverTests` → FAIL（`ShapeResolver` が未定義）
- [ ] **Step 3: 実装**: 腕ごとに `pos` + `Dir` の隣を `world.GetBlock` で引き、`registry.Get(n).Shape?.Group == NeighborGroup` なら加える。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS
- [ ] **Step 5: コミット**: `git add src/Core/Rendering/ShapeResolver.cs tests/Core.Tests/ShapeResolverTests.cs && git commit -m "feat(core): resolve connected shape parts from neighbours"`

### Task 3: メッシャーでパーツを描く

**Files:**
- Modify: `src/Core/Rendering/ChunkMesher.cs`
- Create: `tests/Core.Tests/ChunkMesherShapeTests.cs`

**Interfaces:**
- Consumes: Task 2 の `ShapeResolver.Resolve`
- Produces: `Build` の 2 つのシグネチャは不変。形のあるブロックは不透明かどうかの判定より前に分岐し、`Resolve` の箱ごとに 6 面を出す（頂点 = `wx + Min.X + c.X * (Max.X - Min.X)` など、既存の `Faces` の角を使う）。面を省くのは、箱の面がブロック境界にあり、隣が `IsOpaque && Shape is null && !animated` のときだけ。立方体の経路も同じ「覆う」判定を使う。

- [ ] **Step 1: 失敗するテスト**（`ChunkMesherShapeTests`、塀は Task 2 と同じ定義）:
  - `SingleFence_EmitsCenterOnly`: 頂点 24、添字 36、全色が塀の色。
  - `TwoFences_EmitCenterAndArms`: (5,5,5) と (6,5,5) → 頂点 96（各 中心 6 面 + 腕 6 面）。
  - `FenceOnStone_CullsOnlyCoveredBottom`: 石 (5,4,5)、塀 (5,5,5) → 頂点 44（石 6 面、塀は底面を省いて 5 面）。
  - `OpaqueShapeBlock_DoesNotHideNeighbourFace`: `IsOpaque = true` で形を持つブロック (6,5,5) と石 (5,5,5) → 頂点 48。
  - `NonOpaqueWithoutShape_Unchanged`: 形なし・不透明でないブロック (6,5,5) と石 (5,5,5) → 頂点 24。
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter ChunkMesherShapeTests` → FAIL（塀が描かれず頂点 0）
- [ ] **Step 3: 実装**: 上記 Produces のとおり `ChunkMesher.Build` に形の経路と `Covers(ushort id)` を加える。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS（既存の `ChunkMesherTests`、`ChunkMesherAnimatedTests` を変更せずに通す）
- [ ] **Step 5: コミット**: `git add src/Core/Rendering/ChunkMesher.cs tests/Core.Tests/ChunkMesherShapeTests.cs && git commit -m "feat(core): mesh shape parts with conservative face culling"`

### Task 4: 設置・破壊と読込で隣のチャンクを再メッシュする

**Files:**
- Modify: `src/Core/World/World.cs`（`AddChunk` の末尾で、読込済みの (±1,0)、(0,±1) のチャンクの `MeshDirty` を立てる）
- Create: `tests/Core.Tests/ConnectionRemeshTests.cs`

**Interfaces:**
- Consumes: Task 2、既存の `World.SetBlock`、`ChunkSerializer.Serialize`
- Produces: `AddChunk` の挙動追加のみ（シグネチャ不変）。

- [ ] **Step 1: 失敗するテスト**（`ConnectionRemeshTests`）:
  - `SetBlock_FenceAtBorder_RemeshesNeighbourChunk`: チャンク (0,0)、(1,0)。(16,5,5) に塀。両チャンクの `MeshDirty = false`、(1,0) の `Serialize` 結果を保存。(15,5,5) に塀を置く → (1,0) の `MeshDirty == true`、`Resolve((16,5,5)) == [C, W]`、(1,0) の `SaveDirty == false`、`Serialize` 結果がバイト単位で同じ。
  - `AddChunk_MarksLoadedNeighboursMeshDirty`: (0,0) と (5,5) を `MeshDirty = false` にし、(1,0) を `AddChunk` → (0,0) は true、(5,5) は false。
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter ConnectionRemeshTests` → `AddChunk_...` が FAIL。`SetBlock_...` は既存の境界処理で PASS（固定用のテスト）
- [ ] **Step 3: 実装**: `AddChunk` に 4 チャンクの `MarkMeshDirty` 呼び出しを加える。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS（`WorldTests`、`ChunkManagerTests` を含む）
- [ ] **Step 5: コミット**: `git add src/Core/World/World.cs tests/Core.Tests/ConnectionRemeshTests.cs && git commit -m "feat(core): remesh neighbour chunks when connections can change"`

### Task 5: 階段の向きの保持と保存（形式 v3）

**Files:**
- Modify: `src/Core/World/Chunk.cs`、`src/Core/World/World.cs`、`src/Core/Storage/ChunkSerializer.cs`
- Create: `tests/Core.Tests/FacingStorageTests.cs`（v2 と v3 のバイト列を組み立てる補助を持つ）

**Interfaces:**
- Consumes: Task 1 の `Facing`、`BlockShape.HasFacing`
- Produces:
  - `Chunk`: `IDictionary<int, Facing> Facings { get; }`、`Facing? GetFacing(int lx, int y, int lz)`、`void SetFacing(int lx, int y, int lz, Facing facing)`（`SaveDirty = true`）、`void ClearFacing(int lx, int y, int lz)`
  - `World`: `void SetBlock(WorldPos p, ushort id, Facing facing)`（`Registry.Get(id).Shape?.HasFacing == true` なら保存、違えば消す）、既存の `SetBlock(WorldPos p, ushort id)` は `Facing.North` で委譲、`Facing? GetFacing(WorldPos p)`（未読込・範囲外・無しは null）
  - `ChunkSerializer`: `Version = 3`。状態の節の後に `int32 件数` と `(int32 添字, byte 向き)` を書く。読込は 1、2、3。

- [ ] **Step 1: 失敗するテスト**（`FacingStorageTests`。階段は `HasFacing = true` の形を持つ定義）:
  - `SetBlock_StoresFacingOnlyForFacingBlocks`: (2,10,2) に階段を East で置く → `GetFacing == Facing.East`。同じ位置に石を East で置く → null。Air → null。
  - `Facing_SurvivesV3RoundTrip`: 階段 West → `Serialize` の `bytes[4] == 3`、読込後 `GetFacing(2,10,2) == Facing.West`、`SaveDirty == false`。
  - `FacingOnNonFacingBlock_IsNotWritten`: 石の (1,1,1) に `SetFacing(East)` → 往復後 null。
  - `Version2File_LoadsAndResavesAsV3`: 添字 5 に状態 ("open", 3, false, 0) を持つ v2 → `Corrupt == false`、状態が残り `Facings` は空。再保存の `bytes[4] == 3`、再読込で `CurrentState == "open"`、`TicksInState == 3`。
  - `CorruptFacingSection_IsCorrupt`（Theory）: (添字 0, 値 4)、(添字 65536, 値 0)、添字 0 の 2 件、件数 -1 → `Corrupt == true`、`Chunk == null`。
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter FacingStorageTests` → FAIL（`Facing` の API が未定義）
- [ ] **Step 3: 実装**: 上記 Produces のとおり。`Serialize` は書く前に `HasFacing` で絞り、`Deserialize` は `version >= 3` のときだけ向きの節を読む。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS（`StorageTests` の v1、v2 のテストを含む）
- [ ] **Step 5: コミット**: `git add src/Core/World src/Core/Storage tests/Core.Tests/FacingStorageTests.cs && git commit -m "feat(core): store block facing in chunk format v3"`

### Task 6: 向きの回転と階段の内角

**Files:**
- Modify: `src/Core/Rendering/ShapeResolver.cs`
- Create: `tests/Core.Tests/StairsShapeTests.cs`

**Interfaces:**
- Consumes: Task 2、Task 5 の `World.GetFacing`
- Produces: `Resolve` のシグネチャ不変。自分の向き `s` = `HasFacing ? (GetFacing ?? North) : North`。横の `dir` は `s` 回だけ N→E→S→W と進め、上下は不変。箱は `s` 回だけ `(x, z) → (1 - z, x)` で回し、成分ごとに min/max を取り直す。`NeighborFacing = f` の条件は、隣が `HasFacing` で `((隣の向き - s + 4) % 4) == f` のときだけ一致。

規則（north 向きで書いた階段。S = `[0,0,0]-[1,0.5,1]`、T = `[0,0.5,0]-[1,1,0.5]`、QE = `[0.5,0.5,0.5]-[1,1,1]`、QW = `[0,0.5,0.5]-[0.5,1,1]`）:

| 自分 | 隣（位置、種類、向き） | 結果 |
|---|---|---|
| N | なし | `[S, T]`（まっすぐ） |
| N | south、階段、E | `[S, T, QE]`（内角） |
| N | south、階段、W | `[S, T, QW]`（内角） |
| N | south、階段、N または S | `[S, T]` |
| N | north、階段、E | `[S, T]`（外角は作らない） |
| N | south、塀 | `[S, T]` |
| E | west、階段、S | `[S, [0.5,0.5,0]-[1,1,1], [0,0.5,0.5]-[0.5,1,1]]` |
| 向き未保存 | なし | `[S, T]`（north 扱い） |

- [ ] **Step 1: 失敗するテスト**（`StairsShapeTests`。上の表の 8 行を 1 行 1 テストで、自分を (5,5,5) に置き `Assert.Equal(期待の箱の配列, Resolve(...))`）
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter StairsShapeTests` → 内角の 2 行と E の行が FAIL
- [ ] **Step 3: 実装**: 上記 Produces のとおり、`dir`、箱、相対の向きの回転を `ShapeResolver` に加える。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS（`ShapeResolverTests` を含む）
- [ ] **Step 5: コミット**: `git add src/Core/Rendering/ShapeResolver.cs tests/Core.Tests/StairsShapeTests.cs && git commit -m "feat(core): rotate shapes by facing and form stair inner corners"`

### Task 7: 本体 mod に塀、ガラス板、階段を追加

**Files:**
- Create: `mods/base/blocks/fence.json`（設計書 4.1 の JSON そのまま）
- Create: `mods/base/blocks/glass_pane.json`（`opaque: false`、`color [190,225,235]`、group `pane`、center `[0.4375,0,0.4375]-[0.5625,1,0.5625]`、腕 north `[0.4375,0,0]-[0.5625,1,0.4375]`、south `[0.4375,0,0.5625]-[0.5625,1,1]`、east `[0.5625,0,0.4375]-[1,1,0.5625]`、west `[0,0,0.4375]-[0.4375,1,0.5625]`、条件は `neighbor_group: "pane"`）
- Create: `mods/base/blocks/stairs.json`（`opaque: false`、`color [150,150,150]`、group `stairs`、`facing: true`、center S、腕 T（`when` なし）、QE（south、`stairs`、`east`）、QW（south、`stairs`、`west`））
- Create: `mods/base/items/fence_item.json`、`glass_pane_item.json`、`stairs_item.json`（`places_block` がそれぞれのブロック）
- Modify: `tests/Core.Tests/ModLoaderRealDataTests.cs`

**Interfaces:**
- Consumes: Task 1、Task 6 の規則
- Produces: 実データのみ。

- [ ] **Step 1: 失敗するテスト**: `RealMods_ConnectedBlocksLoad` — 警告 0、`base:fence` の `Shape.Group == "fence"` と腕 4、`base:glass_pane` の `Group == "pane"` と腕 4 と `Center == new Box(new Vec3(0.4375f, 0, 0.4375f), new Vec3(0.5625f, 1, 0.5625f))`、`base:stairs` の `HasFacing == true` と腕 3 と `Arms[0].When == null`、`base:fence_item` の `PlacesBlock == blocks.IdOf("base:fence")`（ガラス板、階段も同様）。
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter ModLoaderRealDataTests` → FAIL（`base:fence` が未登録）
- [ ] **Step 3: 実装**: 上記 6 ファイルを作る。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS（`RealMods_LoadWithoutWarnings` を含む）
- [ ] **Step 5: コミット**: `git add mods/base tests/Core.Tests/ModLoaderRealDataTests.cs && git commit -m "feat(mods): add fence, glass pane and stairs to base mod"`

### Task 8: Godot 層で向きを付けて置く

**Files:**
- Modify: `src/Core/Blocks/BlockShape.cs`（`FacingMath` を追加）、`src/Godot/PlayerController.cs`
- Create: `tests/Core.Tests/FacingMathTests.cs`

**Interfaces:**
- Consumes: Task 5 の `World.SetBlock(WorldPos, ushort, Facing)`
- Produces: `public static class FacingMath { public static Facing FromLook(float dx, float dz); }`。`PlayerController.EditBlock` の設置は `_world.SetBlock(target, _selectedId, FacingMath.FromLook(d.X, d.Z))`、破壊は従来どおり。当たり判定は `id => registry.Get(id).IsOpaque || registry.Get(id).Shape is not null`。`Main.cs`、`ChunkNode`、`MeshConverter` は変更しない。

- [ ] **Step 1: 失敗するテスト**: `FromLook_PicksHorizontalFacing`（Theory）— (0,-1)→North、(1,0)→East、(0,1)→South、(-1,0)→West、(0.8,-0.6)→East、(0.6,-0.8)→North、(0.7,0.7)→South、(0,0)→North。
- [ ] **Step 2: 失敗を確認**: `dotnet test tests/Core.Tests --filter FacingMathTests` → FAIL（未定義）
- [ ] **Step 3: 実装**: `FacingMath.FromLook` と `PlayerController` の 2 か所を上記 Produces のとおり変える。
- [ ] **Step 4: 通過を確認**: `dotnet test tests/Core.Tests` → 全件 PASS。Run `dotnet build SandBoxGame.csproj` → 成功。Run `/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラーなし
- [ ] **Step 5: コミット**: `git add src/Core/Blocks/BlockShape.cs src/Godot/PlayerController.cs tests/Core.Tests/FacingMathTests.cs && git commit -m "feat(godot): place stairs facing the player's look direction"`

手動確認（**NOT RUN**。実行環境に画面が無い。完了報告ではこの状態のまま挙げる）: 階段を 4 方向に向いて置き、高い段が視線の奥側に来ること。塀とガラス板を並べて腕がつながり、壊すと隣の腕が消えること。

### Task 9: 実 mod を通した統合テスト

**Files:**
- Create: `tests/Core.Tests/ConnectedBlocksIntegrationTests.cs`（`ModLoaderRealDataTests` と同じ方法で実 `mods/` を探す）

**Interfaces:**
- Consumes: Task 1〜7 のすべて
- Produces: テストのみ。

- [ ] **Step 1: テストを書く**: `FenceLine_ConnectsAndDisconnects` — 実 mod を読み、空のチャンク (0,0) に `World.SetBlock` で塀を (4,5,5)、(5,5,5)、(6,5,5) に置く。`Resolve((5,5,5)) == [C, E, W]`（C = `[0.375,0,0.375]-[0.625,1,0.625]`、E = `[0.625,0,0.4375]-[1,1,0.5625]`、W = `[0,0,0.4375]-[0.375,1,0.5625]`）、`Resolve((4,5,5)) == [C, E]`、`ChunkMesher.Build` の頂点 168。中央を Air にする → `Resolve((4,5,5)) == [C]`、`Resolve((6,5,5)) == [C]`、頂点 48、チャンクの `MeshDirty == true`。
- [ ] **Step 2: 実行する**: Run `dotnet test tests/Core.Tests --filter ConnectedBlocksIntegrationTests` → PASS。FAIL なら原因のタスクへ戻って直す（テストの期待値は変えない）
- [ ] **Step 3: 全件を確認する**: Run `dotnet test tests/Core.Tests` → 全件 PASS
- [ ] **Step 4: コミット**: `git add tests/Core.Tests/ConnectedBlocksIntegrationTests.cs && git commit -m "test(core): cover fence connection path over real mods"`

## Self-Review（作成者による確認）

- **仕様の網羅**: 4.1 → Task 1、7。4.2 → Task 1。4.3（未読込、カリング、ID 不変）→ Task 2、3。4.4 → Task 4、9。4.5 → Task 5、6、7。4.6 → Task 8。5 章のテスト: 塀 2 つ → Task 3、別 group → Task 2、未読込 → Task 2、再メッシュ → Task 4、v3 往復 → Task 5、不正な shape → Task 1、実データ → Task 7。
- **型の整合**: `Box`、`Direction`、`Facing`、`ArmCondition`、`ShapeArm`、`BlockShape` は Task 1 で定義し、Task 2、3、5、6、7、9 が同じ名前で使う。`ShapeResolver.Resolve(World, WorldPos, BlockRegistry)` は Task 2 で定義し、Task 3、4、6、9 で不変。`World.SetBlock(WorldPos, ushort, Facing)` は Task 5 で定義し Task 8 が使う。`BlockDefinition` の `Shape` は末尾の省略可能引数なので、既存の呼び出しは変わらない。
- **Review Focus の対応**: 1 → `OpaqueShapeBlock_DoesNotHideNeighbourFace`、2 → `UnloadedNeighbour_NotConnected` と `AddChunk_MarksLoadedNeighboursMeshDirty`、3 → `Version2File_LoadsAndResavesAsV3` と `CorruptFacingSection_IsCorrupt`、4 → Task 6 の E の行、5 → `InvalidShape_DropsDefinitionWithWarning`。
- **プレースホルダ**: なし。手動確認は NOT RUN と明記した。
