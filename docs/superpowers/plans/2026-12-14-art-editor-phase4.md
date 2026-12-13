# アートエディタ 段階 4（Godot のエディタ UI）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** ゲーム内で F4 を押すと 16x16 の絵を描くエディタが開き、描いて、保存（`mods/base/textures/<name>.png` と `<name>.art.json`）して、読み直せるようにする。(1) 未解決の Issue #10・#11 を Core の防御と UI の規則で閉じる、(2) 保存・読込を Godot なしでテストできるファイル保管庫にする、(3) 編集の規則（ストロークの閉じ方、ツール、座標変換）を Core の `ArtEditorSession` に集める、(4) Godot はその上に描画と入力だけを載せる、(5) ヘッドレスのスモークと visual-check の台本。新しいファイル形式は作らない。

**Architecture:** 編集の規則は Core に置く。Core の `ArtEditorSession` が「キャンバス + 現在のツール・色 + 開いているストローク」を持ち、ポインタの押下・移動・離し、ツール切替、レイヤー選択、Undo/Redo、閉じる操作のたびに、開いているストロークを先に閉じる（R-10）。`ArtCanvas` はストローク中の描画・塗り・レイヤー操作を例外で拒否する（R-11、既存の Undo/Redo と同じ）。保存は Core の `ArtFileStore`（ルートのフォルダを受け取る、一時ファイル経由で置換）。Godot 側は `ArtEditorScreen`（`CanvasLayer`）が `ArtEditorSession` を呼ぶだけの薄い層で、描画（`_Draw`）、マウス・キーの翻訳、ボタンの配置だけを持つ。`Main` が F4 を受け、開いている間は `PlayerController` の入力処理と `_Process` を止める。

**Tech Stack:** C# (.NET 8)、xUnit。Core は Godot 参照なし。Godot 4.3 .NET（Task 4〜7）、Compatibility レンダラ。

**Spec:** `docs/superpowers/specs/2026-12-14-art-editor-design.md`（§6 の F4・入力・保存先の Ruling、§7 保存形式とファイル名、§9 段階 4 の作業 13〜17、§10 R1・R5・R6・R7、§11 NOT RUN）。作業 18（最初の絵を `mods/base/` に置く）は本段階に含めない。Issue: #10（ストローク未終了）、#11（ストローク中の描画・レイヤー操作）。

## Global Constraints

- `src/Core` は Godot の型を使わない（`using Godot` なし）。Core のテストはヘッドレス。Compatibility レンダラ（`gl_compatibility`）を前提にし、Forward+ 専用の機能は使わない。既存のテストと既存の公開 API の挙動は、Task 1 の防御（ストローク中の拒否）以外は変えない。
- 識別子は英語、コメントは日本語。名前空間は Core が `SandBox.Core.Art`、Godot が `SandBox.GodotLayer`。テストは `tests/Core.Tests/Art/`。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`（各ステップに全文を書く）。基準は **1320 件**（HEAD 5044412、Task 1 の前に 1 回実行して確かめ、違えば件数を書き換える）。Theory は行ごとに 1 件と数える。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も進める（`git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`、fast-forward のみ、force しない）。コミットの末尾は帰属表示 2 行（`Co-Authored-By` と `Claude-Session`）。
- 新しいファイルは `src/`・`tests/`・`docs/`・`tools/`・`mods/` の下（[ENGINE] の既存の行）。`tools/license-check/check.sh` で分類漏れが無いことを Task 8 で確かめる。
- 台帳は `.superpowers/sdd/art-editor-phase4/progress.md`（Ruling は `Ruling: <決めたこと> — <理由> — <間違っていた場合の費用>`）。
- Godot を起動して確かめる項目（見た目、F4、マウス操作、保存の実ファイル）は、ヘッドレスのテストでは確かめられない。Task 7 で画像を保存するが、**開いて見るのは controller**。それまでは **NOT RUN**。テストの合格を見た目・操作の確認と書かない。
- Godot 層は薄く保つ: 描画と入力の翻訳だけ。ストロークの閉じ方・ツールの意味・座標変換・保存の手順・名前の検証は Core に置く。Godot 側に編集規則を足したくなったら Core へ移す。

## Decisions（仕様書・Issue・controller の判断が沈黙・曖昧な点）

controller の確定済みの判断（再検討しない）: **R-10**（UI はポインタ離しでストロークを必ず閉じ、ツール切替・レイヤー選択・Undo/Redo・エディタを閉じる前にも閉じる。Core は #10 のためには変えない）、**R-11**（Core はストローク中の描画・塗り・レイヤー操作を拒否する。Core の変更で、再現テストを先に書く）、段階 4 は UI のみ・新しい形式なし・F4 で開閉・開いている間は `PlayerController` の入力を止める・保存先は `mods/base/textures/<name>.png`（`PngEncoder`）と `<name>.art.json`（`ArtProjectJson`）・Godot 層は薄く。

- a. **R-11 の拒否は `InvalidOperationException`（Undo/Redo と同じ）。** 対象: `Paint`、`Erase`、`Fill`、`AddLayer`、`RemoveLayer`、`RenameLayer`、`MoveLayer`、`SetLayerVisible`、`SelectLayer`。読み取り（`Sample`、`SampleLayer`、`CompositeRgba`、`CompositePixel`、`IsLayerVisible`、`LayerNames`、`ActiveLayerName`）は許す。`ArtStroke.Move` は内部で `PaintCore` を呼ぶので影響を受けない。拒否は引数の検査より前（変更なしを保証）。`false` を返す案は「変化なし」と区別できないので採らない。間違っていた場合の費用: 9 メソッドの先頭 1 行ずつ。
- b. **R-10 の「UI が必ず閉じる」を、Godot ではなく Core の `ArtEditorSession` に置く。** Godot の入力コードに「閉じ忘れ」を分散させると、ヘッドレスで守れない。`ArtEditorSession` の全ての公開操作が先頭で `ReleasePointer()` を呼ぶ。間違っていた場合の費用: Godot 側で同じ呼び出しを足す。
- c. **`ArtFileStore` は Core（`src/Core/Art/ArtFileStore.cs`）に置く。** 仕様書 §4・§9 は Godot 側に置くが、依頼は「Godot なしのテスト」を求めている。Core は既に `System.IO` を使う保管庫（`GraphicsSettingsStore`、`WorldInfoStore`）を持つので同じ流儀に合う。ルートのフォルダは引数で受け、Godot 側は `ProjectSettings.GlobalizePath("res://")` を渡すだけ。間違っていた場合の費用: 型を Godot へ移すだけ（テストは `GodotFree` なので移せば消える）。
- d. **保存の順序は `.art.json` → `.png`、どちらも一時ファイルへ書いて `File.Move(…, overwrite: true)`。** 編集再開用の JSON を先に確定させ、ゲームが読む PNG を後にする。2 つ目で失敗したら、結果に「JSON は保存済み・PNG は未保存」を明記する。間違っていた場合の費用: 順序の入れ替え。
- e. **同名の保存は上書きを許し、結果の `Overwrote` を画面のメッセージに出す（確認ダイアログは作らない）。** 既存の `stone2` などを誤って潰すリスクはあるが、初回は 1 行ヒントで足りる（仕様書 §5）。間違っていた場合の費用: 確認 UI の追加（後続）。
- f. **キャンバスの内容は、エディタを閉じても `Main` が持つ `ArtEditorSession` に残る。** F4 で開き直すと続きから描ける。保存していない変更が消える事故を避ける。保存確認のダイアログは作らない。間違っていた場合の費用: 開く時に `new` するだけ。
- g. **Esc ではエディタを閉じない。** `PlayerController` は Esc でマウスを解放するが、エディタが開いている間は `PlayerController` が止まっているので影響しない。閉じるのは F4 だけ。間違っていた場合の費用: 1 行。
- h. **操作割当: 左ボタン = 現在のツール、右ボタン = 一時的な消しゴム（`secondary` 引数）、ホイールは使わない。キー: B = ブラシ、E = 消しゴム、G = 塗りつぶし、I = スポイト、Ctrl+Z = Undo、Ctrl+Y と Ctrl+Shift+Z = Redo、Ctrl+S = 保存。** 名前入力欄（`LineEdit`）にフォーカスがある間は文字キーを割り当てに使わない（`_UnhandledKeyInput` で受ける）。間違っていた場合の費用: 割当の 1 か所。
- i. **スポイトは合成結果ではなく選択中レイヤーの色を取る（`Sample`）。** 塗りつぶしが選択中レイヤーだけを見る（`FillCore`）のと同じ。間違っていた場合の費用: `Sample` → `CompositePixel` の 1 行。
- j. **名前の検証のメッセージ（`ArtNames.DescribeProblem`）は Core に置く。** 日本語の理由文を画面に出すだけで Godot は判定しない。有効なら `null`。間違っていた場合の費用: 文言の変更。
- k. **書き込み先は `res://` の外（エクスポート版）で失敗したら `user://art/` へ退避して警告を出す（仕様書 R6）。** `user://` の絵は `art:` から読まれないことを画面のメッセージに書く。`SANDBOX_ART_DIR` が設定されていればそれをルートにする（visual-check 用。repo の `mods/` を汚さない）。間違っていた場合の費用: ルートの決め方 1 か所。
- l. **`PlayerController` を止める手段は `SetProcessUnhandledInput(false)` と `SetProcess(false)`。** 仕様書 §6 は `SetProcessInput` と `SetPhysicsProcess` と書くが、`PlayerController` は `_UnhandledInput` と `_Process` を使い、`_Input`・`_PhysicsProcess` は使わない（読んで確認済み）。間違っていた場合の費用: 呼び出し 2 行。

## Review Focus（エディタを使う人が最も踏みやすい 5 つの失敗）

1. **ストロークが閉じない・別レイヤーに描く**: ウィンドウ外での離し、フォーカス喪失、ツール・レイヤー切替、Undo 中に開いたままの状態が残らないこと（Task 1・3 のテスト。Task 4 の離し・フォーカス喪失の配線）。
2. **F4 の開閉でプレイヤーの入力が残る・戻らない**: 開いている間に移動・ブロック破壊が起きない、閉じたらマウスが元（Captured）に戻る、F2 や数字キーが漏れない（Task 5。実機は NOT RUN）。
3. **文字入力が操作キーに化ける**: 名前欄で `b`・`e`・`g`・`i` を打つとツールが切り替わらない、Ctrl+S が保存になる（Task 5・6）。
4. **保存したのに反映されない・壊れる**: PNG と JSON の片方だけが残る、`../` や大文字の名前が通る、同名の上書きに気付けない、保存先に書けないときに黙って失敗する（Task 2・6）。
5. **描いた位置とずれる**: キャンバスの端・境界のセルが隣にずれる、ウィンドウ拡縮で座標がずれる、範囲外へドラッグして戻ると線が飛ぶ（Task 3 の `TryCellAt` と Task 4 の座標の渡し方）。

### Task 1: Core の防御（#11）と Issue #10 の確認

モデル: `haiku`（拒否する 9 メソッドと値がすべて決まっていて、1 ファイル。`Undo`/`Redo` の意味は変えない。判断が要る箇所が見つかったら sonnet に上げる）

**Files:**
- Modify: `src/Core/Art/ArtCanvas.cs`
- Create: `tests/Core.Tests/Art/ArtCanvasStrokeGuardTests.cs`

**Interfaces:**
- Consumes: 既存の `ArtCanvas.BeginStroke`、`ArtStroke.End`、`ThrowIfStrokeOpen`（`Undo`/`Redo` が使う）。
- Produces: Decisions a のとおり。`ThrowIfStrokeOpen` の文言は「ストローク中はできません。」に一般化する（`Undo`/`Redo` の例外の型は `InvalidOperationException` のまま）。公開 API の追加なし。コメントの「ストローク中は InvalidOperationException」を各メソッドの説明に足す。

- [ ] **Step 0: 基準の確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 1320 件 PASS。
- [ ] **Step 1: 失敗するテスト**（`ArtCanvasStrokeGuardTests`。補助: 新しい `ArtCanvas` で `BeginStroke(ArtTool.Paint, Red)` を開き、2 枚目のレイヤー `"layer2"` を事前に足してある）:
  - `Operation_DuringOpenStroke_Throws`（Theory、9 行、`InvalidOperationException`）: `Paint`、`Erase`、`Fill`、`AddLayer`、`RemoveLayer`、`RenameLayer`、`MoveLayer`、`SetLayerVisible`（現在値と同じ値でも）、`SelectLayer`。
  - `Operation_DuringOpenStroke_LeavesStateUnchanged`（Theory、9 行）: 例外の後で `LayerNames`・`ActiveLayerName`・各画素・`UndoCount` が操作前と同じ。
  - `Operation_AfterStrokeEnd_Works`（Theory、9 行）: `stroke.End()` の後は同じ操作が通る。
  - `ReadOnlyCalls_DuringOpenStroke_StillWork`（Fact）: `Sample`、`SampleLayer`、`CompositeRgba`、`CompositePixel`、`IsLayerVisible`、`LayerNames`、`ActiveLayerName` が例外にならない。
  - `StrokeMove_DuringOpenStroke_StillPaints`（Fact）: `stroke.Move(2, 3)` が 1 を返し、画素が塗られる（防御が `ArtStroke` を巻き込まない）。
  - `UndoRedo_DuringOpenStroke_StillThrows`（Fact）: 既存の挙動（文言変更後も `InvalidOperationException`）。
  - `UnendedStroke_BlocksEditsUntilEnd_ThenRecovers`（Fact）: #10 の再現。`BeginStroke` を `End()` せずに放置 → `Paint` と `BeginStroke` が例外 → `stroke.End()` → `Paint` が通る（UI が End() で回復できることの証明）。
  - 合計 **31 件**（9 + 9 + 9 + 1 + 1 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtCanvasStrokeGuardTests` → 失敗（`Operation_DuringOpenStroke_Throws` 系が FAIL。ビルドは通る）。失敗した件数を台帳に書く。
- [ ] **Step 3: 実装**: 9 メソッドの先頭（引数検査より前）で `ThrowIfStrokeOpen()` を呼ぶ。既存のテストが落ちたら（ストローク中に描く既存のテストがあれば）、その箇所は仕様変更なので、期待を例外に直して台帳に書く。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1351 件** = 1320 + 31）。
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "fix(art): refuse paint, fill and layer edits while a stroke is open"`（帰属表示 2 行）→ push。
- [ ] **Step 6: Issue**: `gh api -X POST repos/tomiya7688/sand-box-game/issues/11/comments -f body="修正: <コミット>（R-11、ArtCanvasStrokeGuardTests）"`、`gh api -X PATCH repos/tomiya7688/sand-box-game/issues/11 -f state=closed`。#10 は UI の規則（Task 3 の `ArtEditorSession`）が入るまで開けたままにし、Task 3 の Step 6 で閉じる。

### Task 2: ファイル保管庫（`ArtFileStore`）と名前の説明文

モデル: `haiku`（形式・順序・結果の形が Decisions c・d・e・j で決まっている。1 つの新規ファイルと 1 つの追記）

**Files:**
- Create: `src/Core/Art/ArtFileStore.cs`、`tests/Core.Tests/Art/ArtFileStoreTests.cs`
- Modify: `src/Core/Art/ArtNames.cs`
- Create: `tests/Core.Tests/Art/ArtNamesDescribeTests.cs`

**Interfaces:**
- Consumes: `ArtProjectJson.Save` / `TryLoad`、`PngEncoder.Encode(ArtCanvas)`、`ArtNames.IsValid` / `PngPath` / `JsonPath`。
- Produces（`namespace SandBox.Core.Art`）:
  - `public sealed record ArtSaveResult(bool Ok, bool Overwrote, bool JsonSaved, bool PngSaved, string Error);`
  - `public sealed class ArtFileStore { public ArtFileStore(string rootDirectory); public ArtSaveResult Save(string name, ArtCanvas canvas); public bool TryLoad(string name, out ArtCanvas? canvas, out string error); public IReadOnlyList<string> ListNames(); }`
  - `ArtNames.DescribeProblem(string? name)`: 有効なら `null`、そうでなければ日本語の 1 行（空、32 字超、先頭が英小文字でない、使えない文字を含む、の別）。
- 挙動: `rootDirectory` は絶対パス（`ArtNames.JsonPath(name)` を連結する）。`Save` は無効な名前で `ArgumentException`（`ArtNames.PngPath` が投げる）。ディレクトリが無ければ作る。I/O 失敗（`IOException`・`UnauthorizedAccessException`）は例外にせず `Ok=false` と `Error`。一時ファイルは失敗時に消す。`TryLoad` は JSON を読むだけ（読み込みエラーなら呼び出し側のキャンバスは置き換えない）。`ListNames` は `*.art.json` のうち名前が有効なものを昇順で返す（無効な名前のファイルは無視、フォルダが無ければ空）。

- [ ] **Step 1: 失敗するテスト**（一時フォルダを `Path.GetTempPath()` 配下に作り、テストごとに消す）:
  - `ArtFileStoreTests`:
    - `Save_WritesJsonAndPng`（Fact）: 2 ファイルが `<root>/mods/base/textures/` にでき、PNG のバイト列は `PngEncoder.Encode(canvas)` と一致、JSON は `ArtProjectJson.Save(canvas)` と一致。
    - `Save_FirstTime_OverwroteIsFalse_ThenTrue`（Fact）。
    - `Save_LeavesNoTempFiles`（Fact）: 成功後に `.tmp` が無い。
    - `Save_Overwrite_ReplacesContent`（Fact）。
    - `Save_InvalidName_Throws`（Theory、5 行、`ArgumentException`）: `"Stone"`、`""`、`"../x"`、`"a/b"`、33 字の名前。
    - `Save_TargetIsDirectory_ReturnsNotOkAndKeepsOthers`（Fact）: `<name>.png` の位置にフォルダを置いておく → `Ok=false`、`PngSaved=false`、`JsonSaved=true`、`Error` が空でない、一時ファイルが残らない。
    - `TryLoad_RoundTrip_SameComposite`（Fact）: `Save` → `TryLoad` で `CompositeRgba` が同じ、`ActiveLayerName`・レイヤー数が同じ。
    - `TryLoad_Missing_ReturnsFalseWithError`（Fact）。
    - `TryLoad_CorruptJson_ReturnsFalse_NoCanvas`（Fact）: 壊れた JSON、`canvas == null`。
    - `TryLoad_InvalidName_ReturnsFalse`（Fact）: `"../x"` は例外にせず `false`（読み込みの入力はユーザーの打鍵）。
    - `ListNames_ReturnsValidNamesSorted`（Fact）: `b.art.json`、`a.art.json`、`Bad.art.json`、`c.png` → `["a","b"]`。
    - `ListNames_NoDirectory_ReturnsEmpty`（Fact）。
    - 小計 16 件（1 + 1 + 1 + 1 + 5 + 1 + 1 + 1 + 1 + 1 + 1 + 1）。
  - `ArtNamesDescribeTests`:
    - `DescribeProblem_Valid_ReturnsNull`（Theory、3 行）: `"a"`、`"stone_2"`、32 字ちょうど。
    - `DescribeProblem_Invalid_ReturnsText`（Theory、7 行）: `null`、`""`、`"Stone"`、`"2a"`、`"a-b"`、`"../x"`、33 字（空でない文字列を返し、`ArtNames.IsValid` と判定が食い違わないことを同じ行で検査）。
    - 小計 10 件。
  - 合計 26 件。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter "ArtFileStoreTests|ArtNamesDescribeTests"` → FAIL（ビルドできない）。
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。順序は Decisions d（JSON → PNG）。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1377 件** = 1351 + 26）。
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "feat(art): file store for saving and loading drawings"`（帰属表示 2 行）→ push。

### Task 3: 編集の規則（`ArtEditorSession`・`ArtCanvasGeometry`・`ArtPalette`）と Issue #10

モデル: `sonnet`（R-10 の「閉じてから実行する」順序と、右ボタン・範囲外ドラッグ・Undo の意味の判断を含む）

**Files:**
- Create: `src/Core/Art/ArtEditorSession.cs`、`src/Core/Art/ArtCanvasGeometry.cs`、`src/Core/Art/ArtPalette.cs`
- Create: `tests/Core.Tests/Art/ArtEditorSessionTests.cs`、`tests/Core.Tests/Art/ArtCanvasGeometryTests.cs`、`tests/Core.Tests/Art/ArtPaletteTests.cs`

**Interfaces:**
- Consumes: `ArtCanvas`、`ArtStroke`、`ArtTool`、`ArtColor`。
- Produces:
  - `public enum ArtEditorTool { Brush, Eraser, Fill, Eyedropper }`
  - `public sealed class ArtEditorSession`: `ArtEditorSession(ArtCanvas? canvas = null)`、`ArtCanvas Canvas { get; }`、`ArtEditorTool Tool { get; }`、`ArtColor Color { get; }`、`bool IsDrawing { get; }`、`void SetTool(ArtEditorTool)`、`void SetColor(ArtColor)`、`void PointerDown(int x, int y, bool secondary = false)`、`void PointerMove(int x, int y)`、`void ReleasePointer()`、`void SelectLayer(string)`、`void AddLayer(string)`、`void RemoveLayer(string? = null)`、`void RenameLayer(string newName, string? = null)`、`void MoveLayer(LayerMove, string? = null)`、`void SetLayerVisible(bool, string? = null)`、`bool Undo()`、`bool Redo()`、`void ReplaceCanvas(ArtCanvas)`（読込用）、`void Close()`。
  - 規則（Decisions b・h・i）: `SetTool`・`SetColor` 以外を含む**全ての公開操作が先頭で `ReleasePointer()`**（`SetTool`・`SetColor` も先頭で呼ぶ）。`PointerDown`: ブラシは `BeginStroke(Paint, Color)` して `Move(x, y)`、消しゴムと `secondary` は `BeginStroke(Erase, …)`、塗りつぶしは `Canvas.Fill(x, y, Color)`（ストロークなし、`secondary` なら透明で塗る）、スポイトは `Canvas.Sample(x, y)` の色を `Color` にする（範囲外は何もしない。履歴に積まない）。`PointerMove`: 描画中でなければ何もしない。範囲外のセルは `ArtStroke.Move` が飛ばす。`ReleasePointer`: 描画中でなければ何もしない（冪等）。`Close`: `ReleasePointer()`。`ReplaceCanvas`: 閉じてから差し替え、`Tool` と `Color` は保つ。
  - `public static class ArtCanvasGeometry`: `public static bool TryCellAt(float pointX, float pointY, float originX, float originY, float cellSize, out int x, out int y)`（`floor((p - origin) / cellSize)`、0..15 の外・NaN は `false`、`cellSize <= 0` は `ArgumentOutOfRangeException`）。ウィンドウの拡縮は Godot 側が `cellSize` と `origin` を計算して渡す。
  - `public static class ArtPalette { public static IReadOnlyList<ArtColor> Default { get; } }`: 16 色（不透明、重複なし、先頭は黒、2 番目は白、残りは土・石・草・木・砂・水など模様向けの色）。

- [ ] **Step 1: 失敗するテスト**:
  - `ArtEditorSessionTests`（`Red` `(255,0,0,255)`、`Blue` `(0,0,255,255)`）:
    - `PointerDown_Brush_PaintsAndOpensStroke`（Fact）: `IsDrawing` が真、画素が `Color`。
    - `Drag_AcrossCells_OneUndoStep`（Fact）: `(0,0)` → `(5,0)` のドラッグ後 `ReleasePointer` → `UndoCount == 1`、1 回の `Undo` で全部戻る。
    - `ReleasePointer_EndsStroke_AllowsLayerOps`（Fact）: 離した後に `AddLayer` が例外にならない。
    - `ReleasePointer_WithoutPointerDown_IsNoOp`（Fact）: 2 回呼んでも例外なし、`UndoCount` 不変。
    - `PointerMove_WithoutPointerDown_DoesNothing`（Fact）。
    - `PointerDown_Eraser_ErasesAndOneUndoStep`（Fact）。
    - `PointerDown_Secondary_ErasesEvenWithBrush`（Fact）: 右ボタンで消える。ツールは `Brush` のまま。
    - `PointerDown_Fill_FillsRegionWithoutStroke`（Fact）: `IsDrawing` が偽、`UndoCount == 1`。
    - `PointerDown_Fill_Secondary_FillsTransparent`（Fact）。
    - `PointerDown_Eyedropper_SetsColor_NoHistory`（Fact）: `UndoCount` 不変、`Tool` は変わらない。
    - `PointerDown_Eyedropper_OutOfRange_KeepsColor`（Fact）。
    - `DragLeavingAndReturning_ContinuesWithoutStuckStroke`（Fact）: `(14,0)` → `(20,0)`（範囲外）→ `(15,2)` でも例外なし、`ReleasePointer` で 1 件。
    - `SetTool_WhileDrawing_EndsStrokeFirst`（Fact）、`SetColor_WhileDrawing_EndsStrokeFirst`（Fact）。
    - `Undo_WhileDrawing_EndsStrokeThenUndoesIt`（Fact）、`Redo_AfterThat_RestoresIt`（Fact）。
    - `LayerOps_WhileDrawing_EndStrokeFirst`（Theory、6 行）: `SelectLayer`、`AddLayer`、`RemoveLayer`、`RenameLayer`、`MoveLayer`、`SetLayerVisible` を `PointerDown` の直後（離さずに）呼んでも例外にならず、`IsDrawing` が偽で、ストロークは元のレイヤーに記録されている（選択前の画素に残る）。
    - `Close_WhileDrawing_EndsStroke_CanvasEditableAfter`（Fact）。
    - `ReplaceCanvas_WhileDrawing_EndsStrokeOnOldCanvasThenSwaps`（Fact）: 古いキャンバスの `BeginStroke` が再び呼べる（閉じてある）、`Tool`・`Color` は保たれる。
    - `UnendedStrokeRegression_Issue10_RecoversOnNextPointerDown`（Fact）: `PointerDown` → `ReleasePointer` を呼ばない → もう一度 `PointerDown`（フォーカス喪失で離しが来なかった状況）が例外にならず、1 つ目が確定して 2 つ目が始まる。
    - 小計 **25 件**（Fact 19 + Theory 6 行）。
  - `ArtCanvasGeometryTests`:
    - `TryCellAt_Inside_ReturnsCell`（Theory、7 行）: 原点 (100,50)・セル 20 で `(100,50)→(0,0)`、`(119.9,69.9)→(0,0)`、`(120,70)→(1,1)`、`(419.9,369.9)→(15,15)`、`(260,130)→(8,4)`、セル 24 の原点 (0,0) で `(23.9,0)→(0,0)`、`(24,0)→(1,0)`。
    - `TryCellAt_Outside_ReturnsFalse`（Theory、6 行）: `(99.9,50)`、`(100,49.9)`、`(420,50)`、`(100,370)`、`NaN`、`+∞`。
    - `TryCellAt_NonPositiveCellSize_Throws`（Theory、2 行: 0 と -1）。
    - 小計 15 件。
  - `ArtPaletteTests`:
    - `Default_Has16DistinctOpaqueColors`（Fact）、`Default_StartsWithBlackThenWhite`（Fact）。小計 2 件。
  - 合計 42 件（25 + 15 + 2）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter "ArtEditorSessionTests|ArtCanvasGeometryTests|ArtPaletteTests"` → FAIL（ビルドできない）。
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。`ArtEditorSession` はストロークの参照を 1 つだけ持つ。`Undo` は `ReleasePointer()` の後に `Canvas.Undo()`（描画していたストロークが 1 件として積まれ、それが戻る。Decisions b）。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1419 件** = 1377 + 42）。
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "feat(art): editor session that always ends a stroke first"`（帰属表示 2 行）→ push。
- [ ] **Step 6: Issue**: #10 に「修正: <コミット>（`ArtEditorSession` が全操作の前にストロークを閉じる。`UnendedStrokeRegression_Issue10_RecoversOnNextPointerDown`）」とコメントして閉じる。Godot 側の離し・フォーカス喪失の配線は Task 4 で入れるので、コメントにそう書く。

### Task 4: Godot のエディタ画面とキャンバス描画

モデル: `sonnet`（Godot の複数ファイルの統合、描画と入力の翻訳。編集規則は足さない）

**Files:**
- Create: `src/Godot/Art/ArtEditorScreen.cs`（`CanvasLayer`。ルートの `Control`・パネル・ボタンを組み立てる）、`src/Godot/Art/ArtCanvasView.cs`（`Control`。`_Draw` と `_GuiInput`）、`src/Godot/Art/ArtPalettePanel.cs`、`src/Godot/Art/ArtLayerPanel.cs`

**Interfaces:**
- Consumes: `ArtEditorSession`、`ArtCanvasGeometry.TryCellAt`、`ArtPalette.Default`、`ArtCanvas.CompositeRgba` / `LayerNames` / `IsLayerVisible` / `SampleLayer`。
- Produces: `ArtEditorScreen.Setup(ArtEditorSession session)`、`ArtEditorScreen.Open()` / `Close()` / `IsOpen`（Close は `session.Close()` を呼んでから隠す）、`ArtEditorScreen.Refresh()`（画面の再描画。`session` の状態が変わるたびに呼ぶ）。`ArtCanvasView`: 描画は市松模様の下地 + 合成結果（`CompositeRgba` の各セルを `DrawRect`、`Image` / `ImageTexture` は使わない）+ 格子線 + ホバーセルの枠。セルの大きさは `Math.Floor(Math.Min(Size.X, Size.Y) / 16)`、原点は中央寄せ。左ボタン押下で `PointerDown(x, y)`、右ボタン押下で `PointerDown(x, y, secondary: true)`、マウス移動で `PointerMove`、ボタン離しで `ReleasePointer`。`MouseFilter = Stop`。**離しが来ない経路を全部閉じる**: `Notification(NotificationWMWindowFocusOut)`・`NotificationApplicationFocusOut`・`NotificationVisibilityChanged`（隠れたとき）・`MouseExited` ではなくボタン状態の不一致（`_GuiInput` で `Input.IsMouseButtonPressed` が偽なのに描画中なら `ReleasePointer`）で `session.ReleasePointer()` を呼ぶ。パレットは 16 色のボタン（押すと `SetColor`）と現在色の表示。レイヤーパネルは一覧（選択・表示切替・追加・削除・上下）で、押すと `session` の対応する操作を呼ぶだけ。コントロールの配置は右にパネル、上にツールボタン 4 つ（Brush / Eraser / Fill / Eyedropper）、下に 1 行ヒント（仕様書 §5 の「操作の説明は 1 行ヒント」）。

- [ ] **Step 1: 実装**: 上記のとおり。識別子は英語、コメントは日本語。Core の型・規則を Godot 側で再実装しない（セルの計算は `TryCellAt`、ストロークは `session`）。
- [ ] **Step 2: ビルド**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 成功（警告 0 を確認。件数を台帳へ）。
- [ ] **Step 3: Core**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → **1419 件** PASS（変化なし）。
- [ ] **Step 4: ヘッドレスのスモーク**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラー・警告なしで終了（この時点では `Main` に未接続なので起動の確認のみ。出力を台帳へ貼る）。
- [ ] **Step 5: コミット**: `git add src/Godot && git commit -m "feat(godot): art editor screen and canvas view"`（帰属表示 2 行）→ push。

### Task 5: F4 の開閉・`PlayerController` の停止・ツールのキー割当

モデル: `sonnet`（入力の取り合い。`Main`・`PlayerController`・エディタの 3 か所にまたがる）

**Files:**
- Modify: `src/Godot/Main.cs`、`src/Godot/PlayerController.cs`、`src/Godot/Art/ArtEditorScreen.cs`

**Interfaces:**
- Consumes: Task 4 の `ArtEditorScreen`、`ArtEditorSession`。
- Produces:
  - `PlayerController.SetEditing(bool editing)`: `true` で `SetProcessUnhandledInput(false)`・`SetProcess(false)`、`Input.MouseMode = Visible`（開く前の `MouseMode` を覚える）。`false` で両方を戻し、覚えておいた `MouseMode` が `Captured` だったときだけ `Captured` に戻す（Decisions l、仕様書 R1）。
  - `Main`: `_Ready` で `ArtEditorSession` と `ArtEditorScreen` を作って子にする（キャンバスは Decisions f のとおり `Main` が持ち続ける）。`_UnhandledInput` で `F4`（`Pressed` かつ `Echo` でない）→ 開閉トグル（開く: `ArtEditorScreen.Open()` と `_player.SetEditing(true)`、閉じる: `Close()` と `SetEditing(false)`）。エディタが開いている間は F2（グラフィック切替）を無視する。F4 は名前欄にフォーカスがあっても効くこと（`LineEdit` が F4 を消費しないことを Task 7 の台本で確かめる）。
  - `ArtEditorScreen._UnhandledKeyInput`: B / E / G / I → `SetTool`、Ctrl+Z → `Undo`、Ctrl+Y・Ctrl+Shift+Z → `Redo`（いずれも Decisions h）。処理したら `GetViewport().SetInputAsHandled()`。`LineEdit` にフォーカスがある間は `_UnhandledKeyInput` に届かないので文字キーは化けない。エディタが閉じている間はこのハンドラは何もしない。
  - ウィンドウを閉じる・ゲームの終了時（`_ExitTree`）に `ArtEditorSession.Close()` を呼ぶ。

- [ ] **Step 1: 実装**: 上記のとおり。編集規則（ストロークを閉じる等）は Godot 側に書かない（`session` の操作を呼ぶだけ）。
- [ ] **Step 2: ビルド**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 成功（警告 0）。
- [ ] **Step 3: Core**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → **1419 件** PASS（変化なし）。
- [ ] **Step 4: ヘッドレスのスモーク**: 同上のコマンド → エラー・警告なしで終了。**F4 の開閉・入力停止・マウスの可視化は NOT RUN**（Task 7 で台本を走らせるまで確認済みと書かない）。
- [ ] **Step 5: コミット**: `git add src/Godot && git commit -m "feat(godot): F4 toggles the art editor and pauses the player"`（帰属表示 2 行）→ push。

### Task 6: 保存・読込・ファイル名検証の UI

モデル: `haiku`（Task 2 の `ArtFileStore` と `ArtNames.DescribeProblem` を呼ぶボタンと表示だけ。仕様は Decisions c・d・e・j・k で確定）

**Files:**
- Create: `src/Godot/Art/ArtSavePanel.cs`
- Modify: `src/Godot/Art/ArtEditorScreen.cs`、`src/Godot/Main.cs`

**Interfaces:**
- Consumes: `ArtFileStore`、`ArtNames.DescribeProblem` / `IsValid`、`ArtEditorSession.ReplaceCanvas`、`ArtSaveResult`。
- Produces: `ArtSavePanel`: 名前の `LineEdit`、保存ボタン、読込ボタン、保存済みの名前の `ItemList`（`ListNames()`）、1 行のメッセージ。名前が変わるたびに `DescribeProblem` を表示し、無効な間は保存・読込ボタンを無効にする。保存は `ArtFileStore.Save` の結果を表示する（成功「保存した（新規／上書き）: <name>」、`Ok=false` は `Error` と、JSON のみ保存・PNG 未保存の場合はその旨）。読込は `TryLoad` が成功したときだけ `session.ReplaceCanvas`（失敗時は編集中の絵を置き換えず、理由を表示）。Ctrl+S は名前欄が有効なとき保存（`ArtEditorScreen` から呼ぶ）。ルートの決め方（Decisions k）: `SANDBOX_ART_DIR` があればそれ、無ければ `ProjectSettings.GlobalizePath("res://")`。そこへの書き込みが `Ok=false`（権限）のときは `user://art/` の `ArtFileStore` で 1 回だけ再試行し、成功したら「`user://` に保存した。ゲームの `art:` からは読まれない」とメッセージに書く。保存の成功後に `.png` が `art:` から使えるのは再起動後（仕様書 §11）なので、メッセージに「反映は再起動後」と 1 行足す。

- [ ] **Step 1: 実装**: 上記のとおり。判定・順序・上書き判定を Godot 側で書かない。
- [ ] **Step 2: ビルド**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 成功（警告 0）。
- [ ] **Step 3: Core**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → **1419 件** PASS（変化なし）。
- [ ] **Step 4: ヘッドレスのスモーク**: 同上のコマンド → エラー・警告なしで終了。実ファイルの保存・読込は NOT RUN（Task 7）。
- [ ] **Step 5: コミット**: `git add src/Godot && git commit -m "feat(godot): save, load and name validation panel for the art editor"`（帰属表示 2 行）→ push。

### Task 7: ヘッドレスのスモークと visual-check の台本（エディタを操作する）

モデル: `sonnet`（xdotool の操作列の設計と、画像・実ファイルの確認の判断）

**Files:**
- Create: `tests/visual/scenarios/visual-art-editor.json`
- Modify: `tools/visual-check/run.sh`、`src/Godot/Main.cs`（`SANDBOX_ART_DIR` の読み取りが Task 6 に無ければここで足す。それ以外の Godot 側の変更は不具合の修正のみ）

**Interfaces:**
- Produces: `run.sh` に手順 3 種を足す（既存の `key`・`click`・`wait`・`snap` は変えない）: `{"move":[x,y]}`（`xdotool mousemove`）、`{"drag":{"from":[x,y],"to":[x,y]}}`（`mousemove` → `mousedown 1` → 少し待つ → `mousemove` → `mouseup 1`）、`{"type":"文字列"}`（`xdotool type`）。`kind` の判定行も更新する。実行中は `SANDBOX_ART_DIR` を一時フォルダにして（repo の `mods/` を汚さない。終了時に `trap` で消す）、台本の最後に PNG と `.art.json` の存在を検査する（台本の任意キー `"expect_files": ["mods/base/textures/arttest.png", …]`、無ければ検査しない）。台本の流れ: F4 → `snap`（エディタが開いた画面）→ ドラッグで線を描く → `snap` → 色を選んで塗りつぶし → 名前欄に `arttest` を `type` → Ctrl+S → `snap`（保存メッセージ）→ F4 で閉じる → `snap`（ゲーム画面に戻る）→ 同じ名前で再度 F4 → 読込 → `snap`。`snap` は既存の `expect`（`block_at` など）を使う。エディタの状態を検査する新しい `expect` の種類は足さない（画像と実ファイルで見る）。

- [ ] **Step 1: スモーク（ヘッドレス）**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラー・警告なし（出力を台帳へ）。
- [ ] **Step 2: 既存の台本が壊れていない**: `tools/visual-check/run.sh tests/visual/scenarios/door.json <スクラッチ>/door` と `visual-texture.json` → 終了コード 0（`run.sh` の変更が既存の `key`/`click`/`snap` を壊していないこと）。
- [ ] **Step 3: 新しい台本**: `tools/visual-check/run.sh tests/visual/scenarios/visual-art-editor.json <スクラッチ>/art-editor` → 終了コードと `result.json`、`expect_files` の結果を台帳へ。落ちたら原因を直す（Godot 側の不具合は CLAUDE.md §7 に従い、再現する台本の手順を足してから直す。判断が要るものは Issue にして番号を書く）。
- [ ] **Step 4: 画像（NOT RUN の扱い）**: `snap` で保存された画像のパスを台帳に列挙する。**画像を開いて見て「良い」と書くのは controller**。この Task の実装者は「画像を開いていない。見た目は NOT RUN」と書く。ただし、台本が通ったかどうか（F4 で開いた・保存ファイルができた・閉じてゲームに戻った）は、終了コードとファイルの存在から書いてよい。
- [ ] **Step 5: 台本が確かめていないこと**: 台帳に NOT RUN として列挙する（下の「NOT RUN」の項）。xdotool が Xvfb 上で Godot の `Control` に届くか自体が未確認なので、Step 3 の最初の実行で `snap` を取り、エディタが開いていない画像なら入力の経路から調べる（先に画像を 1 枚だけ開いて確かめてよい）。
- [ ] **Step 6: コミット**: `git status` で生成物（`.import`、`tests/visual/out` など）が混ざっていないことを確かめてから、`git add tests/visual tools/visual-check src/Godot && git commit -m "test(visual): drive the art editor with a scenario"`（帰属表示 2 行）→ push。

### Task 8: 最終確認

モデル: `haiku`

- [ ] **Step 1:** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS、**1419 件**（実際の出力の件数を書く。Task 1・3 の件数を実測と照らして数え直したときは、その差と理由を台帳へ）。
- [ ] **Step 2:** `bash tools/license-check/check.sh; echo $?` → `0`。
- [ ] **Step 3:** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 成功。`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラーなし。`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- mods; echo $?` → `0`。
- [ ] **Step 4:** `grep -rn "using Godot" src/Core` → 出力なし（Core に Godot 参照が無い）。`git diff --stat 5044412..HEAD` に、`src/Core/Art`、`src/Godot`、`tests/`、`tools/visual-check/run.sh` 以外が無いこと。`git status` がきれいで、`git rev-parse HEAD` と `git rev-parse origin/main` が同じこと。Issue #10・#11 が閉じていること（`gh api repos/tomiya7688/sand-box-game/issues/10 --jq .state`）。
- [ ] **Step 5:** 台帳に Decisions a〜l を `Ruling:` の形で、各タスクのコミット範囲とテスト件数、Issue の番号を書く。最終報告は台帳の判断をすべて含める。

## NOT RUN

- エディタ画面の表示・レイアウト・フォーカス、F4 の開閉、`PlayerController` の入力停止・再開、マウスの再捕捉（Task 7 の台本の実行結果と、controller が画像を開くまでは未実施）。
- 実際のマウスのドラッグ描画、右クリックの消去、塗りつぶし、スポイト、Ctrl+Z / Ctrl+Y の実機での動作（xdotool が `Control` に届くかも含めて Task 7 で初めて分かる）。ウィンドウ外での離し・フォーカス喪失の実機での動作。
- パレット・レイヤー一覧・保存パネルの見た目と操作、日本語の表示（フォントの有無）。
- `res://mods/base/textures/` への実際の保存の成否（エクスポート版・権限なしの `user://art/` への退避）。保存後に再起動なしで絵が反映されること（この段階では起こらない前提）。
- 描いた絵がブロックに貼られた見た目（段階 3 の範囲。作業 18 は本段階に含めない）。
- 実機の性能（`_Draw` は 256 セル + 格子線で、測定はしない）。
