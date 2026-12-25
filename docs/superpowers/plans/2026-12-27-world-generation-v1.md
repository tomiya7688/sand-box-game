# ワールド生成 v1（残り作業）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 新しいワールドの最初の版（`terrain-1`: 地表・平原・石・土・鉱石・水）を、底が壊れない状態にし、実際の画面で確認して締める。

**Architecture:** 生成器・定義の読込・指紋・開始位置・復旧待ち・`Main.cs` への接続は、e130947 の時点で入っている（`70537d7`、`0216134` ほか。`src/Core/Generation/`、`mods/base/{biomes,worldgen,ores}`）。作り直さない。残りは (1) 世界の底の保護、(2) そのゲーム本体での有効化、(3) `terrain-1` の画像確認、(4) 生成時間の実測と記録。

**Tech Stack:** C# / .NET 8、Godot 4.3 Mono、xUnit、`tools/visual-check/run.sh`（Xvfb）。

**Spec:** `docs/superpowers/specs/2026-12-26-world-generation-design.md`

## Global Constraints

- `terrain-1` は新しいワールドだけ（`world.json` も保存済みチャンクも無い）。既存のワールドは保存された生成器のまま。`WorldGenSelection` は変えない。
- `terrain-1` の出力と指紋（`GeneratorFingerprint.Compute`）を変えない。変えるなら版を `terrain-2` 以降にする（spec §6）。
- 特定のブロック ID を C# に書かない（CLAUDE.md 8b）。
- 値: `base_height` 64、`amplitude` 8、`noise_cell` 32、`sea_level` 60、`shore_band` 0、`filler_depth` 3。高さは 0〜255。
- Ruling: 世界の底は壊せない — 既存ゲームの共通の作り — 間違っていた場合は底の規則を作り直す。
- Ruling: オリジナル部分は無限の世界（生成器を先に作る） — 利用者の常時の判断 — 間違っていた場合は後で島の生成器に差し替える。
- 画面の確認をしていない項目は「NOT RUN」と書く。画像を開かずに見た目を判断しない。

## この計画の判断

- Ruling: 実装済みの生成は作り直さず、残りだけを計画にする — main に入っていてテストがある — 足りない点があれば追加のタスクが要る。
- Ruling: 底の保護は「y=0 の空気でないマスは、壊す・置き換える・動かすができない」 — ブロック ID に依らず 1 規則で済む — y=0 に置いた物も二度と外せない。
- Ruling: 底の保護はゲーム本体の全ワールド（flat の既存ワールドも）に効かせる — 生成の出力は変わらず、落下の害は同じ — 既存ワールドで底を掘っていた遊び方ができなくなる。
- Ruling: `World.ProtectFloor` は既定 false にし、`Main.cs` が true にする — y=0 を使う既存のテストを壊さない — 別の起動口を足すと設定し忘れうる。
- Ruling: `terrain-1` の撮影は DevKit の台本の `"floor": "terrain-1"` で選び、`src/` に切り替えを足さない — 本体は環境変数を読まない方針 — DevKit と本体で生成器の組み立てが 2 か所になる。

## Review Focus

- y=0 の高さでピストンが横に押す・引く → 底のブロックは動かず、例外も出ない（Task 1）。
- 箱の範囲が y=0 を含む一括の置き換え・充填 → 底は残り、件数は実際に変えた数（Task 1）。
- 以前に底へ穴を開けた保存済みワールド → 読み込めて、穴は埋められる。埋めた後は壊せない（Task 1）。
- 復旧待ち（`world.json` 破損）のワールド → flat 表示でも底は保護される（Task 2）。
- 負の座標・チャンク境界の底 → 同じように壊せない（Task 1）。

---

### Task 1: 底の保護（Core）

**Files:**
- Modify: `src/Core/World/World.cs`、`src/Core/Behavior/EffectPlanner.cs`、`src/Core/Structures/FillOperation.cs`
- Test: Create `tests/Core.Tests/WorldFloorTests.cs`

**Interfaces — Produces:**
- `public bool World.ProtectFloor { get; set; }`（既定 false）
- `public bool World.IsFloorLocked(WorldPos p)` = `ProtectFloor && p.Y == 0 && GetBlock(p) != 0`
- `SetBlock`: 固定マスは何もせず戻る（`ReadOnly` と同じ扱い。Journal にも残さない）。ID と向きの引数の検査は従来どおり先に行う。
- `MoveBlocks`: `From` が固定マスなら、何も変えずに `InvalidOperationException`。
- `EffectPlanner`: `PlanPush` の列に固定マスがあれば false。`PlanRetract` は c1 を消すとき c1 が固定なら何もしない。c2 が固定なら引かない。
- `FillOperation.Fill` / `ReplaceBlocks`: 固定マスを `changes` に入れない。

- [ ] **Step 1: 失敗するテストを書く**（`ProtectFloor = true`、空のチャンクに y=0 の石を置いてから有効にする）

```
SetBlock_LockedFloor_IsIgnored                    : SetBlock(p0, 0) と SetBlock(p0, dirt) の後も stone。Journal の記録は 0 件
SetBlock_AirAtY0_CanBeFilledThenLocked            : 空気の y=0 に石を置ける → 直後の SetBlock(.., 0) は効かない
SetBlock_Y1_IsNotProtected                        : y=1 は壊せる
SetBlock_ProtectFloorOff_BreaksY0                 : 既定では壊せる
SetBlock_NegativeCoordsAndChunkEdge_AreLocked     : (-1,0,-1) と (15,0,16) が stone のまま
MoveBlocks_FromLockedFloor_ThrowsAndChangesNothing: 2 組のうち 2 組目が固定 → 例外、1 組目も動かない
Push_AlongFloor_DoesNothing                       : y=0 の横押しで、TryPlan が null（世界は不変、Tick で例外なし）
Retract_LockedCells_DoesNothing                   : c1 の clear と c2 の pull の両方
Fill_IncludingFloor_SkipsLockedAndCountsRest      : y=0〜1 の 2x2 を dirt で充填 → Count == 4、y=0 は stone
ReplaceBlocks_IncludingFloor_SkipsLocked          : stone→air で y=0 は残る
```

Push / Retract の準備は `tests/Core.Tests/PistonEngineTests.cs` の作り方に合わせる。
- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter WorldFloorTests` → コンパイル失敗（`ProtectFloor` が無い）
- [ ] **Step 3:** 上の Interfaces を実装する
- [ ] **Step 4:** `dotnet test tests/Core.Tests` → 全部成功
- [ ] **Step 5:** `git add src/Core tests/Core.Tests/WorldFloorTests.cs && git commit -m "feat: 世界の底（y=0）を壊せない・動かせないようにする"`

### Task 2: ゲーム本体で有効にする

**Files:**
- Modify: `src/Godot/Main.cs`（`_world = new World(_registry);` の直後）
- Test: Create `tests/Core.Tests/MainFloorWiringTests.cs`（`MainSaveGateWiringTests.cs` と同じ、ソースを読む形式）

**Interfaces — Consumes:** `World.ProtectFloor`。

- [ ] **Step 1:** `Main_EnablesFloorProtectionForEveryWorld`: `Main.cs` に `_world.ProtectFloor = true;` がちょうど 1 回あり、`new World(_registry)` より後、`new ChunkManager(` より前にある（生成器の分岐の外）
- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter MainFloorWiringTests` → 失敗
- [ ] **Step 3:** 1 行足す
- [ ] **Step 4:** `dotnet test tests/Core.Tests && dotnet build SandBoxGame.csproj` → 成功
- [ ] **Step 5:** `git commit -am "feat: ゲームで世界の底の保護を有効にする"`（新しいテストは先に `git add`）

### Task 3: `terrain-1` の画像確認

**Files:**
- Modify: `tools/DevKit/Verification/Scenario.cs`、`tools/DevKit/Verification/ScenarioJson.cs`、`tools/DevKit/Godot/DevEntry.cs`
- Create: `tests/visual/scenarios/visual-terrain1.json`
- Test: `tests/Core.Tests/ScenarioJsonTests.cs`

**Interfaces — Produces:**
- `ScenarioSetup(..., bool NoFloor = false, bool TerrainOne = false)`。`setup.floor` は `"none"` か `"terrain-1"`。
- DevEntry: `TerrainOne` のとき `WorldGeneratorFactory = registry => TerrainOneStart.Create(registry, loader.Biomes, loader.WorldGen, loader.Ores, 12345, null, warnings).Generator`。`loader` は別の `ModLoader`（使い捨てのレジストリ、6 引数のコンストラクタ）で `SANDBOX_MODS_DIR` を読んだもの。ブロック ID は引数の `registry` で引く。警告は `GD.PushWarning`。12345 は `Main.DefaultSeed` と同じ。

- [ ] **Step 1:** テストを足す: `Parse_FloorTerrainOne_SetsTerrainOne`（`TerrainOne == true`、`NoFloor == false`）、`Parse_FloorUnknown_Fails`（`"floor": "x"` で null、エラーに `setup.floor`）
- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter ScenarioJsonTests` → 失敗
- [ ] **Step 3:** 解析と DevEntry を実装する
- [ ] **Step 4:** 同じテスト → 成功
- [ ] **Step 5:** 台本を作る。seed 12345 で原点に一番近い `SurfaceHeightAt <= 57` の列を、使い捨てのテストで調べて（commit しない）カメラをその上に置く。撮影は 3 枚: `01-shore`（水と砂の岸を斜め上から）、`02-plains`（y=100 から見下ろし、チャンクの継ぎ目）、`03-ores`（`setup.blocks` で y=90 に stone・iron_ore・copper_ore・gold_ore を横に並べて近くから）。最初の手順は `"wait": 5.0`。`expect` は水の列の `block_at`（y=59 が `base:water`）と `(x,0,z)` が `base:stone`
- [ ] **Step 6:** `tools/visual-check/run.sh tests/visual/scenarios/visual-terrain1.json <出力先>` → 終了 0。3 枚を開き、水・岸・継ぎ目・鉱石の見分けを 1 行ずつ報告する。見分けにくい点は Issue にする（この場で絵は直さない）
- [ ] **Step 7:** `dotnet test tests/Core.Tests && git add tools/DevKit tests && git commit -m "test: terrain-1 の地形を撮る台本を足す"`。出力の画像は commit しない

### Task 4: 生成時間の実測と記録

**Files:**
- Create: `tests/Core.Tests/TerrainOneTimingTests.cs`
- Modify: `docs/superpowers/specs/2026-12-26-world-generation-design.md`、`docs/superpowers/features/sandbox-common-features.md`

**Interfaces — Consumes:** `TerrainOneBuilder.Build`、実データ `mods/base`（読み方は `WorldGenDataLoadTests.RealBaseModHasPlainsWorldGenAndThreeOres` と同じ）。

- [ ] **Step 1:** `RealData_AverageChunkGeneration_StaysUnderGuard`: 1 チャンクを捨てて温めた後、`ChunkPos(-8..7, -8..7)` の 256 個を seed 12345 で生成し、平均 ms を `ITestOutputHelper` に出し、`average < 30.0` を確かめる（目標 3 ms の 10 倍。遅い CI で落ちないための歯止めで、目標の達成判定ではない）
- [ ] **Step 2:** `dotnet test tests/Core.Tests --filter TerrainOneTimingTests --logger "console;verbosity=detailed"` → 成功。平均値を控える。3 ms を超えたら Issue を立てる
- [ ] **Step 3:** 設計書の冒頭の「実装・実機確認は NOT RUN」、§3 の目標（実測値と測った環境）、§5.5 の「`Main.cs` への接続と JSON の読み込みは未実装」を事実に直す。§1 に底の保護の判断を 1 行足す
- [ ] **Step 4:** 機能一覧の「自然な地形の生成」を `実装済` にし、参照に `src/Core/Generation/TerrainOneGenerator.cs` と台本を書く。`python3 tools/feature-checklist/check.py` が書式違反を出さないことを確かめる。#282 の残り（洞窟・木など）は Issue #316 などに残っていることを確かめ、#282 は閉じずに報告に書く
- [ ] **Step 5:** `tools/license-check/check.sh` → 成功。`git add tests docs && git commit -m "docs: terrain-1 の生成時間の実測と状態を記録する"`
