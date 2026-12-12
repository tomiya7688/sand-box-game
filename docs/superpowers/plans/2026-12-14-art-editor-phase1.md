# アートエディタ 段階 1（Core の絵の土台）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 16x16 固定のピクセルアート用 Core を `SandBox.Core.Art` に作る。キャンバス・レイヤー（下から上へのアルファ合成）・描画ツール（ペイント、消しゴム = 透明の書き込み、塗りつぶし、線 / ストローク）・履歴（スナップショット、上限 50）。すべて xUnit で守る。Godot の画面、保存、PNG 書き出し（段階 2）、atlas（段階 3）は含まない。

**Architecture:** `ArtCanvas` が `ArtLayer` の列（下から上）と選択中レイヤーを持ち、編集は選択中レイヤーだけに当たる。編集のたびに「編集前の全レイヤーと選択」のスナップショットを取り、変更があったときだけ `ArtHistory` に積む（移植元と同じ）。ストロークは 1 回 = 履歴 1 件。合成は `ArtColor.Over`（移植元の整数式）を下のレイヤーから順に適用する。

**Tech Stack:** C# (.NET 8)、xUnit。Godot の型は使わない。

**Spec:** `docs/superpowers/specs/2026-12-14-art-editor-design.md`（段階 1 は §9 の作業 1〜5。この計画は作業 5 を「Task 5 レイヤー操作」と「Task 6 合成」に分ける）。

**移植元（Rust 版が正本。2 次情報は Python 版）:** `/home/user/tomiya7688/dot_editor/rust/crates/hyper-dot-core/src/` の `alpha_composite.rs`（合成と丸め）、`layered_canvas.rs`・`layered_canvas_edit.rs`（レイヤー・履歴・編集）、`flood_region.rs`・`raster.rs`・`canvas.rs`（画素・塗りつぶし）、期待値は `tests/layer_composite.rs`・`tests/layered_canvas.rs`。移植しない: `resolution_field.rs`、`split_cell.rs`、`field_patch`、`rational_coordinate`、プロジェクト JSON。**線とストロークだけは Rust 版に無い**ので、Python 版 `src/stroke.py` の `line_cells` と `StrokeSession`（Task 3 で使う）。

## Global Constraints

- `src/Core/Art` は Godot の型を一切使わない（`using Godot` なし）。色は `byte` 4 つ、座標は `int`。
- キャンバスは 16x16 固定（`ArtCanvas.Size = 16`）。サイズ引数は作らない。
- 履歴の上限は 50（`ArtHistory.Limit`）。Undo は全レイヤー・並び・表示・選択レイヤーをまとめて戻す。
- MIT の表示などライセンス作業は不要（オーナーが移植元のライセンスは問題にしないと決めた）。
- 既存のテスト・コードを変えない。新しいファイルは `src/Core/Art/`、`tests/Core.Tests/Art/` の下（[ENGINE] の既存の行で分類済み）。Task 6 の最後に `bash tools/license-check/check.sh` が通ること。
- 名前空間は `SandBox.Core.Art`、テストは `Core.Tests`。識別子は英語、コメントは日本語。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`（各ステップに全文を書く）。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も同じコミットへ進める（CLAUDE.md §4）。
- Core テストの数: 基準は 1014 件（コミット 234313d）。**Task 1 の前に 1 回実行して 1014 であることを確かめる（未確認の値）。** この計画が足すのは各タスクに列挙したテストだけで、合計 111 件。最終の期待値は 1014 + 111 = **1125**。Theory は行ごとに 1 件と数える。
- コミットの末尾の 2 行: `Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>` と `Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU`。

## Decisions

- a. **座標が範囲外のときの扱い:** `Paint` / `Erase` は `false`、`Fill` は `0` を返して何も変えない。`Sample` と `SampleLayer` は `ArgumentOutOfRangeException`。負の値も範囲外。理由: 移植元（`canvas.rs` の `paint` / `fill`）が範囲外を Ok(false) / Ok(0) にし、`sample` だけ `CoordinateOutOfBounds` を返す。マウスはキャンバスの外へ出るので、描画側が例外を出さないほうがよい。仕様書 §9 の「範囲外は例外」は `Sample` にだけ当てる。間違っていた場合の費用: 描画の戻り値の意味が変わるだけ。
- b. **透明の正規化（移植元からの意図した違い）:** アルファが 0 の色は書き込む前に `(0,0,0,0)` にそろえる。Rust 版は `(9,9,9,0)` をそのまま保存し、`(0,0,0,0)` と別の色として扱う。理由: 仕様書 §7 が「透明は常に `null`」「PNG の透明は RGB も 0」と定めており、塗りつぶしの同色判定が隠れた RGB で割れるのを避ける。合成はアルファ 0 の上の色を無視するので見た目は同じ。間違っていた場合の費用: 隠れた RGB を残したくなったらこの 1 行を外す。
- c. **レイヤー名:** 初期は `layer1`（仕様書 §7 の例。Rust 版は「背景」）。前後の空白は除く。空・重複は `ArgumentException`、存在しない名前は `KeyNotFoundException`、最後の 1 枚の削除と上限超過は `InvalidOperationException`。上限 `MaxLayers = 64`（仕様書 §7 の暫定値。Rust 版は 256）。
- d. **選択中のレイヤーを消したとき:** 先頭のレイヤーを選ぶ。消したレイヤーが選択より下なら選択は同じレイヤーのまま（`layered_canvas.rs` の `remove_layer`）。`SelectLayer` は履歴に積まない。表示切替・改名・並べ替えは積む。
- e. **塗りつぶしは選択中レイヤーの画素だけを見る**（合成結果ではない）。同色判定は RGBA の完全一致（`flood_region.rs`）。
- f. **ストローク中の Undo / Redo / 2 本目の `BeginStroke` は `InvalidOperationException`**（移植元に規則なし。履歴が 1 件に収まらなくなるのを防ぐ判断）。間違っていた場合の費用: 例外を黙って無視に変えるだけ。
- g. **線は Rust 版に無いので Python の `line_cells` を移植する。** 点の並びは始点から終点の順で、始点を含み、端が詰まる独特の同点処理（下の Task 3）をそのまま使う。期待値は移植元を実行して得た値。

## Review Focus

次の 5 つの入力が壊れやすい。各行のテストが必ず存在すること。

1. 範囲外の座標（-1、16、int.MinValue 付近）: Task 1 `Paint_OutOfRange_*`、`Sample_OutOfRange_Throws`、Task 2 `Fill_OutOfRange_ReturnsZero`、Task 3 `Move_LeavingCanvas_ClipsWithoutError`。
2. レイヤー削除の後の Undo（画素・順序・表示・選択が戻る）: Task 5 `Undo_AfterRemoveLayer_RestoresPixelsOrderVisibilityAndActive`。
3. 履歴が空のときの Undo / Redo（false で何も変わらない）: Task 4 `UndoRedo_EmptyHistory_ReturnFalse`。
4. 透明なキャンバスへの塗りつぶし（256 画素。透明色での塗りは 0）: Task 2 `Fill_EmptyCanvas_FillsAll256`、`Fill_TransparentOnTransparent_ReturnsZero`。
5. アルファ 0 の合成（上が透明なら下をそのまま、下が透明なら上をそのまま）: Task 6 `Over_MatchesReferenceVectors` の該当行、`Composite_UpperPixelAlpha0_LeavesBelow`。

### Task 1: ArtColor・ArtLayer・ArtCanvas の基本（ペイント・消しゴム・サンプル）

実装モデル: `haiku`（型・規則・テストの値がすべて決まっている）

**Files:**
- Create: `src/Core/Art/ArtColor.cs`、`src/Core/Art/ArtLayer.cs`、`src/Core/Art/ArtCanvas.cs`、`tests/Core.Tests/Art/ArtCanvasBasicsTests.cs`

**Interfaces:**
- Produces（すべて `namespace SandBox.Core.Art`）:
  - `public readonly record struct ArtColor(byte R, byte G, byte B, byte A = 255)`、`public static readonly ArtColor Transparent = new(0, 0, 0, 0)`、`public bool IsTransparent => A == 0`。
  - `public sealed class ArtLayer`: `public string Name { get; }`、`public bool Visible { get; }`、コンストラクタ `internal ArtLayer(string name)`、`internal ArtColor[] Pixels`（長さ 256、行優先 `y * 16 + x`、初期はすべて `Transparent`）、`internal bool Visible` の setter。
  - `public sealed class ArtCanvas`: `public const int Size = 16;`、`public const string DefaultLayerName = "layer1";`、`public int LayerCount { get; }`、`public string ActiveLayerName { get; }`、`public IReadOnlyList<string> LayerNames { get; }`（下から上の順）、`public ArtColor Sample(int x, int y)`、`public bool Paint(int x, int y, ArtColor color)`、`public bool Erase(int x, int y)`、`internal bool PaintCore(int x, int y, ArtColor color)`（履歴なしの書き込み。Task 4 で `Paint` が包む）。初期は `layer1` 1 枚（選択中・表示）。
  - 規則: `A == 0` の色は `Transparent` にそろえて書く（Decisions b）。現在の画素と同じなら `false`。`Erase` は `Transparent` を書く。範囲外は Decisions a。

- [ ] **Step 0: 基準の確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 1014 件 PASS を確かめ、違えば本計画の件数を書き換える。
- [ ] **Step 1: 失敗するテスト**（`ArtCanvasBasicsTests`。補助 `CountOpaque(ArtCanvas)` は 256 画素を `Sample` で数える）:
  - `NewCanvas_Is16x16_SingleTransparentLayer`（Fact）: `ArtCanvas.Size == 16`、`LayerCount == 1`、`ActiveLayerName == "layer1"`、`LayerNames` が `["layer1"]`、全 256 画素が `ArtColor.Transparent`。
  - `ArtColor_DefaultAlphaIs255`（Fact）: `new ArtColor(1,2,3).A == 255`、`new ArtColor(1,2,3,255) == new ArtColor(1,2,3)`、`ArtColor.Transparent == new ArtColor(0,0,0,0)`、`IsTransparent` が真。
  - `Paint_WritesPixel`（Fact）: `Paint(3,4,new ArtColor(10,20,30))` が `true`、`Sample(3,4) == new ArtColor(10,20,30,255)`、`Sample(4,3)` は透明のまま。
  - `Paint_SameColor_ReturnsFalse`（Fact）: 同じ色を 2 回描くと 2 回目は `false`。
  - `Erase_WritesTransparent`（Fact）: 描いた画素を `Erase` → `true`、`Sample == (0,0,0,0)`。もう一度 `Erase` → `false`。
  - `Paint_AlphaZero_IsNormalizedToTransparent`（Fact）: `Paint(2,2,red)` の後に `Paint(2,2,new ArtColor(9,9,9,0))` → `true`、`Sample(2,2) == (0,0,0,0)`。透明な `(1,1)` に `(9,9,9,0)` を描くと `false`。
  - `Paint_OutOfRange_ReturnsFalseAndChangesNothing`（Theory、6 行 `(-1,0)`、`(0,-1)`、`(16,0)`、`(0,16)`、`(16,16)`、`(int.MinValue,int.MaxValue)`）: `Paint` も `Erase` も `false`、`CountOpaque == 0`。
  - `Sample_OutOfRange_Throws`（Theory、4 行 `(-1,0)`、`(0,-1)`、`(16,0)`、`(0,16)`）: `ArgumentOutOfRangeException`。
  - 合計 17 件（1 + 1 + 1 + 1 + 1 + 1 + 6 + 4 + 1）。最後の 1 件: `Paint_DoesNotAffectOtherPixels`（Fact）: 3 画素を描いたあと `CountOpaque == 3`。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtCanvasBasicsTests` → FAIL（型が無くビルドできない）
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1031 件** = 1014 + 17）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add ArtColor, ArtLayer and ArtCanvas paint/erase/sample" -m "Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>" -m "Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU"` → `git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`

### Task 2: 塗りつぶし

実装モデル: `sonnet`（4 近傍の連結、同色判定、透明キャンバスの扱いという判断が要る）

**Files:**
- Create: `src/Core/Art/FloodFill.cs`、`tests/Core.Tests/Art/ArtFillTests.cs`
- Modify: `src/Core/Art/ArtCanvas.cs`

**Interfaces:**
- Consumes: Task 1 の `ArtLayer.Pixels`、`ArtCanvas`。
- Produces:
  - `internal static class FloodFill { internal static IReadOnlyList<(int X, int Y)> Region(ArtLayer layer, int x, int y); }`: 起点と RGBA が完全一致し 4 近傍（上下左右）でつながる画素の列（幅優先。起点を含む）。範囲外の起点は空。
  - `ArtCanvas`: `public int Fill(int x, int y, ArtColor color)` と `internal int FillCore(int x, int y, ArtColor color)`（履歴なし）。戻り値は変えた画素数。規則: 範囲外は 0。色は Decisions b で正規化。起点の画素が `color` と同じなら 0（`canvas.rs` の `fill`）。領域の全画素を `color` にする。選択中レイヤーだけを見る（Decisions e）。

- [ ] **Step 1: 失敗するテスト**（`ArtFillTests`。補助 `DrawBox(canvas, x0,y0,x1,y1,color)` は矩形の外周だけを `Paint` する）:
  - `Fill_EmptyCanvas_FillsAll256`（Fact）: `Fill(0,0,red)` が `256`、全画素が `red`。
  - `Fill_TransparentOnTransparent_ReturnsZero`（Fact）: 空のキャンバスで `Fill(5,5,ArtColor.Transparent)` と `Fill(5,5,new ArtColor(9,9,9,0))` が共に `0`。
  - `Fill_SameColor_ReturnsZero`（Fact）: 全面を `red` にした後の `Fill(7,7,red)` が `0`。
  - `Fill_ClosedBox_StaysInside`（Fact）: `DrawBox(4,4,8,8,blue)`（外周 16 画素）の後 `Fill(6,6,red)` が `9`。`(6,6)` は `red`、`(4,4)` は `blue`、`(0,0)` は透明。
  - `Fill_OutsideClosedBox_Returns231`（Fact）: 同じ箱の後 `Fill(0,0,green)` が `231`（256 − 25）。`(6,6)` は透明のまま。
  - `Fill_DiagonalWall_DoesNotLeakThroughCorners`（Fact）: 対角線 `(i,i)`（i = 0..15）を `blue` で描く（16 画素）。`Fill(15,0,red)` が `120`（x > y の側）、`(0,15)` は透明のまま。4 近傍であることの証明。
  - `Fill_OutOfRange_ReturnsZero`（Theory、4 行 `(-1,0)`、`(16,0)`、`(0,16)`、`(0,-1)`）: `0`、`CountOpaque == 0`。
  - `Fill_WithTransparentColor_ErasesRegion`（Fact）: `(1,1)`、`(2,1)`、`(1,2)` を `red` で描き `Fill(1,1,Transparent)` が `3`、3 画素とも透明。
  - `Fill_ComparesExactRgba`（Fact）: `(0,0) = (10,20,30,255)`、`(1,0) = (10,20,31,255)` の後 `Fill(0,0,red)` が `1`、`(1,0)` は変わらない。
  - 合計 12 件（1 + 1 + 1 + 1 + 1 + 1 + 4 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtFillTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。`Fill` は Task 4 まで `FillCore` を呼ぶだけでよい。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1043 件** = 1031 + 12）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add four-neighbour flood fill" -m "Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>" -m "Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU"` → 作業ブランチと main へ push

### Task 3: 線（ブレゼンハム）とストローク

実装モデル: `sonnet`（同点処理を含む移植と、画面外・同一セルの扱いの判断）

**Files:**
- Create: `src/Core/Art/LineRasterizer.cs`、`src/Core/Art/ArtStroke.cs`、`tests/Core.Tests/Art/ArtStrokeTests.cs`
- Modify: `src/Core/Art/ArtCanvas.cs`

**Interfaces:**
- Produces:
  - `public static class LineRasterizer { public static IReadOnlyList<(int X, int Y)> Cells(int x0, int y0, int x1, int y1); }`。アルゴリズムは `stroke.py` の `line_cells` をそのまま移植する（始点を含み、終点まで）: `dx = |x1-x0|`、`dy = |y1-y0|`、`stepX = x1 > x0 ? 1 : -1`、`stepY = y1 > y0 ? 1 : -1`、`error = dx - dy`、最初に `(x0,y0)` を入れ、`(x,y) != (x1,y1)` の間 `doubled = 2 * error; if (doubled > -dy) { error -= dy; x += stepX; } if (doubled < dx) { error += dx; y += stepY; }` の後に `(x,y)` を足す。画面の範囲では切らない（負の座標も返す）。
  - `public enum ArtTool { Paint, Erase }`。
  - `public sealed class ArtStroke`: `public bool IsActive { get; }`、`public int Move(int x, int y)`、`public bool End()`。`Move` の 1 回目はそのセルだけ（`stroke.py` の `begin`）、2 回目以降は前のセルから `Cells` の先頭を除いた分（`extend`）を描き、前のセルと同じなら 0。戻り値は変えた画素数。範囲外のセルは飛ばす（例外なし）が、前のセルとしては覚える。`End()` は直前まで有効なら `true`（以後 `false`）。終了後の `Move` は `InvalidOperationException`。コンストラクタは `internal`。
  - `ArtCanvas.BeginStroke(ArtTool tool, ArtColor color)`: 新しい `ArtStroke` を返す。`Erase` では色は使わない。内部で `PaintCore`（履歴なし）を呼ぶ。履歴の記録は Task 4。
- **確認事項（Task 3 で実行して確かめる）:** 下の期待値は `stroke.py` を実行して得た値。実装後にもう一度 `python3 -I` で同じ 10 組を実行して突き合わせ、違えば実行結果を正とする。

- [ ] **Step 1: 失敗するテスト**（`ArtStrokeTests`）:
  - `LineCells_MatchesReference`（Theory、10 行。引数 `(x0,y0,x1,y1)` と、`"x,y;x,y"` 形式の期待）:
    1. `(0,0,3,0)` → `0,0;1,0;2,0;3,0`
    2. `(3,0,0,0)` → `3,0;2,0;1,0;0,0`
    3. `(2,1,2,4)` → `2,1;2,2;2,3;2,4`
    4. `(0,0,3,3)` → `0,0;1,1;2,2;3,3`
    5. `(5,5,5,5)` → `5,5`
    6. `(0,0,4,2)` → `0,0;1,0;2,1;3,1;4,2`
    7. `(4,2,0,0)` → `4,2;3,2;2,1;1,1;0,0`
    8. `(0,0,2,4)` → `0,0;0,1;1,2;1,3;2,4`
    9. `(15,15,12,13)` → `15,15;14,14;13,14;12,13`
    10. `(0,0,-1,0)` → `0,0;-1,0`
  - `Move_FirstCall_PaintsOneCell`（Fact）: `BeginStroke(Paint, red)`、`Move(2,2)` が `1`、`(2,2)` は `red`、`IsActive` が真。
  - `Move_Second_PaintsLineWithoutRepaintingStart`（Fact）: `Move(2,2)` の後 `Move(5,2)` が `3`、`(2..5,2)` がすべて `red`、`CountOpaque == 4`。
  - `Move_SameCell_ReturnsZero`（Fact）: `Move(2,2)`、`Move(2,2)` の 2 回目が `0`。
  - `Move_LeavingCanvas_ClipsWithoutError`（Fact）: `Move(14,5)`、`Move(18,5)` が例外なく、`(14,5)` と `(15,5)` が `red`、`CountOpaque == 2`。
  - `EraseStroke_WritesTransparent`（Fact）: 行 `(0..5,3)` を `red` で描いた後 `BeginStroke(Erase, red)`、`Move(1,3)`、`Move(4,3)` で `(1..4,3)` が透明、`(0,3)` と `(5,3)` は `red`。
  - `Move_ReverseDirection_PaintsAllCells`（Fact）: `Move(5,5)`、`Move(2,5)` が `3`、`(2..5,5)` がすべて `red`。
  - `End_ReturnsTrueOnceAndBlocksFurtherMoves`（Fact）: `End()` が `true`、もう一度 `false`、`IsActive` が偽、その後の `Move(0,0)` は `InvalidOperationException`。
  - 合計 17 件（10 + 7）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtStrokeTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1060 件** = 1043 + 17）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add line rasterizer and stroke session" -m "Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>" -m "Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU"` → 作業ブランチと main へ push

### Task 4: 履歴（スナップショット、上限 50）

実装モデル: `haiku`（規則と値がすべて決まっている。Rust の `layered_canvas.rs` の `snapshot` / `restore` / `record` / `undo` / `redo` の写し）

**Files:**
- Create: `src/Core/Art/ArtSnapshot.cs`、`src/Core/Art/ArtHistory.cs`、`tests/Core.Tests/Art/ArtHistoryTests.cs`
- Modify: `src/Core/Art/ArtCanvas.cs`、`src/Core/Art/ArtStroke.cs`

**Interfaces:**
- Produces:
  - `internal sealed class ArtSnapshot`: 全レイヤーの（名前、表示、画素の複製）を下から上の順に持ち、選択中レイヤーの添字を持つ。生成後は不変。
  - `internal sealed class ArtHistory`: `internal const int Limit = 50;`、`internal int UndoCount`、`internal int RedoCount`、`internal void Record(ArtSnapshot before)`（積み、上限を超えたら一番古いものを捨て、Redo を空にする）、`internal ArtSnapshot? PopUndo(ArtSnapshot current)`（空なら null。あれば `current` を Redo に積んで取り出す）、`internal ArtSnapshot? PopRedo(ArtSnapshot current)`（空なら null。あれば `current` を Undo に積み、上限を適用して取り出す）。
  - `ArtCanvas`: `internal ArtSnapshot Capture()`、`internal void Restore(ArtSnapshot)`、`public bool Undo()`、`public bool Redo()`、`public bool CanUndo`、`public bool CanRedo`、`public int UndoCount`。`Paint` / `Erase` / `Fill` は「編集前に `Capture`、`*Core` を呼び、変更があった（true / 0 より大きい）ときだけ `Record`」に変える。`ArtStroke` は最初の変更の直前に 1 回だけ `Capture` し、`End()` で変更が 1 つでもあれば `Record` を 1 回呼ぶ。
  - ストローク中（`BeginStroke` から `End` まで）の `Undo` / `Redo` / 2 本目の `BeginStroke` は `InvalidOperationException`（Decisions f）。

- [ ] **Step 1: 失敗するテスト**（`ArtHistoryTests`）:
  - `UndoRedo_EmptyHistory_ReturnFalse`（Fact）: 新しいキャンバスで `Undo()` と `Redo()` が `false`、`CanUndo` / `CanRedo` が偽、`UndoCount == 0`、画素は変わらない。
  - `PaintUndoRedo_RoundTrips`（Fact）: `Paint(1,1,red)`、`Undo()` が `true` で `(1,1)` が透明、`Redo()` が `true` で `red`、もう一度 `Redo()` は `false`。
  - `Paint_SameColor_DoesNotRecord`（Fact）: 同じ色を 2 回描いて `UndoCount == 1`。
  - `Paint_TransparentOnTransparent_DoesNotRecord`（Fact）: `Erase(0,0)` と `Paint(0,0,Transparent)` の後 `UndoCount == 0`、`CanRedo` は変わらない。
  - `NewEdit_ClearsRedo`（Fact）: `Paint`、`Undo`、別の画素へ `Paint` の後 `CanRedo` が偽。
  - `History_KeepsOnlyLatest50`（Fact）: 画素 i = 0..59 を（x = i % 16、y = i / 16）`red` で描く。`UndoCount == 50`。`Undo()` を続けて 50 回すべて `true`、51 回目は `false`。そのあと画素 0..9 は `red` のまま、10..59 は透明。
  - `Stroke_IsSingleUndoStep`（Fact）: `BeginStroke(Paint, red)`、`Move(2,2)`、`Move(5,2)`、`End()` の後 `UndoCount == 1`。`Undo()` で 4 画素が一度に透明、`Redo()` で 4 画素が戻る。
  - `Stroke_WithoutChanges_DoesNotRecord`（Fact）: `(2..5,2)` を `red` で描いた後（`UndoCount == 4`）、同じ色のストロークで同じ範囲をなぞって `End()` → `UndoCount == 4` のまま。
  - `Fill_IsSingleUndoStep`（Fact）: `Fill(0,0,red)` が `256`、`UndoCount == 1`、`Undo()` で全画素が透明。
  - `Fill_WithoutChanges_DoesNotRecord`（Fact）: 全面 `red` の後に `Fill(3,3,red)` が `0`、`UndoCount` は 1 のまま。
  - `Snapshot_IsDeepCopy`（Fact）: `Paint(1,1,red)`、`Undo()`、`Redo()`、`Paint(1,1,blue)`、`Undo()` で `(1,1)` が `red`（`blue` ではない）。
  - `Erase_IsUndoable`（Fact）: `red` を描き `Erase` → `Undo()` で `red` に戻る。
  - `Stroke_OpenStroke_BlocksUndoRedoAndSecondStroke`（Fact）: `BeginStroke` 後、`Undo()`、`Redo()`、`BeginStroke(...)` がそれぞれ `InvalidOperationException`。`End()` の後は `Undo()` が通る。
  - 合計 13 件（上から 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtHistoryTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。既存の Task 1〜3 のテストが引き続き通ること。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1073 件** = 1060 + 13）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add snapshot history with a limit of 50" -m "Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>" -m "Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU"` → 作業ブランチと main へ push

### Task 5: レイヤー操作

実装モデル: `haiku`（`layered_canvas.rs` の写し。規則と例外の種類、テストの値をすべて固定した）

**Files:**
- Create: `tests/Core.Tests/Art/ArtLayersTests.cs`
- Modify: `src/Core/Art/ArtCanvas.cs`

**Interfaces:**
- Produces（`ArtCanvas` に追加）: `public const int MaxLayers = 64;`、`public enum LayerMove { Up, Down }`（`namespace SandBox.Core.Art`）、`public void AddLayer(string name)`、`public void SelectLayer(string name)`、`public void RemoveLayer(string? name = null)`、`public bool SetLayerVisible(bool visible, string? name = null)`、`public bool IsLayerVisible(string? name = null)`、`public bool RenameLayer(string newName, string? name = null)`、`public bool MoveLayer(LayerMove direction, string? name = null)`、`public ArtColor SampleLayer(string name, int x, int y)`。`name` が null なら選択中のレイヤー。規則は Decisions c、d。`AddLayer` は最上段に追加し選択して表示。`MoveLayer(Up)` は 1 つ上と入れ替え（端なら `false`）、選択中のレイヤーは同じレイヤーのまま。`SetLayerVisible` は同じ値なら `false`。`RenameLayer` は同名なら `false`。`SelectLayer` 以外は変更があったときだけ履歴に積む（Task 4 の `Capture` / `Record`）。

- [ ] **Step 1: 失敗するテスト**（`ArtLayersTests`。補助 `Three()` は `layer1`、`layer2`、`layer3` を追加した状態で、選択は `layer3`）:
  - `AddLayer_AppendsAndSelects`（Fact）: `AddLayer("layer2")` で `LayerNames == ["layer1","layer2"]`、`ActiveLayerName == "layer2"`、`IsLayerVisible()` が真、`UndoCount == 1`。
  - `AddLayer_TrimsName`（Fact）: `AddLayer("  ink ")` で `LayerNames[1] == "ink"`。
  - `AddLayer_InvalidName_Throws`（Theory、3 行 `""`、`"   "`、`"layer1"`）: `ArgumentException`、`LayerCount == 1`、`UndoCount == 0`。
  - `AddLayer_OverMaxLayers_Throws`（Fact）: 63 枚追加して 64 枚、さらに 1 枚で `InvalidOperationException`。
  - `SelectLayer_Unknown_Throws`（Fact）: `KeyNotFoundException`。
  - `SelectLayer_ChangesActiveWithoutHistory`（Fact）: `Three()` の後 `SelectLayer("layer1")` で `ActiveLayerName == "layer1"`、`UndoCount` は `Three()` 直後と同じ。
  - `RemoveLayer_LastLayer_Throws`（Fact）: `InvalidOperationException`、`LayerCount == 1`。
  - `RemoveLayer_Unknown_Throws`（Fact）: `KeyNotFoundException`。
  - `RemoveLayer_Active_SelectsFirst`（Fact）: `Three()`（選択 `layer3`）の `RemoveLayer()` で `LayerNames == ["layer1","layer2"]`、`ActiveLayerName == "layer1"`。
  - `RemoveLayer_NonActive_KeepsSelection`（Fact）: `Three()`、`SelectLayer("layer3")`、`RemoveLayer("layer1")` で `ActiveLayerName == "layer3"`、`LayerNames == ["layer2","layer3"]`。
  - `Undo_AfterRemoveLayer_RestoresPixelsOrderVisibilityAndActive`（Fact）: `Three()`。`SelectLayer("layer2")`、`Paint(4,4,red)`、`SetLayerVisible(false,"layer2")`、`SelectLayer("layer3")`、`RemoveLayer("layer2")`。`Undo()` が `true` で `LayerNames == ["layer1","layer2","layer3"]`、`ActiveLayerName == "layer3"`、`IsLayerVisible("layer2")` が偽、`SampleLayer("layer2",4,4) == red`。
  - `Undo_RestoresAllLayersAndSelection`（Fact）: `layer1` に `Paint(0,0,red)`、`AddLayer("layer2")`、`Paint(1,1,blue)`、`Undo()` ×2 で `LayerCount == 1`、`SampleLayer("layer1",0,0)` は透明。`Redo()` ×2 で `layer2` が戻り選択は `layer2`、`SampleLayer("layer2",1,1) == blue`。
  - `RenameLayer_KeepsOrderAndSelection`（Fact）: `Three()`、`RenameLayer("top","layer3")` が `true`、`LayerNames == ["layer1","layer2","top"]`、`ActiveLayerName == "top"`。`Undo()` で `layer3` に戻る。
  - `RenameLayer_SameName_ReturnsFalseWithoutHistory`（Fact）: `false`、`UndoCount` は変わらない。
  - `RenameLayer_DuplicateOrEmpty_Throws`（Fact）: `RenameLayer("layer1","layer2")` は `ArgumentException`（重複）、`RenameLayer(" ")` は `ArgumentException`。
  - `MoveLayer_UpAndDown_SwapsAndKeepsSelection`（Fact）: `Three()`、`SelectLayer("layer2")`、`MoveLayer(Up)` が `true` → `LayerNames == ["layer1","layer3","layer2"]`、`ActiveLayerName == "layer2"`。`MoveLayer(Down,"layer3")` が `true` → `["layer3","layer1","layer2"]`。
  - `MoveLayer_AtEdge_ReturnsFalseWithoutHistory`（Fact）: 最上段を `Up`、最下段を `Down` で `false`、`UndoCount` は変わらない。
  - `SetLayerVisible_ToggleIsUndoable`（Fact）: `SetLayerVisible(false)` が `true`、`IsLayerVisible()` が偽、`Undo()` で真に戻る。
  - `SetLayerVisible_SameValue_ReturnsFalseWithoutHistory`（Fact）: `SetLayerVisible(true)` が `false`、`UndoCount == 0`。
  - `LayerQueries_UnknownName_Throw`（Fact）: `IsLayerVisible("x")`、`SampleLayer("x",0,0)` が `KeyNotFoundException`。`SampleLayer("layer1",16,0)` は `ArgumentOutOfRangeException`。
  - `Paint_AffectsOnlyActiveLayer`（Fact）: `layer1` に `Paint(0,0,red)`、`AddLayer("layer2")`、`Paint(1,0,blue)`。`SampleLayer("layer1",1,0)` は透明、`SampleLayer("layer2",0,0)` は透明。
  - `Fill_UsesActiveLayerOnly_NotComposite`（Fact）: `layer1` を `Fill(0,0,red)`（256）、`AddLayer("layer2")`、`Fill(0,0,blue)` が `256`（下の `red` に邪魔されない）。`SampleLayer("layer1",0,0) == red`。
  - `Redo_RestoresRemovedLayerState`（Fact）: `Three()`、`RemoveLayer("layer2")`、`Undo()`、`Redo()` で `LayerNames == ["layer1","layer3"]`。
  - `HiddenLayer_StillReceivesEdits`（Fact）: `SetLayerVisible(false)` の後 `Paint(2,2,red)` が `true`、`SampleLayer("layer1",2,2) == red`。
  - 合計 26 件（Theory 3 行 + Fact 23 件）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtLayersTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1099 件** = 1073 + 26）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add layer add/select/remove/rename/move/visibility" -m "Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>" -m "Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU"` → 作業ブランチと main へ push

### Task 6: アルファ合成

実装モデル: `sonnet`（丸めの式の移植と、レイヤー順・表示・透明の扱いの判断）

**Files:**
- Create: `tests/Core.Tests/Art/ArtCompositeTests.cs`
- Modify: `src/Core/Art/ArtColor.cs`、`src/Core/Art/ArtCanvas.cs`

**Interfaces:**
- Produces:
  - `ArtColor`: `public static ArtColor Over(ArtColor source, ArtColor destination)`（`source` が上、`destination` が下）。`alpha_composite.rs` の `blend_over` を写す。定数 `PRECISION_BITS = 7`。`Div255(v) = ((v >> 8) + v) >> 8`（`uint`）。`source.A == 0` なら `destination` を返す。それ以外: `outA255 = sA * 255 + dA * (255 - sA)`、`sW = sA * 255 * 255 * (1 << 7) / outA255`（整数除算）、`dW = 255 * (1 << 7) - sW`。各チャンネル `c = Div255(s * sW + d * dW + (0x80 << 7)) >> 7`。アルファは `Div255(outA255 + 0x80)`。すべて `uint` で計算する（最大 約 8.3e6 で収まる）。
  - `ArtCanvas`: `public byte[] CompositeRgba()`（長さ 1024、行優先、画素ごとに R,G,B,A。最初は透明 `(0,0,0,0)` で、表示中のレイヤーを下から上へ `Over(layerPixel, result)` で重ねる。非表示は飛ばす）、`public ArtColor CompositePixel(int x, int y)`（範囲外は `ArgumentOutOfRangeException`）。
- **確認事項（解消済み）:** 丸めの式は Rust 版と Python（Pillow）で同一。実装前に `python3 -I` で Pillow 13.0.0 の `alpha_composite` と上の式を 200,000 組のランダム入力で比較し、不一致 0 を確かめた。仕様書の「Task 5 で確定」はこのタスクで解消。実装者は下のテストの全行が通ることで再確認する。

- [ ] **Step 1: 失敗するテスト**（`ArtCompositeTests`）:
  - `Over_MatchesReferenceVectors`（Theory、16 行。順序は Rust 版と同じ `(above, below, expected)`）。先頭 12 行は `tests/layer_composite.rs` の `VECTORS` の 1〜12 行目、後ろ 4 行は Pillow 13.0.0 で得た値:
    1. `(3,3,0,254)` `(254,2,127,128)` → `(4,3,0,255)`
    2. `(10,20,30,0)` `(200,100,50,77)` → `(200,100,50,77)`
    3. `(10,20,30,255)` `(200,100,50,77)` → `(10,20,30,255)`
    4. `(10,20,30,128)` `(0,0,0,0)` → `(10,20,30,128)`
    5. `(255,255,255,1)` `(0,0,0,255)` → `(1,1,1,255)`
    6. `(0,0,0,254)` `(255,255,255,255)` → `(1,1,1,255)`
    7. `(255,0,0,128)` `(0,0,255,128)` → `(170,0,85,192)`
    8. `(2,0,1,0)` `(109,254,127,254)` → `(109,254,127,254)`
    9. `(1,31,203,127)` `(2,2,157,92)` → `(1,23,191,173)`
    10. `(127,1,105,254)` `(238,232,127,124)` → `(127,1,105,254)`
    11. `(128,175,147,37)` `(254,129,255,1)` → `(131,174,149,38)`
    12. `(160,129,233,1)` `(242,33,128,228)` → `(242,33,128,228)`
    13. `(10,20,30,128)` `(200,100,50,255)` → `(105,60,40,255)`
    14. `(100,150,200,10)` `(50,60,70,20)` → `(67,91,114,29)`
    15. `(10,20,30,1)` `(200,100,50,255)` → `(199,100,50,255)`
    16. `(10,20,30,254)` `(200,100,50,255)` → `(11,20,30,255)`
    （行 2、8 が「上が透明なら下をそのまま」、行 4 が「下が透明なら上をそのまま」。Review Focus 5。実装者は行 1〜12 を `/home/user/tomiya7688/dot_editor/rust/crates/hyper-dot-core/tests/layer_composite.rs` の 8〜19 行目と見比べて写し間違いがないことを確かめる。）
  - `Composite_EmptyCanvas_AllZeroBytes`（Fact）: `CompositeRgba()` の長さ 1024、すべて 0。
  - `Composite_TwoLayers_UpperOverLower`（Fact）: `layer1` の `(0,0)` を `(200,100,50,255)`、`AddLayer("layer2")` の `(0,0)` を `(10,20,30,128)` → `CompositePixel(0,0) == (105,60,40,255)`。
  - `Composite_ReorderedLayers_ChangesResult`（Fact）: 上と同じ状態で `MoveLayer(Down)`（`layer2` を下へ）→ `CompositePixel(0,0) == (200,100,50,255)`。
  - `Composite_ThreeLayers_BottomToTop`（Fact）: 下から `(255,0,0,128)`、`(0,0,255,128)`、`(0,255,0,128)` を `(0,0)` に置く → `CompositePixel(0,0) == (36,146,73,224)`（途中は `(85,0,170,192)`。上 2 枚だけのとき）。
  - `Composite_UntouchedUpperLayer_LeavesBelow`（Fact）: `layer1` が `(200,100,50,255)`、`layer2` は何も描かない → `CompositePixel(0,0) == (200,100,50,255)`。
  - `Composite_UpperPixelAlpha0_LeavesBelow`（Fact）: `layer2` に `red` を描いた後 `(9,9,9,0)` を描いて透明に戻し → `CompositePixel(0,0)` は下の `(200,100,50,255)`。`CompositeRgba()` の 4 バイト全部も同じ。
  - `Composite_HiddenLayer_IsSkipped`（Fact）: 2 枚重ねの状態で `SetLayerVisible(false,"layer2")` → `(200,100,50,255)`。`SetLayerVisible(true,"layer2")` で `(105,60,40,255)`。
  - `Composite_HiddenActiveLayer_StillPaintable`（Fact）: 選択中のレイヤーを非表示にして `Paint(5,5,red)` が `true`、`CompositePixel(5,5)` は透明、再表示で `red`。
  - `CompositeRgba_Layout_IsRowMajorRgba`（Fact）: 単独レイヤーの `(3,2)` に `(1,2,3,4)` → バイト 140〜143 が `1,2,3,4`、他のバイトはすべて 0（（2 * 16 + 3）* 4 = 140）。
  - `CompositePixel_OutOfRange_Throws`（Fact）: `(16,0)` で `ArgumentOutOfRangeException`。
  - 合計 26 件（Theory 16 行 + Fact 10 件）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtCompositeTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS。**1125 件** = 1099 + 26。あわせて `bash tools/license-check/check.sh` が通ること、`git diff --stat` に `src/Core/Art` と `tests/Core.Tests/Art` 以外が無いこと。
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add bottom-to-top alpha compositing" -m "Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>" -m "Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU"` → 作業ブランチと main へ push

## NOT RUN

この段階は Core だけで Godot を使わない。実行できるのは上のテストとビルドだけ。エディタ画面・入力・見た目は段階 4 の範囲で、この計画では扱わない。
