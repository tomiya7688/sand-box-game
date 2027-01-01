# アートエディタ キャンバスの大きさ（16 / 32 / 64）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** アートエディタのキャンバスを「作成時に選ぶ正方形（辺 16 / 32 / 64、既定 32）」にする。選んだ辺は `.art.json` の `width` と `height` に保存し、ゲームの atlas には最近傍の整数倍拡大で固定の 64 画素の升に入れる。手続きの模様の升は 4 倍拡大して今と同じ見た目にする。

**Architecture:** `ArtCanvas` が辺を持ち（コンストラクタ引数、作成後は変えない）、`ArtLayer`・`ArtSnapshot`・`FloodFill`・`ArtCanvasGeometry`・`PngEncoder`・`ArtProjectJson` は辺を `ArtCanvas`／`ArtLayer` から受け取る。atlas は `TextureAtlasLayout.TileSize = 64`・`AtlasSize = 256` の 1 種類の升に統一し、拡大は Core の純粋関数 `ScaleRgbaNearest` で行う。`CellUv` と `ChunkMesher` の UV 計算は式のまま（升の定数が変わるだけ）。Godot 層は `ArtTileLoader`（PNG の実寸を読む）、`ArtCanvasView`（辺で拡縮）、`ArtEditorScreen`（作成時の辺の選択）だけを変える。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)

**Spec:** `docs/superpowers/specs/2026-12-14-art-editor-design.md` の **第 6A 章**（第 7 章の保存形式、第 8 章の atlas、第 6 章の履歴の容量を置き換える）。本文の 16x16 固定の記述は Task 7 で直す。見た目の根拠は `2026-12-15-block-look-references.md`。

## Global Constraints

- `src/Core` は Godot の名前空間を参照しない（`ArtCanvas`・`ArtSnapshot`・`FloodFill`・`TextureAtlasLayout.ScaleRgbaNearest` は Core の純粋なコード）。
- 選べる辺は **16 / 32 / 64 だけ**。既定は 32、最大は 64。`width == height`。2 の冪に限り、24 や 48 は許さない（第 6A 章の Ruling）。
- 保存形式 `sandbox-art` は **version 1 のまま**（版を上げない）。検証を「`width` は 16・32・64 のいずれか、かつ `height == width`」へ広げるだけ。16 の既存ファイルは変換なしでそのまま読める（移行処理は書かない）。失敗したら読み込みエラーで、編集中の絵は置き換えない。
- JSON の重複キー・NaN・入れ子の深さ（128）の拒否、レイヤー数の上限 64、色の書式、書き込みの一時ファイル方式は変えない。`1.0` や `"16"` のような整数でない `width`・`height` は拒否する（今の `RequireInteger` と同じ）。
- atlas は「最大辺（64）の固定の升」に絵を最近傍で `64 / n` 倍して入れる。辺ごとの UV 拡縮は採らない。`TileSize` 16 → 64、`AtlasSize` 64 → 256、`Columns`×`Rows` は 4x4 のまま、`ArtCapacity` は 11 のまま。
- 手続きの升（`ProceduralTile`）は 16 画素で作り、最近傍で 4 倍にして 64 の升に置く。`ProceduralTile.Size` は 16 のまま（生成の格子）。見た目は今と同じ。
- `ArtTile` は辺を持ち、検証は「辺が 16・32・64、かつ `Rgba.Length == 辺 × 辺 × 4`」。違えば `BuildRgba` が `ArgumentException`。
- `ArtTileLoader`（Godot）は読んだ PNG の実寸を `ArtTile` に渡す。正方形でない・16/32/64 でない・読めない PNG は警告して灰色の升（読み込みは落とさない）。
- 履歴の上限は 50 件のまま。1 スナップショット（1 レイヤー）は 辺 16 / 32 / 64 で 1 KiB / 4 KiB / 16 KiB。差分方式にはしない。
- `ArtCanvas.MaxLayers = 64`、`ArtHistory.Limit = 50` は変えない。
- 識別子は英語、コメントは日本語。各タスクの終わりでコミットする。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`。Godot 層は `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj --nologo -v q` で 0 エラー・0 警告を確かめる。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も同じコミットへ進める（CLAUDE.md §4: `git fetch` → 必要なら rebase → `git push origin HEAD:refs/heads/ccr-59a6814a-w3dcsv` と `git push origin HEAD:refs/heads/main`、force は使わない）。新しいファイルを足したら `bash tools/license-check/check.sh` が通ること。
- `docs/superpowers/specs/2026-12-13-visual-design.md` は別の作業が編集中の可能性がある。**触らない、コミットしない。**
- Core テスト数: 基準は **1429 件**（`d62bee9` で実測）。この計画が足すのは各タスクに列挙したテストだけで合計 83 件。最終の期待値は 1429 + 83 = **1512**。既存テストは期待値を変えずに辺を明示するだけなので件数は変わらない（Theory は行ごとに 1 件と数える）。
- エンジン上の確認（Godot エディタの表示・描画・操作）はヘッドレスでは確認できない。報告では実行したものだけを書き、未実行は「未実施（NOT RUN）」と書く（CLAUDE.md §5・§8）。

## Decisions

- Ruling: `new ArtCanvas()` の既定の辺は **32**（`ArtCanvas.DefaultSize`）— 第 6A 章の既定。16 を既定にすると 6A と食い違う — 外れた場合: 定数 1 つ。16 を前提にする既存テストは `new ArtCanvas(16)` と明示して残す。
- Ruling: `ArtCanvas.Size` は定数をやめてインスタンスのプロパティにする — 1 プロセスに 16 と 32 と 64 の絵が同居する（読込、atlas）ため定数では持てない — 外れた場合: なし。`ArtCanvas.Size` を使う箇所（src 9 ファイル、tests 5 ファイル）の置き換えが 1 度に要る。
- Ruling: `ArtTile` の辺は**省略不可**の 3 つ目の引数 `int Size`（既定値なし）— 既定 16 を置くと 32 の絵を黙って 16 として扱い、`BuildRgba` の長さ検査でしか見つからない — 外れた場合: 呼び出し 3 か所（`ArtTileLoader`、テスト 2 か所）に引数を足す手間。
- Ruling: 既存の 16 の `.art.json` / PNG の移行処理は書かない — version 1 の定義に `width`・`height` が既にあり、読み込みは 16 を引き続き通す。PNG の実寸は `ArtTileLoader` が読む — 外れた場合: 古い版のゲームが 32/64 のファイルを開くと「width が不正」。互換が要るなら version 2。
- Ruling: キャンバスの辺は作成後に変えられない（「新規作成」は新しい `ArtCanvas` に差し替える）。描きかけの絵の拡大・縮小はしない — 拡大縮小は再サンプリング方式の判断が要り、第 6A 章の範囲外 — 外れた場合の費用: 描いた後に辺を変えたい要望が出る。別の計画で足す。
- Ruling: 「新規作成」は今の絵を確認なしに捨てる（読込と同じ扱い）— 読込も確認なしで置き換える既存の挙動にそろえる — 外れた場合の費用: 保存していない絵を失う。確認ダイアログを足す（Godot 層の 1 か所）。
- Ruling: `ArtCanvasGeometry.TryCellAt` に引数 `int gridSize` を足す（`ArtCanvas` を渡さない）— Core の座標変換を純粋な数値関数のまま保つ — 外れた場合: 呼び出しは `ArtCanvasView` の 1 か所と既存テストの行の修正だけ。
- Ruling: キャンバス表示のセル < 4 画素のとき格子線を描かない — 64 の辺で線が地の色を潰すため — 外れた場合: 見た目だけ。しきい値は定数 1 つ。
- Ruling: `ProceduralTile.Size` は 16 のまま。拡大率は `TextureAtlasLayout.ProceduralScale = TileSize / ProceduralTile.Size`（= 4）— 模様の生成（ハッシュ・座標）を変えない — 外れた場合: 模様を 64 画素で作り直すなら `ProceduralTile` の全テストの期待値が変わる。

## 触らない 16（取り違え防止）

次の `16` は画素の辺ではないので変えない: `ArtColorHex.cs` の 16 進、`ArtPalette.cs` の「16 色」と `ArtPaletteTests`、`PngEncoder.cs` の `<< 16`・`>> 16` とそのテストのビット演算、`ProceduralTile.cs` の `Size = 16`・`h >> 16`、`ProceduralTileTests` の期待値、`ArtHistory.Limit`、`ArtCanvas.MaxLayers = 64`（レイヤー数）、`ArtCapacity = 11`。

## 変えるべき 16 の一覧（grep の結果。各タスクが担当する）

| 場所 | 内容 | タスク |
|---|---|---|
| `src/Core/Art/ArtCanvas.cs` 15 行 | `public const int Size = 16` | 1 |
| 同 57–60 行、446 行 | 合成の長さ 1024 の注記、「0〜15」の注記、`Size` の使用（`Sample`、`CompositeRgba`、`SampleLayer`、`PaintCore`、`CheckInRange`、`CopyLayer`） | 1 |
| `src/Core/Art/ArtLayer.cs` 7、23 行 | `PixelCount = Size * Size`、「長さ 256」「y * 16 + x」 | 1 |
| `src/Core/Art/ArtSnapshot.cs` | `new ArtLayer(...)`（辺なし） | 1、2 |
| `src/Core/Art/ArtCanvasGeometry.cs` 6、20 行 | 「0..15」、`ArtCanvas.Size` | 1 |
| `src/Core/Art/ArtEditorSession.cs` 62 行 | 範囲検査 `ArtCanvas.Size` | 1 |
| `src/Core/Art/FloodFill.cs` 10 行 | `const int size = ArtCanvas.Size` | 1 |
| `src/Core/Art/PngEncoder.cs` 60 行 | `Encode(canvas)` が `ArtCanvas.Size` | 1 |
| `src/Core/Art/ArtProjectJson.cs` 35、36、60、63、217、218、258、301–312、337 行 | `width`・`height` の書き込みと検証、`new ArtCanvas()`、行・列数、画素の添字、「16 x 16」の注記（52 行） | 1（コンパイル最小）、3 |
| `src/Core/Art/ArtTile.cs` 4 行 | 「16 × 16 の行優先 RGBA（1024 バイト）」と引数 | 4 |
| `src/Core/Rendering/Visual/TextureAtlasLayout.cs` 6、19、22、141–142、148、185–186、199、214 行 | `TileSize = 16`、`AtlasSize = 64`、`ArtRgbaLength`、「1024 バイト」の検査、絵のコピー、`ScaleArtCellsForGain` のループ、注記 | 4 |
| 同 `BuildPixels`（127–139 行） | 16 画素の模様を 1 対 1 で置いている | 4 |
| `src/Godot/Visual/ArtTileLoader.cs` 9、12、24、52、62 行 | `Size = TileSize`、「16x16 でない」警告、`Fallback()` | 4 |
| `src/Godot/Art/ArtCanvasView.cs` 7、18、37、39、47、53、58、71、85 行（`ArtCanvas.Size` 8 か所と `* 8`） | 描画・セル・最小の大きさ・格子線 | 5b |
| `src/Godot/Main.cs` 174 行 | `new ArtEditorSession()`（既定の 32 になる。コード変更なし、確認のみ） | 5b |
| `tests/Core.Tests/Art/` の `ArtCanvasBasicsTests`、`ArtFillTests`、`ArtHistoryTests`、`ArtStrokeTests`、`ArtCanvasStrokeGuardTests`（`ArtCanvas.Size` 計 18 行）、`ArtCompositeTests`（54、158 行）、`ArtLayersTests`（270、289、294 行）、`ArtEditorSessionTests`（128、142、167、180 行）、`ArtCanvasGeometryTests`（TryCellAt の全行）、`ArtProjectJsonSaveTests`（20–30 行）、`ArtProjectJsonLoadTests`（27、57、73–74、99–101 行）、`PngEncoderTests`（254、276–289 行）、`ArtFileStoreTests`（35 行） | 16 を前提にした期待値 | 1、3 |
| `tests/Core.Tests/TextureAtlasRgbaTests.cs`（9–25、39–87、100、145–147 行）、`TextureAtlasLayoutTests.cs`（82–125 行）、`ArtAtlasIntegrationTests.cs`（43、61、63 行）、`ChunkMesherArtTests.cs`（103–104 行は値が範囲内で変更不要。確認のみ） | `TileSize`・`AtlasSize`・1024・4096 | 4 |
| `tests/visual/fixtures/mods/arttest/textures/*.png` | 16x16 の PNG（そのまま読める。変更不要） | 6 |
| `docs/superpowers/specs/2026-12-14-art-editor-design.md` 本文 | 16x16 固定の記述（10、38、47、55、73、77–78、87、92、141、158、186、203、213、228、230、245、253 行） | 7 |

数え方: src の「画素の辺」としての 16 は、定数 `Size = 16`（`ArtCanvas`）、`TileSize = 16`、`AtlasSize = 64`、`ProceduralTile.Size = 16`（変えない）の 4 定義と、`ArtCanvas.Size` を使う箇所 約 30、注記の 16 が約 15。tests は `ArtCanvas.Size` 18 行と、16・15・256・1024・4096・64 を前提にした行 約 70。タスクごとの「テストを赤→緑にする」手順で残りを拾う（grep の取りこぼしは、全テスト実行の失敗で見つかる）。

## Review Focus

- `ArtCanvas.Restore` が別の辺のスナップショットを受けない（Task 2）。`ArtProjectJson` が `new ArtCanvas(size)` に `Restore` するとき辺が一致している。
- JSON の検証の順序: `width` → `height == width` → レイヤー → 行・列。失敗時に編集中の絵が置き換わらない（`TryLoad` の契約）。16 の既存ファイルのバイト列が読めて、再保存で同じ文字列になる。
- `ScaleRgbaNearest` の添字（出力 (x, y) ← 入力 (x / 倍率, y / 倍率)）と、`BuildPixels` の 4 倍拡大が同じ規則であること。
- `UvInCell` の式が `TileSize = 64` でも升の内側（半画素の内側）に収まる。ミップマップで隣の升が混ざる深さは 16 の時より深くなる（良い方向）。
- `ArtTileLoader` が 16/32/64 以外・非正方形・読めない PNG で例外を出さず灰色の升にする。
- 「触らない 16」を誤って変えていない。
- 実行していない確認（エンジン上の見た目）を済みと書いていない。

---

### Task 1: キャンバスに辺を持たせる（検証つき）と、辺に依存する Core の関数

**Tier:** 標準（複数ファイルにまたがり、既存テストの修正がある）

**Files:**
- Modify: `src/Core/Art/ArtCanvas.cs`、`src/Core/Art/ArtLayer.cs`、`src/Core/Art/ArtSnapshot.cs`、`src/Core/Art/ArtCanvasGeometry.cs`、`src/Core/Art/ArtEditorSession.cs`、`src/Core/Art/FloodFill.cs`、`src/Core/Art/PngEncoder.cs`、`src/Core/Art/ArtProjectJson.cs`（コンパイルが通る最小の変更だけ。読み込みは当面 16 のまま）
- Modify（辺を明示するだけ。期待値は変えない）: `tests/Core.Tests/Art/ArtCanvasBasicsTests.cs`、`ArtFillTests.cs`、`ArtHistoryTests.cs`、`ArtStrokeTests.cs`、`ArtCanvasStrokeGuardTests.cs`、`ArtCompositeTests.cs`、`ArtLayersTests.cs`、`ArtEditorSessionTests.cs`、`ArtCanvasGeometryTests.cs`、`ArtProjectJsonSaveTests.cs`、`ArtProjectJsonLoadTests.cs`、`PngEncoderTests.cs`
- Create: `tests/Core.Tests/Art/ArtCanvasSizeTests.cs`

**Interfaces (produces):**

```csharp
// ArtCanvas
public const int MinSize = 16;
public const int MaxSize = 64;
public const int DefaultSize = 32;
public static IReadOnlyList<int> AllowedSizes { get; }          // { 16, 32, 64 }
public static bool IsAllowedSize(int size);                      // 16/32/64 だけ true
public ArtCanvas(int size = DefaultSize);                        // 許されない辺は ArgumentOutOfRangeException(paramName: "size")
public int Size { get; }                                         // 旧 const を置き換える

// ArtLayer
internal ArtLayer(string name, int size);                        // Pixels.Length == size * size
public int Size { get; }

// ArtCanvasGeometry（gridSize を cellSize の次に追加）
public static bool TryCellAt(float pointX, float pointY, float originX, float originY,
    float cellSize, int gridSize, out int x, out int y);          // 0..gridSize-1 に収まれば true

// ArtSnapshot（コンストラクタの引数は変えない。辺は layers[0].Size から取り、CreateLayers がその辺で作る）
```
> 注記（#241）: `ArtCanvas.MaxSize` は実装では意図的に削除済み（`src/Core/Art/ArtCanvas.cs` には `MinSize = 16`・`DefaultSize = 32` があり、許可は 16・32・64 で `IsAllowedSize` が判定する）。この計画の `MaxSize` の記述は古い。

**Consumes:** なし。

- [ ] **Step 1: 失敗するテストを書く** — `tests/Core.Tests/Art/ArtCanvasSizeTests.cs`（28 件）。名前と値:
  - `DefaultSize_Is32`: `Assert.Equal(32, ArtCanvas.DefaultSize)`、`Assert.Equal(32, new ArtCanvas().Size)`。
  - `Constructor_AcceptsAllowedSizes`（Theory 16・32・64）: `Size == size`、`CompositeRgba().Length == size*size*4`（1024・4096・16384）、`LayerCount == 1`。
  - `Constructor_RejectsOtherSizes`（Theory -16・0・8・15・17・24・48・128）: `ArgumentOutOfRangeException`、`ParamName == "size"`。
  - `AllowedSizes_AreExactly16_32_64`: `ArtCanvas.AllowedSizes` が `{16, 32, 64}` と等しい。`IsAllowedSize` は 16・32・64 が true、0・15・24・48・65・128 が false。
  - `Paint_BoundsFollowSize`（Theory 16・32・64）: `Paint(size-1, size-1, Red)` が true、`Paint(size, 0, Red)` が false、`Sample(size, 0)` が `ArgumentOutOfRangeException`、`CompositePixel(0, size)` が `ArgumentOutOfRangeException`。
  - `Fill_WholeLayerChangesSizeSquared`（Theory 16→256、32→1024、64→4096）: 空のキャンバスで `Fill(0,0,Red)` の戻り値が期待値。範囲外 `Fill(size, 0, Red)` は 0。
  - `TryCellAt_UsesGridSize`（Theory、ArtCanvasGeometryTests ではなくこのクラスに置く）: `(319.9f, 0f, 0f, 0f, 10f, 32)` → true・x=31、`(320f, 0f, 0f, 0f, 10f, 32)` → false、`(511.9f, 0f, 0f, 0f, 8f, 64)` → true・x=63、`(512f, 0f, 0f, 0f, 8f, 64)` → false。
  - `Session_PointerDown_BoundsFollowCanvasSize`: `new ArtEditorSession(new ArtCanvas(32))` で `PointerDown(31,31)` + `ReleasePointer()` が描ける（`Canvas.Sample(31,31)` が既定色）、`PointerDown(32,0)` + `ReleasePointer()` は何も描かない（`CanUndo` が増えない）。
  - `Session_PointerDown_64_AcceptsLastCell`: 辺 64 で `PointerDown(63,63)` が描ける。
  - `Png_Encode_Canvas_HeaderMatchesSize`（Theory 16・32・64）: `PngEncoder.Encode(new ArtCanvas(size))` の 16–19 バイト目（IHDR の幅、ビッグエンディアン）と 20–23 バイト目（高さ）が `size`。
- [ ] **Step 2: 実行して失敗を確かめる**（コンパイルエラーで赤）。
- [ ] **Step 3: 実装する。**
  - `ArtCanvas`: `const Size` を削除。`MinSize`/`MaxSize`/`DefaultSize`/`AllowedSizes`/`IsAllowedSize`/コンストラクタ/`Size` を足す。`_layers.Add(new ArtLayer(DefaultLayerName, Size))`。`Sample`・`CompositeRgba`・`CompositePixel`・`SampleLayer`・`PaintCore`・`CheckInRange`・`CopyLayer`（レイヤー複製）・`AddLayer`（`new ArtLayer(trimmed, Size)`）の `Size` を インスタンスのものに。注記（「長さ 1024」「0〜15」）を直す。
  - `ArtLayer`: コンストラクタに `size`、`PixelCount` をやめて `size * size`。注記を直す。
  - `ArtSnapshot`: `CreateLayers` で `new ArtLayer(state.Name, _size)`（`_size` は private、`layers[0].Size`）。
  - `ArtCanvasGeometry.TryCellAt`: `gridSize` を足し、`ArtCanvas.Size` を `gridSize` に。`gridSize` が 1 未満なら `ArgumentOutOfRangeException`。
  - `ArtEditorSession` 62 行: `Canvas.Size` を使う。
  - `FloodFill`: `int size = layer.Size`（`const` をやめる）。
  - `PngEncoder.Encode(ArtCanvas)`: `canvas.Size`。
  - `ArtProjectJson`: `Save` は `canvas.Size`、読みは**当面**の `private const int LegacySize = 16` を使い、`new ArtCanvas(LegacySize)`、各行・列の検査と添字を `LegacySize` に（Task 3 で外す）。
- [ ] **Step 4: 既存テストを直す。** 方針: `ArtCanvas.Size` のループは `canvas.Size`。16 を前提にする期待値（上の表のテスト）は、そのテストの `new ArtCanvas()` を `new ArtCanvas(16)` にする（**期待値は変えない**）。`ArtCanvasGeometryTests` の全行に `gridSize` を足す（既存の行は 16、`TryCellAt_Outside_*` も 16）。全テストを実行し、残った失敗は同じ方針で直す。
- [ ] **Step 5: 全体を実行する** — `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` が緑、件数は 1429 + 28 = **1457**。`dotnet build SandBoxGame.csproj --nologo -v q` が 0 エラー・0 警告（Godot 層は Task 5b まで `ArtCanvas.Size` を使っているのでここは**失敗する**。失敗する場合は `ArtCanvasView.cs` の `ArtCanvas.Size` を `_session.Canvas.Size` に直す最小の変更だけ入れる。本格的な直しは Task 5b）。
- [ ] **Step 6: `bash tools/license-check/check.sh` → コミット** `feat(core): ArtCanvas の辺を引数にする（16/32/64、既定 32）`（日本語で書く）。

---

### Task 2: スナップショットと履歴の辺

**Tier:** 定型（2 ファイル、値はすべて指定済み）

**Files:**
- Modify: `src/Core/Art/ArtSnapshot.cs`、`src/Core/Art/ArtCanvas.cs`（`Restore` だけ）
- Create: `tests/Core.Tests/Art/ArtHistorySizeTests.cs`

**Interfaces (produces):**

```csharp
// ArtSnapshot
internal int Size { get; }                                       // 全レイヤーの辺
// コンストラクタ: layers が空、または辺が揃っていなければ ArgumentException

// ArtCanvas.Restore(ArtSnapshot snapshot)
// snapshot.Size != Size なら ArgumentException（状態は変えない）
```

**Consumes:** Task 1 の `ArtLayer(string, int)`、`ArtCanvas(int)`、`ArtCanvas.Size`。

- [ ] **Step 1: 失敗するテストを書く**（10 件）:
  - `Capture_Size_MatchesCanvas`（Theory 16・32・64）: `new ArtCanvas(size).Capture().Size == size`。
  - `UndoRedo_RestoresCornerPixel`（Theory 16・32・64）: `Paint(size-1, size-1, Red)` → `Undo()` で `Sample(size-1,size-1).IsTransparent` → `Redo()` で `Red`。
  - `Undo_AfterFillAt64_RestoresEverything`: 辺 64 で `Fill(0,0,Red) == 4096`、`Undo()` 後に `Sample(0,0)`・`Sample(63,63)` が透明、`Redo()` 後に両方 `Red`。
  - `History_Limit50_Holds_At64`: 辺 64 で 51 画素を別々に `Paint`（`x = i, y = 0`）→ `UndoCount == 50`（`ArtHistory.Limit`）。50 回 `Undo()` した後の `CanUndo` が false。
  - `Restore_SnapshotOfOtherSize_Throws`: `new ArtCanvas(32).Restore(new ArtCanvas(16).Capture())` が `ArgumentException`。その後 `Size == 32` で `LayerCount == 1`。
  - `Snapshot_MixedLayerSizes_Throws`: `new ArtSnapshot(new[] { new ArtLayer("a", 16), new ArtLayer("b", 32) }, 0)` が `ArgumentException`。空の列も `ArgumentException`。
- [ ] **Step 2: 実行して失敗を確かめる。**
- [ ] **Step 3: 実装する。** `ArtSnapshot` に `Size` と検査、`Restore` の先頭に辺の検査。
- [ ] **Step 4: 全体を実行する** — 緑、件数 1457 + 10 = **1467**。
- [ ] **Step 5: license-check → コミット** `feat(core): スナップショットと履歴が辺を持つ（別の辺の復元を拒否）`。

---

### Task 3: sandbox-art version 1 の width / height の読み書き

**Tier:** 標準（検証の順序と文面の判断、既存テストの修正）

**Files:**
- Modify: `src/Core/Art/ArtProjectJson.cs`
- Modify: `tests/Core.Tests/Art/ArtProjectJsonSaveTests.cs`（`ArtCanvas(16)` を明示）、`tests/Core.Tests/Art/ArtProjectJsonLoadTests.cs`（`width-15` の行は残す。`ArtCanvas(16)` を明示）、`tests/Core.Tests/Art/ArtFileStoreTests.cs`
- Create: `tests/Core.Tests/Art/ArtProjectJsonSizeTests.cs`

**Interfaces (produces):**

```csharp
// ArtProjectJson（公開の署名は変えない）
// Save(ArtCanvas) : "width"・"height" に canvas.Size を書く。ほかの並び・書式は変えない
// TryLoad(string, out ArtCanvas?, out string): 検証を次に変える
//   private static int RequireSize(JsonElement root)   // width: 数値で、整数表記（"16"・"1.0" は不可）、16/32/64。違えば FormatException("width は 16・32・64 のいずれかの整数である必要があります。")
//   height: width と同じ値。違えば FormatException("height は width と同じ値である必要があります。")
//   pixels は size 行、各行は size 個。違えば既存の文面の {size} を使う
//   Build は new ArtCanvas(size)
//   Task 1 の LegacySize を削除する
```

**Consumes:** `ArtCanvas(int)`、`ArtCanvas.IsAllowedSize`、`ArtLayer(string, int)`、`ArtSnapshot`。

- [ ] **Step 1: 失敗するテストを書く** — `ArtProjectJsonSizeTests.cs`（19 件）。JSON を作る補助 `MakeJson(int width, int height, int pixelSide)`（`pixelSide` × `pixelSide` の null の行列。レイヤー 1 枚 `layer1`、`active_layer: "layer1"`）をテスト内に書く。
  - `Save_WritesWidthAndHeight`（Theory 16・32・64）: `JsonDocument` で `width == size`、`height == size`、`layers[0].pixels` の行数と各行の個数が `size`。
  - `RoundTrip_KeepsSizeAndPixels`（Theory 16・32・64）: `Paint(size-1, size-1, new ArtColor(10,20,30,128))` → `Save` → `TryLoad` が true、`Size == size`、`Sample(size-1,size-1)` が同じ色、`Save(loaded) == 元の文字列`。
  - `Load_Existing16File_ReadsUnchanged`: 手書きの JSON（`"width":16,"height":16`、16x16 の null の中で `[0][0]` だけ `"#FF0000"`）が `TryLoad` で true、`Size == 16`、`Sample(0,0) == new ArtColor(255,0,0,255)`。`Save(loaded)` を再度 `TryLoad` して `Sample(0,0)` が同じ。
  - `Load_RejectsBadSize`（Theory `(width, height, pixelSide, errorContains)`）: `(48,48,48,"width")`、`(8,8,8,"width")`、`(0,0,16,"width")`、`(128,128,16,"width")`、`(32,16,32,"height")`、`(16,32,16,"height")`、`(64,32,64,"height")` → `TryLoad` が false、`canvas == null`、`error` に `errorContains`。
  - `Load_RejectsWrongRowCountForDeclaredSize`: `width`・`height` 32 で pixels が 16 行 → false、error に `"32"`。
  - `Load_RejectsWrongColumnCountForDeclaredSize`: 32 で 32 行だが先頭行が 16 個 → false、error に `"32"`。
  - `Load_RejectsNonIntegerWidth`: `"width": 32.0` → false。`"width": "32"` → false。
  - `FileStore_Save64_WritesPng64AndLoadsBack`（`ArtFileStoreTests` に追加。19 件目）: 辺 64 の `ArtCanvas` を `Save("big", canvas)` → `Ok`、PNG の 16–19 バイト目が `0,0,0,64`、`TryLoad("big", ...)` が true で `Size == 64`。
- [ ] **Step 2: 失敗を確かめる。**
- [ ] **Step 3: 実装する。** 上の Interfaces どおり。`RequireInteger(root, key, expected)` は `version` のためだけに残す。
- [ ] **Step 4: 既存テストを直す。** `ArtProjectJsonSaveTests` の期待文字列（`"width":16,"height":16`、16 行）は `new ArtCanvas(16)` で保つ。`ArtProjectJsonLoadTests` も同じ。
- [ ] **Step 5: 全体を実行する** — 緑、件数 1467 + 19 = **1486**。
- [ ] **Step 6: license-check → コミット** `feat(core): sandbox-art が width/height を 16/32/64 で読み書きする（version 1 のまま）`。

---

### Task 4: atlas の 64 画素の升、最近傍の拡大、手続きの升の 4 倍

**Tier:** 標準（Core と Godot の複数ファイル、既存テストの大きな修正）

**Files:**
- Modify: `src/Core/Art/ArtTile.cs`、`src/Core/Rendering/Visual/TextureAtlasLayout.cs`、`src/Godot/Visual/ArtTileLoader.cs`
- Modify: `tests/Core.Tests/TextureAtlasRgbaTests.cs`、`tests/Core.Tests/TextureAtlasLayoutTests.cs`、`tests/Core.Tests/ArtAtlasIntegrationTests.cs`
- Create: `tests/Core.Tests/TextureAtlasScaleTests.cs`

**Interfaces (produces):**

```csharp
// ArtTile（record。辺は省略不可）
public sealed record ArtTile(string Name, byte[] Rgba, int Size);

// TextureAtlasLayout
public const int TileSize = 64;                                   // 旧 16
public const int AtlasSize = 256;                                 // 旧 64。Columns = Rows = 4、ArtCapacity = 11 のまま
public const int ProceduralScale = TileSize / ProceduralTile.Size; // = 4
/// 正方形の RGBA を最近傍で targetSize 辺に拡大する。出力 (x, y) は入力 (x / f, y / f)、f = targetSize / sourceSize。
/// targetSize が sourceSize の整数倍でない、rgba.Length != sourceSize*sourceSize*4、辺が 1 未満なら ArgumentException。
/// f == 1 のときも新しい配列（入力と同じ参照を返さない）。
public static byte[] ScaleRgbaNearest(byte[] rgba, int sourceSize, int targetSize);
public static byte[] BuildPixels();     // 長さ AtlasSize*AtlasSize = 65536。模様の升は 16 画素の Generate を 4 倍に拡大、未使用は 232
public static byte[] BuildRgba(IReadOnlyList<ArtTile> arts);     // 絵は art.Size から TileSize へ ScaleRgbaNearest。art.Size が 16/32/64 でない、または Rgba 長が不一致、名前不正・重複、arts > 11 は ArgumentException
// ScaleArtCellsForGain は TileSize のループがそのまま 64 になる（式は変えない）
// UvInCell・CellUv・CellUvFor の式は変えない
```

**Consumes:** `ArtCanvas.IsAllowedSize(int)`（Task 1）。

- [ ] **Step 1: 基準の画像を先に撮る（Task 6 が比べるため）。** 変更前のコミット（`d62bee9`）の作業ツリーで見た目の基準を保存する。手順は Task 6 の Step 1。**Task 4 の実装を始める前に終えること**（NOT RUN のままなら、Task 6 が `git worktree` で `d62bee9` を取り出して撮る）。
- [ ] **Step 2: 失敗するテストを書く** — `TextureAtlasScaleTests.cs`（19 件）と `ArtAtlasIntegrationTests` に 1 件:
  - `Constants_AreTheNewAtlasShape`: `TileSize == 64`、`AtlasSize == 256`、`Columns == 4`、`Rows == 4`、`ArtCapacity == 11`、`ProceduralScale == 4`。
  - `ScaleRgbaNearest_2To4_ReplicatesEachPixel`: 入力 2x2 = (0,0)`{1,2,3,4}`、(1,0)`{5,6,7,8}`、(0,1)`{9,10,11,12}`、(1,1)`{13,14,15,16}`。`ScaleRgbaNearest(in, 2, 4)` の長さ 64。出力 (0,0)(1,0)(0,1)(1,1) がすべて `{1,2,3,4}`、(2,0)(3,1) が `{5,6,7,8}`、(0,2)(1,3) が `{9,10,11,12}`、(2,2)(3,3) が `{13,14,15,16}`。画素 (x,y) の添字は `(y*4+x)*4`。
  - `ScaleRgbaNearest_SameSize_ReturnsEqualCopy`: 辺 16 の 1024 バイトで `Same` でなく `SequenceEqual`。
  - `ScaleRgbaNearest_Rejects`（Theory 3 行: `(3, 4, 長さ 36)`、`(16, 24, 長さ 1024)`、`(16, 64, 長さ 1000)`）: `ArgumentException`。
  - `BuildPixels_LengthIsAtlasSquared`: `65536`。
  - `BuildRgba_Art16_IsScaled4x`: 16 の絵 — (0,0) 赤 `{255,0,0,255}`、(15,15) 青 `{0,0,255,255}`、(8,8) `{1,2,3,128}`、他は `{0,0,0,0}`。`BuildRgba` の出力で升 5（col 1, row 1、原点 x=64, y=64）: x,y が 64..67 の 16 画素がすべて赤、124..127 の 16 画素がすべて青、96..99 の 16 画素が `{1,2,3,128}`、(68,64) は `{0,0,0,0}`。
  - `BuildRgba_Art32_IsScaled2x`: 32 の絵 — (0,0) 赤、(31,31) 青、(16,16) `{9,8,7,255}`。升 5 で 64..65 が赤、126..127 が青、96..97 が `{9,8,7,255}`、(66,64) は `{0,0,0,0}`。
  - `BuildRgba_Art64_IsCopiedAsIs`: 64 の絵、`Rgba[i] = (byte)(i * 7 % 251)`。升 5 の 64x64 の全バイトが一致。
  - `BuildRgba_RejectsBadArtSize`（Theory 4 行: `(Size 8, 長さ 256)`、`(48, 9216)`、`(128, 65536)`、`(32, 1024)`＝長さ不一致）: `ArgumentException`。
  - `BuildRgba_MixedSizesLandInOrder`: 16・32・64 の絵を順に渡し、升 5・6・7 の左上画素（それぞれ (64,64)、(128,64)、(192,64)）が各絵の (0,0) の色になり、右下（(127,127)、(191,127)、(255,127)）が各絵の右下の色になる。
  - `ScaleArtCellsForGain_Works_On64Cells`: 64 の絵が全面 `{110,110,110,200}` → 升 5 の (64,64) と (127,127) が `{100,100,100,200}`、升 0（模様）の画素は `BuildRgba` の値と同じ。
  - `CellUv_ExactValues`（Theory 3 行）: `("speckle",0f,0f)` → (0.001953125f, 0.001953125f)、`("speckle",1f,1f)` → (0.248046875f, 0.248046875f)、`("flat",0f,0f)` → (0.001953125f, 0.251953125f)。
  - `ArtAtlasIntegrationTests` に `ModToMesherToAtlas_32PngSamplesDrawnPixel`: 辺 32 の `ArtCanvas`、(0,0) 赤・(31,31) 青、`PngEncoder.Encode(canvas)` を PNG として置き、`ArtTile("mine", canvas.CompositeRgba(), canvas.Size)` で `BuildRgba`。面の頂点 0 の UV が赤、頂点 2 が青を指す（既存の 16 のテストと同じ書き方）。
- [ ] **Step 3: 実装する。** `ArtTile` に `Size`、`TextureAtlasLayout` の定数と `ScaleRgbaNearest`、`BuildPixels`（`tile[(y / ProceduralScale) * ProceduralTile.Size + x / ProceduralScale]`）、`BuildRgba` の検査（`ArtRgbaLength` を `art.Size` から計算）と拡大コピー、注記。
- [ ] **Step 4: Godot の `ArtTileLoader` を直す。** `Size` 定数を削除。`Image.LoadFromFile` → `Convert(Rgba8)` → 幅と高さが等しく `ArtCanvas.IsAllowedSize(width)` なら `new ArtTile(name, data, width)`（`data.Length != width*width*4` なら警告して灰色）、違えば `GD.PushWarning($"art:{name} の PNG が 16/32/64 の正方形ではありません ({w}x{h}): {path}。灰色の升にします。")`。`Fallback()` は辺 `ArtCanvas.MinSize`（16）の (232,232,232,255) と `Size = 16` を返す。例外を出さない。
- [ ] **Step 5: 既存テストを直す。** `TextureAtlasRgbaTests`: `Tile(name)` が辺 16 の `ArtTile(name, rgba, 16)`、`Px(cellCol, cellRow, x, y)` は `TileSize`/`AtlasSize` を使い、ループの 16 は `TileSize`。絵の升の中身の検査は `ScaleRgbaNearest(art.Rgba, 16, 64)` と比べる。`Repeat(77, 1024)` は辺 16 の絵として `Size = 16` を渡す。`TextureAtlasLayoutTests`: `CellUv_CornersStayInsideCell` の `16f` を `TileSize`、`BuildPixels_HasAtlasSizeSquared` を 65536、`BuildPixels_CellMatchesGenerate` を `expected[(y / 4) * 16 + x / 4]`（`ProceduralScale`）で全 64x64 画素、`BuildPixels_UnusedCellIs232` は 64x64 画素。`ArtAtlasIntegrationTests`: 16 のテストは `new ArtCanvas(16)` と `new ArtTile("mine", canvas.CompositeRgba(), canvas.Size)`。
- [ ] **Step 6: 全体を実行する** — Core テスト緑、件数 1486 + 20 = **1506**。`dotnet build SandBoxGame.csproj --nologo -v q` が 0 エラー・0 警告。
- [ ] **Step 7: license-check → コミット** `feat(atlas): 升を 64 画素にして絵を最近傍で拡大、模様は 4 倍にする`。

---

### Task 5a: セッションの「新規作成」（辺を選んで作る）

**Tier:** 定型（2 ファイル、値は指定済み）

**Files:**
- Modify: `src/Core/Art/ArtEditorSession.cs`
- Create: `tests/Core.Tests/Art/ArtEditorSessionNewCanvasTests.cs`

**Interfaces (produces):**

```csharp
// ArtEditorSession
/// 辺 size（16/32/64）の空のキャンバスに差し替える。開いているストロークを先に閉じる。Tool と Color は保つ。
/// 履歴は新しいキャンバスのものになる（空）。許されない辺は ArgumentOutOfRangeException で、今の Canvas は変えない。
public void NewCanvas(int size);
```

**Consumes:** `ArtCanvas(int)`、既存の `ReplaceCanvas`。

- [ ] **Step 1: 失敗するテストを書く**（6 件）:
  - `NewCanvas_ReplacesWithBlankCanvasOfSize`（Theory 16・32・64）: 先に `Canvas.Paint(0,0,Red)`、`NewCanvas(size)` 後に `Canvas.Size == size`、`Canvas.CanUndo == false`、`Canvas.Sample(0,0).IsTransparent`、`Canvas.LayerCount == 1`。
  - `NewCanvas_KeepsToolAndColor`: `SetTool(ArtEditorTool.Fill)`、`SetColor(Red)` 後の `NewCanvas(16)` で `Tool == Fill`、`Color == Red`。
  - `NewCanvas_ClosesOpenStroke`: `PointerDown(1,1)` で `IsDrawing` が true の状態で `NewCanvas(32)` → `IsDrawing == false`。
  - `NewCanvas_RejectsBadSize_AndKeepsCanvas`: `var before = session.Canvas`、`NewCanvas(48)` が `ArgumentOutOfRangeException`、`Assert.Same(before, session.Canvas)`。
- [ ] **Step 2: 失敗を確かめる → Step 3: 実装（`ReplaceCanvas(new ArtCanvas(size))`、先に `ReleasePointer()`）→ Step 4: 全体を実行**（緑、**1512**）。
- [ ] **Step 5: license-check → コミット** `feat(core): ArtEditorSession.NewCanvas で辺を選んで新規作成する`。

---

### Task 5b: エディタ画面の辺の選択とキャンバス表示の拡縮

**Tier:** 標準（Godot 層の複数ファイル。エンジン上の確認は Task 6）

**Files:**
- Modify: `src/Godot/Art/ArtCanvasView.cs`、`src/Godot/Art/ArtEditorScreen.cs`

**Interfaces (consumes):** `ArtEditorSession.NewCanvas(int)`、`ArtEditorSession.Canvas.Size`、`ArtCanvas.AllowedSizes`、`ArtCanvas.DefaultSize`、`ArtCanvasGeometry.TryCellAt(..., int gridSize, ...)`。

- [ ] **Step 1: `ArtCanvasView` を直す。**
  - 辺は `_session?.Canvas.Size ?? ArtCanvas.DefaultSize` を `GridSize` として毎回読む（キャンバスが差し替わるので保持しない）。
  - `CustomMinimumSize = new Vector2(256, 256)`（固定。旧 `ArtCanvas.Size * 8`）。
  - `CellSize = Math.Max(1f, (float)Math.Floor(Math.Min(Size.X, Size.Y) / GridSize))`、`Origin` の `side = CellSize * GridSize`。
  - `_Draw` の市松・合成・格子の 3 つのループを `GridSize` にする。格子線は `cell >= 4f` のときだけ描く。合成の添字は `(y * GridSize + x) * 4`。
  - ホバーは `_hoverX >= GridSize` や `_hoverY >= GridSize` なら描かない（キャンバスの差し替え後の残り）。`TryCell` は `ArtCanvasGeometry.TryCellAt(..., CellSize, GridSize, out x, out y)`。
  - コメントの「16x16」を直す。
- [ ] **Step 2: `ArtEditorScreen` に作成時の辺の選択を足す。** ツールボタンの行（上の `toolbar`）の末尾に、`Label "Size"`、`OptionButton`（項目は `ArtCanvas.AllowedSizes` の順に "16"・"32"・"64"、選択は `ArtCanvas.DefaultSize` の位置）、`Button "New"` を足す。`New` が押されたら `_session.NewCanvas(選んだ辺)` → `Refresh()` → ヒントに「新規作成: 32x32」を出す。`Refresh()` で `OptionButton` の選択を `session.Canvas.Size` に合わせる（読込で別の辺の絵が来たとき）。`FocusMode = None`（キー入力を奪わない。既存のボタンと同じ）。右の側のパネルの並びと幅は変えない（visual-check の座標が動かない）。
- [ ] **Step 3: ビルドする** — `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj --nologo -v q` が 0 エラー・0 警告。`grep -rn "ArtCanvas.Size" src/` が 0 件。
- [ ] **Step 4: コミット** `feat(godot): アートエディタで辺（16/32/64）を選んで新規作成、表示を辺で拡縮する`。報告には「画面の見た目と操作は未実施（NOT RUN）。Task 6 で確認する」と書く。

---

### Task 6: 見た目の確認（visual-check）

**Tier:** 標準（画像を開いて判断する。CLAUDE.md §8）

**Files:**
- Create: `tests/visual/scenarios/visual-art-resolution.json`、`tests/visual/fixtures/mods/arttest/textures/res16.png`・`res32.png`・`res64.png`、`tests/visual/fixtures/mods/arttest/blocks/res16.json`・`res32.json`・`res64.json`
> 注記（#241）: 台本は 1 本ではなく、`tests/visual/scenarios/visual-art-resolution-16.json`・`-32.json`・`-64.json` の 3 本に分かれている。この計画の台本名は古い。
- Create（任意）: `tests/visual/scenarios/visual-art-size.json`（エディタで 64 を選んで描き保存する台本）

**手順（すべて「実行して画像を開く」。実行するまでは NOT RUN）:**

- [ ] **Step 1: 基準を撮る。** `git worktree add <scratchpad>/base d62bee9` で変更前を取り出し、そこで `tools/visual-check/run.sh tests/visual/scenarios/<台本> <scratchpad>/base-out/<台本名>` を `visual-texture.json`（模様の atlas）、`visual-art-texture.json`、`visual-art-transparent.json`、`visual-art-editor.json` の 4 本に対して実行する。終了コードと `result.json` を記録する。
- [ ] **Step 2: 変更後（作業ブランチ）で同じ 4 本を `<scratchpad>/new-out/` に撮る。** 終了コード 0 であること。
- [ ] **Step 3: 比べる。** 4 本の `01-*.png` を基準と変更後で**実際に開いて**見比べる。見るのは: 模様（speckle・grain・blocks・leafy・flat）の粒の大きさと明暗が変わっていないこと、絵のブロックの色と透明部分の抜けが変わっていないこと。ImageMagick の `compare -metric RMSE` があれば数値も出す（なければ画像を見るだけでよい。数値を出せなかったと書く）。違いがあれば、どの画像のどこが、拡大の方式（最近傍）とミップマップのどちらによるかを書く。**画像を開かずに「同じ」と書かない。**
- [ ] **Step 4: 解像度の違いを同じ画面で見る。** 同じ絵（左上が赤、右下が青、中央に白い十字）を 16・32・64 の 3 つの PNG にして fixture に置き（生成は `<scratchpad>` の一時スクリプト。`zlib` と `struct` で PNG を書く。fixture の PNG だけをコミットする）、`res16`・`res32`・`res64` の 3 ブロックを並べる台本 `visual-art-resolution.json` を書く。期待は `block_at` と `region_variation`（`min_stddev` は実測の半分程度にする）。実行して `01-resolution.png` を開き、3 つのブロックの絵が同じ位置・同じ大きさで見えること（辺が違っても升の中で同じ範囲を占める）を確かめる。
- [ ] **Step 5: エディタの辺の選択を確かめる。** `run.sh` で F4 の直後のスクリーンショット（`00-open`）を撮って画像を開き、`Size` の選択と `New` ボタンの位置を読み取る。その座標で台本 `visual-art-size.json` を書く（64 を選んで `New` → 描く → 名前を入れて保存 → F4 で閉じる）。各段階の画像を開き、64 のキャンバスが表示に収まり格子線が消えていること、保存が通ったことを確かめる。保存先の PNG が 64x64 であることは `file <ART_DIR>/…png`（台本の中の保存先、または `SANDBOX_ART_DIR` を固定して）で確かめる。動きが必要な確認は Xvfb 上の `ffmpeg` の動画を使う。
- [ ] **Step 6: 既存の 16 の台本が引き続き通る**（`visual-art-editor.json` は Step 2 で実行済み。座標は 32 の既定キャンバスでセルが変わるので、描いた位置の見た目は基準と異なる。通ること＝終了コード 0 と、画像で描画が成立していること）。座標を 16 にそろえる場合は台本の冒頭で `Size` を 16 にして `New` を押す手順を足す。
- [ ] **Step 7: license-check → コミット** `test(visual): キャンバスの辺（16/32/64）の atlas と編集画面を確認する台本`。報告には、実行した台本、終了コード、**開いた画像の名前と見て分かったこと**を書く。実行していないものは「未実施（NOT RUN）」。

---

### Task 7: 設計書の本文を 6A に合わせる

**Tier:** 定型（1 ファイル、置き換えの規則は指定済み）

**Files:**
- Modify: `docs/superpowers/specs/2026-12-14-art-editor-design.md`（**このファイルだけ**。`2026-12-13-visual-design.md` は触らない）

- [ ] **Step 1:** 本文（第 6A 章より前と後）の 16x16 固定の記述 — 10、38、47、55、73、77–78、87、92、141、158、186、203、213、228、230、245、253 行 — を 6A の内容に直す。規則: 「16x16」は「辺 16・32・64 の正方形（既定 32）」に、「1024 バイト」は「辺 × 辺 × 4 バイト」に、「`width`・`height` が 16 でない」は「16・32・64 のいずれかでない、または互いに違う」に。取り消し線で消された Ruling（85 行）と第 6A 章自体は変えない。
- [ ] **Step 2:** `grep -n "16x16\|16 x 16" docs/superpowers/specs/2026-12-14-art-editor-design.md` の残りが、6A 章の中と取り消し済みの Ruling だけであることを確かめる。
- [ ] **Step 3:** コミット `docs: アートエディタ設計書の本文を第 6A 章（辺 16/32/64）に合わせる`。

---

## Self-Review（作成時の点検）

- 6A の項目との対応: 辺 16/32/64・既定 32（Task 1、5b）、`width`/`height` 保存と検証（3）、version 1 のまま・16 の既存ファイル（3）、atlas 升 64・`AtlasSize` 256・`ArtCapacity` 11（4）、手続きの升 4 倍（4）、`ArtTile` の辺と検証（4）、`ArtTileLoader` が実寸を渡す（4）、履歴の容量（2）、追加テスト 4 種（32→2 倍・16→4 倍、`width != height` と 48 の拒否、16 の既存 JSON、手続きの 4 倍）はそれぞれ Task 4・3・3・4 にある。
- 名前: `ArtCanvas.Size`（インスタンス）、`DefaultSize`、`AllowedSizes`、`IsAllowedSize`、`NewCanvas`、`ScaleRgbaNearest`、`ProceduralScale`、`ArtTile.Size` を全タスクで同じ綴りにした。
- 曖昧な手順の残り: Task 6 Step 5 の座標は画面を撮ってから決める（先に座標を書けないため。手順として明記）。
- 件数: 28 + 10 + 19 + 20 + 6 = 83（Task 1: 1+3+8+1+3+3+4+2+3 = 28 のうち Theory の行は行ごとに数えた）。
