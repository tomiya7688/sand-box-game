# Visual Phase 2 (AO) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 不透明ブロックの面の 4 頂点ごとに頂点 AO（隣接 3 ブロックの遮蔽）を頂点色へ焼き、四角形の対角線を AO に応じて選び、チャンク境界（辺・斜め）の変更で隣を再メッシュする。台本 A2（`visual-ao-corner`）を足す。

**Architecture:** 式は Core の `AmbientOcclusion`（純関数: level・明るさ・対角線）。`ChunkMesher` が各面の頂点ごとに `Covers` で 3 ブロックを調べ、`Color32` に明るさを掛けて `MeshData.Colors` へ書く。形のあるブロック（`EmitBox`）は変えない。`World` が境界ブロックの変更・チャンク追加で、辺の隣に加えて斜めの隣も `MeshDirty` にする。Godot 側（`MeshConverter`）は変更なし。

**Tech Stack:** C# (.NET 8)、xUnit、Godot 4.3 (.NET)、Compatibility、Xvfb + llvmpipe

**Spec:** `docs/superpowers/specs/2026-12-13-visual-design.md`（4.0、4.a「頂点 AO」、5.1、5.2 の A2、6、7.2 R5、8 の段階 2）

| Task | 内容 | model |
|---|---|---|
| 1 | `AmbientOcclusion` の level・曲線・色への適用（Core） | haiku |
| 2 | 対角線の選択（Core） | haiku |
| 3 | `ChunkMesher` への組み込み（形ありは対象外） | sonnet |
| 4 | 境界（辺・斜め）の再メッシュ | sonnet |
| 5 | 台本 `visual-ao-corner.json` と読込テスト | haiku |

## Global Constraints

- `src/Core` は Godot を参照しない（名前空間 `SandBox.Core`、テストは `tests/Core.Tests`、名前空間 `Core.Tests`）。識別子は英語、コメントは日本語。
- コマンド: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`、ビルド `... dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。現在の Core は **590 passed**。各タスクの終わりに全件を実行し、件数が期待値と一致すること。
- 仕様 4.a の値（変えない）:
  - 遮蔽する = 不透明 かつ 形なし かつ 非アニメ（`ChunkMesher.Covers` と同じ判定）。
  - `level(side1, side2, corner) = side1 && side2 ? 0 : 3 - side1 - side2 - corner`（bool は 1/0）。
  - `AO_CURVE = {0.55, 0.72, 0.86, 1.00}`（level 0..3）。頂点色 = 基本色 × `AO_CURVE[level]`（各チャンネル同係数、四捨五入で byte）。
  - 対角線: 頂点 0〜3 の level を a0..a3 として、`a0 + a2 >= a1 + a3` なら現状の分割 (0,1,2)(0,2,3)、そうでなければ (1,2,3)(1,3,0)。（設計書は `>` と書くが、同値を現状の分割に保つため `>=` とする。決定事項を参照。）
  - **水平な開けた地面は level 3 で色は現状と同じ**。
  - 形のあるブロック（`EmitBox`）は AO なし（初期段階）。
- コミット末尾に `Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>` と controller 指定の `Claude-Session:` 行。コミットのたびに `git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`（CLAUDE.md §4）。PR は作らない。
- 新しいファイルを足したら `tools/license-check/check.sh` が通ること（`src/` `tests/` は [ENGINE]）。
- NOT RUN の規則: 実行していない結果は「未実施（NOT RUN）」と書く。撮影（A2 の実行と PNG の確認）は段階 2 の最終レビューで controller が行い、この計画のタスクには含めない。見た目の判断は PNG を開いてから（CLAUDE.md §8）。
- 台帳は `.superpowers/sdd/visual-phase2/progress.md`（git 管理外）。各タスクは 実装 → タスクレビュー。`model` は必ず指定、修正ラウンドは 1 段上。
- 範囲外（足さない）: 形のあるブロックの AO、水・模様・影、`MeshData` の項目追加、`Godot` 層の変更。

## Review Focus

1. チャンク端: 隣が後から読み込まれる・変更されるとき、辺と斜めの隣が `MeshDirty` になり、再メッシュで AO が更新されること（Task 3 のチャンク端テスト、Task 4）。
2. 平らな面の対角線: 4 頂点が同じ level のとき分割が現状と同一で、既存の面の見た目・インデックスが変わらないこと（Task 2、3）。
3. 既存の色の厳密テスト（`ChunkMesherTests.SingleBlock_EmitsSixFaces`、`ChunkMesherShapeTests`）が変更なしで通ること。
4. 形のあるブロックの色が変わらないこと。形のあるブロックが隣の不透明面を暗くしないこと（`Covers` が false）。
5. 再メッシュの費用: 追加でダーティになるのは境界・角の場合だけ（最大 8 チャンク）で、既存の `MaxRebuildPerFrame` 内に収まること。

## Task 1: AmbientOcclusion の level・曲線・色（Core）— 実装: haiku

**Files:** Create `src/Core/Rendering/Visual/AmbientOcclusion.cs`, `tests/Core.Tests/AmbientOcclusionTests.cs`

**Interfaces — Produces:**
```csharp
namespace SandBox.Core;
public static class AmbientOcclusion {
    public static readonly double[] Curve = { 0.55, 0.72, 0.86, 1.00 };   // AO_CURVE
    public static int Level(bool side1, bool side2, bool corner);          // 0..3
    public static double Brightness(int level);                            // Curve[level]。範囲外は ArgumentOutOfRangeException
    public static Color32 Apply(Color32 c, int level);                     // 各チャンネル × Brightness、Math.Round(MidpointRounding.AwayFromZero)
}
```
**Consumes:** `Color32(byte R, byte G, byte B)`（`src/Core/Blocks/BlockDefinition.cs`）。

- [ ] 1. テスト（18 件）: `Level` の入力 8 通り（Theory: FFF→3, TFF/FTF/FFT→2, TFT/FTT→1, TTF→0, TTT→0）= 8、`Brightness` 0..3 が 0.55/0.72/0.86/1.00 = 4、範囲外（-1, 4）で例外 = 1、`Apply` の level 3 が恒等（Theory: (0,0,0)(200,100,50)(255,255,255)）= 3、(200,100,50) の level 0 が (110,55,28)（27.5 → 28）= 1、(1,2,3) の level 2 が (1,2,3)（0.86→1、1.72→2、2.58→3）= 1。
- [ ] 2. 実行して失敗（コンパイルエラー）を確かめる。
- [ ] 3. 実装（本体は 1 式ずつ。仕様 4.a の式をコメントで引用）。
- [ ] 4. `dotnet test` — 期待: **Passed 608**（590 + 18）、失敗 0。
- [ ] 5. コミット: `feat(core): 頂点 AO の level と明るさ曲線を足す`。push 2 本。

## Task 2: 対角線の選択（Core）— 実装: haiku

**Files:** Modify `src/Core/Rendering/Visual/AmbientOcclusion.cs`, `tests/Core.Tests/AmbientOcclusionTests.cs`

**Interfaces — Produces:**
```csharp
public static bool UseDefaultSplit(int a0, int a1, int a2, int a3);   // 現状の分割 (0,1,2)(0,2,3) なら true。引数は 0..3、範囲外は ArgumentOutOfRangeException
```
規則: `a0 + a2 >= a1 + a3` なら true（**同値は現状の分割**。Decisions to record 参照）。

- [ ] 1. テスト（7 件）: Theory 6 行 — (3,3,3,3)→true、(3,2,3,2)→true、(2,3,2,3)→false、(2,3,3,3)→false（5 < 6）、(3,2,3,3)→true、(0,3,3,3)→false。範囲外（level 4）で例外 = 1。
- [ ] 2. 失敗を確かめる。3. 実装。
- [ ] 4. `dotnet test` — 期待: **Passed 615**。
- [ ] 5. コミット: `feat(core): AO に応じた四角形の対角線の選択を足す`。push 2 本。

## Task 3: ChunkMesher への組み込み — 実装: sonnet

**Files:** Modify `src/Core/Rendering/ChunkMesher.cs`; Create `tests/Core.Tests/ChunkMesherAoTests.cs`

**Interfaces — Produces（private）:**
```csharp
// 面 (dx,dy,dz) の頂点 corner（Faces の頂点オフセット 0/1）の level。
private static int VertexLevel(World world, BlockRegistry registry, IReadOnlySet<ushort> animated,
    int wx, int y, int wz, int dx, int dy, int dz, Vec3 corner);
```
**Consumes:** `AmbientOcclusion.Level/Apply/UseDefaultSplit`、`Covers`、`world.GetBlock`（未読込チャンクは Air）。

頂点ごとの接線（仕様「実装計画で表にする」の回答）: 面の法線軸以外の 2 軸 u, v について、頂点オフセット `corner.u` が 1 なら +1、0 なら −1 を `su`、同様に `sv`。調べる 3 ブロックは `base + n + su·e_u`（side1）、`base + n + sv·e_v`（side2）、`base + n + su·e_u + sv·e_v`（corner）。表は不要で、`Faces` の頂点順にそのまま従う。

- [ ] 1. テスト（9 件、単一ブロックは (5,5,5)、基本色 (200,100,50)、level 2 は (172,86,43)、level 1 は (144,72,36)、level 0 は (110,55,28)）:
  1. 平らな床（5x5 の 1 層）の中央ブロックの上面は 4 頂点とも基本色、インデックスは `[s,s+1,s+2,s,s+2,s+3]`。
  2. 上面の −X 側（頂点 0・1）だけ、(4,6,5) のブロックで level 2、頂点 2・3 は基本色。
  3. 角だけ（(4,6,4)）: 頂点 0 だけ level 2。対角線は反転し、インデックスは `[s+1,s+2,s+3,s+1,s+3,s]`。
  4. 両辺が遮蔽（(4,6,5) と (5,6,4)）の頂点 0 は level 0。
  5. 縦の面: 床の上の壁の +Z 面の足元の頂点が暗い（接線が面ごとに正しい確認）。
  6. 形のある（フェンス）ブロックの面の色は基本色のまま（隣に石があっても `FenceColor`）。
  7. フェンスは隣の石の面を暗くしない（`Covers` が false）。
  8. アニメ対象ブロックは隣の面を暗くしない。
  9. チャンク端: (15,5,5) の上面は、隣チャンク未読込のとき基本色、隣チャンクに (16,6,5) を置いて読み込むと頂点 2・3 が level 2。
- [ ] 2. 実行して失敗を確かめる（既存 590 は通ったまま）。
- [ ] 3. 実装: 通常ブロックの面だけで、頂点色を `Apply(def.Color, level)` にし、4 level から分割を選ぶ。`EmitBox` は変えない。
- [ ] 4. `dotnet test` — 期待: **Passed 624**。既存の色のテストは無修正で通ること。
- [ ] 5. コミット: `feat(core): ChunkMesher に頂点 AO と対角線の選択を組み込む`。push 2 本。

## Task 4: 境界の再メッシュ（辺と斜め）— 実装: sonnet

**Files:** Modify `src/Core/World/World.cs`; Create `tests/Core.Tests/ChunkBoundaryRemeshTests.cs`

既存: `AddChunk` が辺の隣 4 つ、`SetBlock` が境界ブロックで辺の隣を `MeshDirty` にする（`World.MarkMeshDirty`）。AO は斜めの隣のブロック（角）も読むので、**斜め 4 つ**を足す。`GetBlock` が未読込を Air と返す挙動は変えない（読込時の再メッシュで直る）。

**Interfaces:** 公開 API の変更なし（`AddChunk`・`SetBlock` の副作用のみ）。

- [ ] 1. テスト（8 件）:
  1. `AddChunk` で、すでに読込済みの斜めの隣（(1,1) に対する (0,0)）が `MeshDirty` になる。
  2. 角のブロックの `SetBlock` で斜めの隣が `MeshDirty`（Theory 4 行: (0,0)→(-1,-1)、(15,0)→(1,-1)、(0,15)→(-1,1)、(15,15)→(1,1)）。
  3. 辺の中ほど (8,5,0) の `SetBlock` では斜めの隣は `MeshDirty` にならない。
  4. 統合: 隣 (1,0) に (16,6,5) を `SetBlock` → (0,0) を `Build` し直すと、(15,5,5) の上面の頂点 2・3 が暗くなる。
  5. 統合: 斜めの隣 (1,1) の (16,6,16) を `SetBlock` → (0,0) の (15,5,15) の上面で角の頂点が level 2 になる。
- [ ] 2. 失敗を確かめる。3. 実装（斜めの 4 つを `MarkMeshDirty` に足す。境界・角の判定だけ。全隣を無条件にダーティにしない）。
- [ ] 4. `dotnet test` — 期待: **Passed 632**。`ConnectionRemeshTests` が無修正で通ること。
- [ ] 5. コミット: `feat(core): 角のブロックの変更で斜めの隣も再メッシュする`。push 2 本。

## Task 5: 台本 visual-ao-corner（A2）— 実装: haiku

**Files:** Create `tests/visual/scenarios/visual-ao-corner.json`; Modify `tests/Core.Tests/ScenarioJsonTests.cs`

台本（`visual-light.json` と同じ形式）。地面の上面は y=9.0（`visual-light.json` の点が根拠）。石を y=9 に 1 層: 壁 A は (8..13, 9, 4)、壁 B は (13, 9, 5..8)（凹角は地面の頂点 (13,9,5)）。プレイヤー (10.5, 13, 9.5)、yaw 0、pitch −45。snap `01-ao-corner`（`within_seconds` 5）に `block_at`（(13,9,4) が `base:stone`）と `point_luminance_ratio`: `a` = (12.85, 9.0, 5.15)（凹角）、`b` = (9.5, 9.0, 7.0)（開けた地面）、`max` = 0.85（仕様 5.2 の初期値。実測での較正は段階 2 の最終レビューで controller が撮影して行う）。

- [ ] 1. テスト 1 件を足し、`Parse_VisualScenarioFiles` のファイル一覧に台本を足す: 名前・snap 名・`block_at`・`PointLuminanceRatioExpect` の `A`・`B`・`Max`（0.85）・`Min` が null を検査（既存の 2 台本のテストと同じ書き方）。
- [ ] 2. 失敗（ファイル無し）を確かめる。3. JSON を書く。
- [ ] 4. `dotnet test` — 期待: **Passed 633**。`tools/license-check/check.sh` が通る。撮影は **未実施（NOT RUN）**。
- [ ] 5. コミット: `test(visual): 頂点 AO の台本（A2）を足す`。push 2 本。

## Decisions to record

- Ruling: 頂点ごとの接線は `Faces` の頂点オフセット（0→−1、1→+1）から導く。表は作らない — 頂点順に直接従え、面ごとの表の書き間違いが無い — 外れた場合: 一部の面で AO が反対側の隣を見て暗さが逆になる。Task 3 の縦の面のテストで検出し、その面だけ直す。
- Ruling: 対角線の同値は現状の分割にする（`a0 + a2 >= a1 + a3`。仕様の式は `>` で同値は反転） — 平らな面（4 頂点が同じ）の分割が現状と同じになり、既存のインデックスと見た目が変わらない — 外れた場合: 同値の面で筋が出るなら不等号を戻す。1 文字の変更。
- Ruling: 色の丸めは各チャンネル `Math.Round(MidpointRounding.AwayFromZero)` — 仕様は「四捨五入」のみで、.NET の既定は偶数丸め — 外れた場合: ±1 の差。テストの期待値だけ直す。
- Ruling: 再メッシュは辺に加えて斜めの隣（角のブロックの変更・チャンク追加）も対象にする — AO の角ブロックは斜めのチャンクにある — 外れた場合: 斜めのチャンクの角の頂点だけ AO が古いまま。ダーティ化を足すだけで直る。
- Ruling: 未読込チャンクは Air のまま（`GetBlock` を変えない）— 読込時の再メッシュで直り、変更が最小 — 外れた場合: 読込直後の 1 フレームだけ端が明るい。許容できなければ未読込側を遮蔽扱いにする。
- Ruling: A2 の台本の点・しきい値 0.85 は初期値で、較正は最終レビューの撮影後 — 撮影はこのタスクの外 — 外れた場合: しきい値と点を直すだけ。
