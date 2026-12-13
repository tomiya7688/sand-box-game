# アートエディタ 段階 2（保存形式と PNG 書き出し）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `SandBox.Core.Art` に、(1) 色の 16 進表現（`null` / `#RRGGBB` / `#RRGGBBAA`）、(2) `sandbox-art` v1 の JSON の保存と読込（文字列の入出力まで）、(3) 合成結果を 16x16 RGBA の PNG にするエンコーダ、(4) ファイル名の検証とパスの組み立て、を作る。すべて xUnit で守る。ファイルの読み書き（`ArtFileStore`）、atlas、Godot の画面は含まない。

**Architecture:** 色の変換は `ArtColorHex` に 1 か所だけ置き、JSON はそれを使う。JSON の読込は「重複キー・深さの検査（`Utf8JsonReader`）→ `JsonDocument` の解析 → 検証 → 新しい `ArtCanvas` を作る」の順で、失敗しても呼び出し側の絵に触れない（新しい `ArtCanvas` を返すだけ）。PNG は移植元 `png_export.rs` のとおり、圧縮なし（stored）の deflate ブロックで書く（バイト列が実行ごと・環境ごとに変わらない）。名前は小文字の英数字とアンダースコアだけに限り、パスは検証済みの名前からだけ組み立てる。

**Tech Stack:** C# (.NET 8)、xUnit、`System.Text.Json`、`System.Security.Cryptography`（テストの SHA-256 のみ）。Godot の型は使わない。

**Spec:** `docs/superpowers/specs/2026-12-14-art-editor-design.md`（段階 2 は §9 の作業 6〜8、形式は §7、PNG は §6 の Ruling と §7）。

**移植元（Rust 版が正本）:** `/home/user/tomiya7688/dot_editor/rust/crates/hyper-dot-core/` の `src/project_json.rs`（`encoded_color`）、`src/project_json_import.rs`（`color`、`parse_project`）、`src/strict_json.rs`（重複キー・深さ 128）、`src/layered_project_json.rs`（レイヤーの検証）、`src/png_export.rs`、期待値は `tests/png_export.rs`、`tests/project_json_import.rs`、`tests/layered_project_json.rs`。移植しない: `resolution_field` 系（`retained_*`、`refined_cells`、解像度）。**名前・パスの検証は移植元に無い**（仕様書 §7 の正規表現が根拠）。

## Global Constraints

- `src/Core/Art` は Godot の型を一切使わない。ファイル入出力もしない（文字列とバイト列だけ）。
- 名前空間は `SandBox.Core.Art`、テストは `Core.Tests`、`tests/Core.Tests/Art/` の下。識別子は英語、コメントは日本語。
- 既存のテスト・コードを変えない（`ArtCanvas` も変えない。読込は `new ArtCanvas()` + `Restore(new ArtSnapshot(...))` で作る）。新しいファイルは `src/`・`tests/`・`docs/` の下で、`LICENSE` の別表の [ENGINE] の既存の行に当たる。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`（各ステップに全文を書く）。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も同じコミットへ進める（`git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`、fast-forward のみ、force しない）。コミットの末尾の 2 行はこのセッションの帰属表示（`Co-Authored-By` と `Claude-Session: https://claude.ai/code/session_01XBdQULL6iy4rUfZwnyR2JU`）に従う。
- Core テストの数: 基準は 1125 件（コミット 33b4bb3、**Task 1 の前に 1 回実行して確かめる**）。足すのは各タスクに列挙したテストだけで、合計 121 件。最終の期待値は 1125 + 121 = **1246**。Theory は行ごとに 1 件と数える。
- Rust の実行はこの環境ではできなかった（crates.io に届かず `cargo` がビルドできない）。そのため PNG の SHA-256 は、`png_export.rs` を Python で書き写して作った値（`zlib.crc32` / `zlib.adler32` を使用）で、Rust の出力を実行して得た値ではない。実装者は、SHA-256 が合わないときは、先にテスト側の最小デコーダで復号して画素が一致するかを調べ、実装と期待値のどちらが誤りかを切り分ける。

## Decisions

- a. **PNG は圧縮なし（stored）の deflate ブロックで書く。** 仕様書 §6 は `ZLibStream` と書くが、移植元は stored 固定で「バイト列が再現できる」ことを理由にしている。`ZLibStream` の出力は zlib の版で変わり得て、仕様書 §7 の「ファイルが実行ごとに変わらない」と合わない。ファイルは 16x16 で約 1.1 KiB なので大きさは問題にならない。テスト側の独立した復号に `ZLibStream` を使う（仕様書の「展開して戻す」はこの形で満たす）。間違っていた場合の費用: エンコーダの IDAT 部分の差し替えだけ（テストの SHA-256 も更新）。
- b. **読込の API は `bool TryLoad(string json, out ArtCanvas? canvas, out string error)`。** 失敗は例外にしない（ユーザーのファイルは壊れていることがあり、画面側がメッセージを出すだけで済む）。呼び出し側の編集中の絵は参照すら受け取らないので、置き換わらない。間違っていた場合の費用: ラッパー 1 つ。
- c. **`active_layer` と各レイヤーの `visible` は必須にする**（Rust 版は省略可で、省略時は先頭と表示）。この形式は自分で書いたものしか読まないので、欠けているファイルは壊れていると見なすほうが安全。間違っていた場合の費用: 既定値の 2 行。
- d. **未知のキーは無視する**（重複キーと深さの検査は未知のキーにも掛ける。Rust 版と同じ）。将来の項目の追加に耐えるため。
- e. **レイヤー名は、空白だけでなく「前後に空白がある」ものも読込エラーにする。** `ArtCanvas.AddLayer` が前後の空白を削るので、読み込んだ名前が削られて重複する事故を避ける。
- f. **`#RRGGBB00`（A=0 で RGB が 0 以外）は読めるが透明 `(0,0,0,0)` に正規化する**（Rust 版は隠れた RGB を残す。段階 1 の Decisions b と同じ意図した違い）。`#RRGGBBFF` は読める。書くときは透明 → `null`、不透明 → 6 桁、その他 → 8 桁、16 進は大文字（Rust の `{:02X}`）。
- g. **JSON の深さ 128 は「ルートも数えて 128 個の `{}` `[]` まで可、129 個目で拒否」**（`strict_json.rs` と `nesting_boundary_matches_the_reference...`）。`System.Text.Json` は重複キーを拒否しないので、`Utf8JsonReader`（`MaxDepth = 128`）で自前に検査する。キーは `GetString()` で `a` などの書き換えを戻してから比べる。
- h. **名前の検証は、`^[a-z][a-z0-9_]{0,31}$` を正規表現の `$` に頼らず書く**（.NET の `$` は末尾の `\n` の前にも一致するので `"stone\n"` を通してしまう）。ASCII の範囲を明示して、全角や `é` を拒否する。Windows の予約名（`con`、`nul` など）は規則に当たるが拒否しない（開発は Linux の `res://` 前提。仕様書 §10 R6）。間違っていた場合の費用: 禁止語の表を足すだけ。
- i. パスは `mods/base/textures/<name>.png` と `mods/base/textures/<name>.art.json` の相対パス（`/` 区切り）。`res://` の付与と実際の書き込みは段階 4 の `ArtFileStore`。

## Review Focus

1. 重複キー・深さ・NaN・末尾のゴミ（`System.Text.Json` の既定では重複キーを通す）: Task 4 `Load_RejectsMalformedDocuments`、`Load_NestingBoundary_128Ok129Rejected`。
2. 名前の検証の抜け穴（末尾の `\n`、全角、`..`、区切り、NUL、`null`）: Task 5 `IsValid_Invalid_ReturnsFalse`。
3. アルファ 0 の扱い（保存で `null`、読込で正規化、PNG の透明は RGB 0）: Task 1 `TryDecode_Valid`、Task 2 `Encode_Canvas_TransparentPixelsHaveZeroRgb`。
4. PNG の 65535 バイトの境界（複数ブロック）: Task 2 `Encode_Large200x100_SpansTwoStoredBlocks`。
5. 読込失敗で `canvas` が null になり、エラー文が空でないこと: Task 4 `Load_Failure_ReturnsNullCanvasAndMessage`。

### Task 1: 色の 16 進表現（`ArtColorHex`）

モデル: `haiku`（規則と値がすべて決まっている）

**Files:**
- Create: `src/Core/Art/ArtColorHex.cs`、`tests/Core.Tests/Art/ArtColorHexTests.cs`

**Interfaces:**
- Produces: `public static class ArtColorHex { public static string? Encode(ArtColor color); public static bool TryDecode(string? text, out ArtColor color); }`。`Encode`: `(0,0,0,0)` → `null`、A=255 → `#RRGGBB`、それ以外 → `#RRGGBBAA`（大文字）。`TryDecode`: `null` → 透明で `true`。文字列は長さ 7 または 9、先頭 `#`、残りが ASCII の 16 進（大小どちらも可）のときだけ `true`。A=0 は `ArtColor.Transparent` にそろえる（Decisions f）。失敗時の `color` は `Transparent`。

- [ ] **Step 0: 基準の確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 1125 件 PASS を確かめ、違えば本計画の件数を書き換える。
- [ ] **Step 1: 失敗するテスト**（`ArtColorHexTests`）:
  - `Encode_MatchesReference`（Theory、7 行 `(r,g,b,a)` → 期待。`project_json.rs` の `encoded_color` と `project_json_export.rs` の値）: `(0,0,0,0)` → `null`、`(255,0,0,255)` → `"#FF0000"`、`(0,20,30,255)` → `"#00141E"`、`(10,20,30,128)` → `"#0A141E80"`、`(1,2,3,128)` → `"#01020380"`、`(0,0,255,128)` → `"#0000FF80"`、`(0,0,0,255)` → `"#000000"`（黒は `null` にならない）。
  - `TryDecode_Valid`（Theory、8 行、`project_json_import.rs` の値）: `"#112233"` → `(17,34,51,255)`、`"#FF000080"` → `(255,0,0,128)`、`"#0000FF80"` → `(0,0,255,128)`、`"#00FF00"` → `(0,255,0,255)`、`"#ff0000"` → `(255,0,0,255)`、`"#0A141EFF"` → `(10,20,30,255)`、`"#11223300"` → `(0,0,0,0)`（正規化）、`null` → `(0,0,0,0)`。すべて `true`。
  - `TryDecode_Invalid`（Theory、10 行、すべて `false` で `color == ArtColor.Transparent`）: `"#12345Z"`（Rust のテストの値）、`"#FFF"`、`"#FFFFF"`、`"#FFFFFFF"`（8 文字）、`"FF0000"`、`"#FF00000"`（8 文字で `#` あり）、`""`、`"#"`、`"#FF0000 "`（末尾の空白）、`"#１２３４５６"`（全角数字）。
  - `EncodeDecode_RoundTrips`（Fact）: r,g,b ∈ {0,1,127,128,255}、a ∈ {1,128,254,255} の全組で `TryDecode(Encode(c))` が `c` に戻る。
  - 合計 26 件（7 + 8 + 10 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtColorHexTests` → FAIL（型が無くビルドできない）
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1151 件** = 1125 + 26）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add colour hex encoding for the save format"`（末尾に帰属表示 2 行）→ 作業ブランチと main へ push

### Task 2: PNG エンコーダ

モデル: `sonnet`（バイト形式の正しさ。値は下に固定済み）

**Files:**
- Create: `src/Core/Art/PngEncoder.cs`、`tests/Core.Tests/Art/PngEncoderTests.cs`

**Interfaces:**
- Consumes: `ArtCanvas.CompositeRgba()`（1024 バイト、行優先 RGBA）。
- Produces: `public static class PngEncoder { public static byte[] Encode(byte[] rgba, int width, int height); public static byte[] Encode(ArtCanvas canvas); internal static uint Crc32(ReadOnlySpan<byte> data); internal static uint Adler32(ReadOnlySpan<byte> data); }`。`png_export.rs` の `to_png` の写し: 署名 `89 50 4E 47 0D 0A 1A 0A`、IHDR（幅・高さは big-endian、`8,6,0,0,0`）、IDAT（zlib ヘッダ `78 01`、各行の先頭にフィルタ 0 を置いた走査線を 65535 バイトずつの stored ブロックに分け、最後だけ最終印 1、ブロックは `[最終印][len LE16][~len LE16][データ]`、末尾に Adler-32 big-endian）、IEND。チャンクは `[長さ BE32][種別][データ][CRC32 BE32]`。`Encode(rgba, …)` は渡された RGBA をそのまま書く（透明画素の RGB も触らない。Rust のテスト `png_round_trips_size_alpha_and_hidden_color` と同じ）。`Encode(canvas)` は `CompositeRgba()` を 16x16 で書く（合成が透明の RGB を 0 にする）。`width` / `height` が 1 未満、または `rgba.Length != width * height * 4` は `ArgumentException`（`ArgumentOutOfRangeException` を含む）。
- テストの補助 `Decode(byte[] png)`（Rust の `decode` の写し）: 署名、各チャンクの長さと CRC（独立にビット単位で計算）、IHDR が `8,6,0,0,0`、先頭が IHDR・末尾が IEND、stored ブロックと Adler-32 を確認して `(width, height, 行ごとの RGBA)` を返す。ほかに `ZLibStream` で IDAT を展開して stored 復号の結果と一致することを確かめる補助。

- [ ] **Step 1: 失敗するテスト**（`PngEncoderTests`。SHA-256 は小文字 16 進。ピクセル配置は 16x16、`(x,y)`）:
  - `Encode_Empty16x16_MatchesGoldenSha256`（Fact）: 全 0 の 1024 バイト → 長さ `1108`、SHA-256 = `2421830f1863f748041852866ed2b2aa94bac8b28e0a5f79d302387a71a6b770`。
  - `Encode_Empty16x16_ChunkLayout`（Fact）: 署名の 8 バイト。バイト 8〜11 が `00 00 00 0D`、12〜15 が `IHDR`、16〜23 が `00 00 00 10 00 00 00 10`、24〜28 が `08 06 00 00 00`、29〜32（IHDR の CRC）が `1F F3 FF 61`。IDAT の長さが `1051`（`00 00 04 1B`）、データ先頭が `78 01`、続くブロックヘッダが `01 10 04 EF FB`（最終印 1、長さ 1040 = `10 04`、補数 `EF FB`）、Adler-32 が `04 10 00 01`。末尾 12 バイトが `00 00 00 00 49 45 4E 44 AE 42 60 82`。
  - `Encode_ThreePixels_MatchesGoldenSha256`（Fact）: 空の RGBA に `(0,0)=(255,0,0,255)`、`(1,0)=(10,20,30,128)`、`(2,1)=(7,8,9,0)` を置く → 長さ `1108`、SHA-256 = `2de0950ad30922162517a0b668e8428b628d080d09c6126efecd44df6bd477a8`。
  - `Encode_RoundTripsSizeAlphaAndHiddenColor`（Fact）: 上と同じ入力を `Decode` → 幅・高さ `16`、`(0,0)=[255,0,0,255]`、`(1,0)=[10,20,30,128]`、`(2,1)=[7,8,9,0]`（隠れた RGB が残る）、`(0,1)=[0,0,0,0]`。
  - `Encode_Large200x100_SpansTwoStoredBlocks`（Fact。`large_png_spans_several_stored_blocks` の写し）: 画素 `(x,y)=(x, y, x^y, 200)`（各成分は byte に切る）の 200x100 → 長さ `80173`、SHA-256 = `26f208d849ec8395ded093f63997d8b542c8970b19182621af0437d060056fcd`。1 つ目のブロックは長さ `65535` で最終印 0、2 つ目は `14565`（= 80100 − 65535）で最終印 1。`Decode` の全画素が入力と一致し、`ZLibStream` の展開結果が走査線の列（80100 バイト）と一致。
  - `Encode_Canvas_UsesCompositeAndMatchesGolden`（Fact）: 新しい `ArtCanvas` の `(0,0)` を `(255,0,0,255)`、`(15,15)` を `(0,0,255,128)` にして `Encode(canvas)` → 長さ `1108`、SHA-256 = `33ce3a19887c5c5adf5e993360d078baea978eab6c6fe0b7bbf2492b9f9d547c`。同じキャンバスで 2 回呼んだ結果がバイト単位で等しい。
  - `Encode_Canvas_TransparentPixelsHaveZeroRgb`（Fact）: `Paint(3,3,new ArtColor(9,9,9,0))` と、非表示にした 2 枚目のレイヤーの `(4,4)` に赤を描いた状態で `Encode(canvas)` を `Decode` → 全 256 画素のうち A=0 のものはすべて `[0,0,0,0]`（`(4,4)` も）。
  - `Encode_InvalidArguments_Throw`（Theory、4 行 `(width,height,length)`）: `(16,16,1023)`、`(0,16,0)`、`(16,0,0)`、`(-1,1,4)` → `Assert.ThrowsAny<ArgumentException>`。
  - `Crc32_KnownVector`（Fact）: ASCII `"123456789"` → `0xCBF43926`（標準のチェック値。Rust のテストには無い）。
  - `Adler32_KnownVector`（Fact）: ASCII `"Wikipedia"` → `0x11E60398`（同上）。
  - 合計 13 件（1 + 1 + 1 + 1 + 1 + 1 + 1 + 4 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter PngEncoderTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1164 件** = 1151 + 13）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): add a deterministic PNG encoder"`（帰属表示 2 行）→ 作業ブランチと main へ push

### Task 3: JSON の保存（`ArtProjectJson.Save`）

モデル: `haiku`（出力の文字列を一字ずつ決めてある）

**Files:**
- Create: `src/Core/Art/ArtProjectJson.cs`、`tests/Core.Tests/Art/ArtProjectJsonSaveTests.cs`

**Interfaces:**
- Consumes: Task 1 の `ArtColorHex.Encode`、`ArtCanvas.LayerNames` / `ActiveLayerName` / `IsLayerVisible(name)` / `SampleLayer(name, x, y)`。
- Produces: `public static class ArtProjectJson { public const string FormatName = "sandbox-art"; public const int Version = 1; public static string Save(ArtCanvas canvas); }`。1 行（インデントなし）、キーの順は `format`、`version`、`width`、`height`、`active_layer`、`layers`、各レイヤーは `name`、`visible`、`pixels`（16 行 × 16 個。値は `ArtColorHex.Encode` の結果）。レイヤーは下から上の順。`Utf8JsonWriter` に `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` を使い、日本語の名前をエスケープしない。履歴は保存しない。`canvas` は変えない。

- [ ] **Step 1: 失敗するテスト**（`ArtProjectJsonSaveTests`）:
  - `Save_SingleLayer_MatchesExactText`（Fact）: 新しい `ArtCanvas` の `(1,0)` を `(122,92,58,255)`、`(2,0)` を `(122,92,58,176)` にして `Save` → 文字列が、テスト内で組み立てた `{"format":"sandbox-art","version":1,"width":16,"height":16,"active_layer":"layer1","layers":[{"name":"layer1","visible":true,"pixels":[[null,"#7A5C3A","#7A5C3AB0",null,…(計 16 個)],[null,…],…(計 16 行)]}]}` と完全一致（仕様書 §7 の例の値。1 行目以外は `null` だけの行）。
  - `Save_BlackIsNotNull`（Fact）: `(0,0)` を `(0,0,0,255)` → 出力に `"#000000"` が 1 回、画素 `(1,0)` は `null`。
  - `Save_TwoLayers_OrderVisibilityAndActive`（Fact）: `AddLayer("ink")`、`SetLayerVisible(false)`、`SelectLayer("layer1")` → `JsonDocument` で読んで `layers[0].name == "layer1"`、`layers[1].name == "ink"`、`layers[1].visible == false`、`active_layer == "layer1"`、`layers` の長さ 2。
  - `Save_DoesNotChangeCanvasAndIsDeterministic`（Fact）: 2 回の `Save` が同じ文字列、`UndoCount` と全画素が変わらない。
  - `Save_NonAsciiLayerName_IsNotEscaped`（Fact）: `AddLayer("背景")` の後、出力に `"name":"背景"` がそのまま含まれ、`\u` を含まない。
  - 合計 5 件。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtProjectJsonSaveTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1169 件** = 1164 + 5）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): save the sandbox-art v1 JSON"`（帰属表示 2 行）→ 作業ブランチと main へ push

### Task 4: JSON の読込と検証（`ArtProjectJson.TryLoad`）

モデル: `sonnet`（厳格な解析と、拒否の網羅という判断が要る）

**Files:**
- Modify: `src/Core/Art/ArtProjectJson.cs`
- Create: `tests/Core.Tests/Art/ArtProjectJsonLoadTests.cs`

**Interfaces:**
- Consumes: Task 1 の `ArtColorHex.TryDecode`、Task 3 の `Save`、`ArtLayer`（`internal` のコンストラクタ、`Pixels`、`Visible`）、`ArtSnapshot`、`ArtCanvas.Restore`。
- Produces: `public static bool TryLoad(string json, out ArtCanvas? canvas, out string error)`。成功で `error == ""`、失敗で `canvas == null` と空でない日本語のメッセージ。手順は Decisions b〜g:
  1. `Utf8JsonReader`（`MaxDepth = 128`、コメント・末尾のカンマは不許可）で全体を読み、同じオブジェクト内の重複キー（`GetString()` で戻した名前）を拒否。`NaN` / `Infinity` と、値の後ろの余計な内容も拒否。
  2. ルートはオブジェクト。`format == "sandbox-art"`（文字列）、`version == 1`（整数。`1.0` や `"1"` は拒否）、`width == 16`、`height == 16`、`layers` は 1〜`ArtCanvas.MaxLayers` 個の配列、`active_layer` は文字列で存在する名前に一致。
  3. 各レイヤー: オブジェクト、`name` は文字列で空でなく前後に空白がない（Decisions e）、名前は重複しない、`visible` は真偽値（必須）、`pixels` は 16 行 × 16 個の配列で、各要素は `null` か `ArtColorHex.TryDecode` が通る文字列。
  4. 通ったら `ArtLayer` を作って画素を入れ、`new ArtCanvas()` に `Restore(new ArtSnapshot(layers, activeIndex))` して返す（履歴は空）。

- [ ] **Step 1: 失敗するテスト**（`ArtProjectJsonLoadTests`。補助 `ValidJson()` は Task 3 の `Save` で作った 1 レイヤーの文字列。`Mutate(string caseName)` は `JsonNode` で該当の箇所を書き換えて文字列にする）:
  - `RoundTrip_PreservesLayersVisibilityActiveAndPixels`（Fact）: `layer1`、`背景`、`ink` の 3 枚。`ink` を非表示、`layer1` に `(0,0)=(255,0,0,255)`、`(15,15)=(10,20,30,128)`、`背景` に `(5,5)=(0,0,0,255)`、`SelectLayer("背景")`。`Save` → `TryLoad` が `true` で、名前の並び・各 `IsLayerVisible`・`ActiveLayerName == "背景"`・全レイヤーの全 256 画素（`SampleLayer`）・`CompositeRgba()` が元と等しく、`UndoCount == 0`、`CanUndo` / `CanRedo` が偽。
  - `RoundTrip_SaveLoadSave_IsIdentical`（Fact）: 上の絵で `Save` → `TryLoad` → `Save` が同じ文字列。
  - `Load_SpecExample_Loads`（Fact）: Task 3 の `Save_SingleLayer_MatchesExactText` と同じ文字列を読み、`(1,0)` が `(122,92,58,255)`、`(2,0)` が `(122,92,58,176)`、`(0,0)` が透明。
  - `Load_EightDigitColors_AlphaFFAccepted_Alpha0Normalised`（Fact）: `(0,0)` を `"#7A5C3AFF"`、`(1,0)` を `"#11223300"` に書き換えて読む → `(122,92,58,255)` と `(0,0,0,0)`。
  - `Load_Rejects_InvalidDocument`（Theory、29 行。`caseName` を `Mutate` に渡し、`TryLoad` が `false`、`canvas == null`）: `format-other`（`"other"`）、`format-missing`、`format-not-string`（`1`）、`version-2`、`version-string`（`"1"`）、`version-1.0`（`1.0`）、`version-missing`、`width-15`、`height-17`、`width-missing`、`layers-empty`（`[]`）、`layers-not-array`（`{}`）、`layer-not-object`（`[1]`）、`duplicate-names`（2 枚目の名前を `layer1`）、`blank-name`（`"  "`）、`padded-name`（`" ink"`）、`name-not-string`（`1`）、`visible-string`（`"yes"`）、`visible-missing`、`active-missing`、`active-unknown`（`"無い"`）、`active-not-string`（`1`）、`pixels-missing`、`pixels-15-rows`、`row-15-cells`、`row-not-array`、`colour-bad-hex`（`"#12345Z"`）、`colour-number`（`5`）、`colour-short`（`"#FFF"`）。（Rust の `malformed_layered_documents_are_rejected` と `malformed_shapes_colors...` の写しと、仕様書 §7 の検証項目。）
  - `Load_RejectsMalformedDocuments`（Theory、10 行、`false`。`project_json_import.rs` の `duplicates_nonstandard_numbers...` の写し。`{...}` は `ValidJson()` の `{` 直後に差し込む）: ルートの重複キー（`"version":1,"version":1` を足す）、未知のキーの中の重複（`"extra":{"a":1,"a":2}`）、エスケープで書き換えた重複（`"name"` と `"name"` が同じレイヤーに）、`"extra":NaN`、`"extra":Infinity`、末尾のゴミ（`ValidJson() + " {}"`）、`"[]"`、`"null"`、`""`、途中で切れた `ValidJson()` の前半。
  - `Load_NestingBoundary_128Ok129Rejected`（Fact。`nesting_boundary_matches_the_reference...` の写し）: `"extra":` に `[` を 127 個ネストした値（ルート込みで 128）→ `true`。128 個（ルート込みで 129）→ `false`。
  - `Load_LayerCountBoundary_64Ok65Rejected`（Fact）: 64 枚（名前 `l1`〜`l64`）→ `true`、65 枚 → `false`。
  - `Load_Failure_ReturnsNullCanvasAndMessage`（Fact）: `TryLoad("{}")` が `false`、`canvas == null`、`error` が空でない。成功時は `error == ""`。
  - `Load_UnknownExtraKeys_AreIgnored`（Fact）: ルートとレイヤーに `"extra":{"a":[1,2]}` を足しても `true`（Decisions d）。
  - 合計 47 件（4 + 29 + 10 + 1 + 1 + 1 + 1。上の Fact 4 件は `RoundTrip` 2、`SpecExample`、`EightDigit`）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtProjectJsonLoadTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。`version-1.0` が通ってしまう場合は、数値の生の文字列（`GetRawText()`）が `1` と一致することを確かめる。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1216 件** = 1169 + 47）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): load and validate the sandbox-art v1 JSON"`（帰属表示 2 行）→ 作業ブランチと main へ push

### Task 5: 名前の検証とパスの組み立て（`ArtNames`）

モデル: `haiku`（規則と値がすべて決まっている）

**Files:**
- Create: `src/Core/Art/ArtNames.cs`、`tests/Core.Tests/Art/ArtNamesTests.cs`

**Interfaces:**
- Produces: `public static class ArtNames { public const int MaxLength = 32; public const string TextureDirectory = "mods/base/textures"; public static bool IsValid(string? name); public static string PngPath(string name); public static string JsonPath(string name); }`。`IsValid`: `null` でなく、長さ 1〜32、先頭が `a`〜`z`、2 文字目以降が `a`〜`z` / `0`〜`9` / `_`（ASCII の範囲を直接比べる。正規表現の `$` と `\d` は使わない。Decisions h）。`PngPath` = `mods/base/textures/<name>.png`、`JsonPath` = `mods/base/textures/<name>.art.json`。無効な名前は `ArgumentException`。

- [ ] **Step 1: 失敗するテスト**（`ArtNamesTests`）:
  - `IsValid_Valid_ReturnsTrue`（Theory、6 行）: `"a"`、`"stone2"`、`"dirt_top"`、`"a_"`、`"a0"`、`"z9_z"`。
  - `IsValid_Invalid_ReturnsFalse`（Theory、18 行）: `null`、`""`、`"Stone"`、`"2stone"`、`"_x"`、`"a b"`、`"a-b"`、`"a.b"`、`".."`、`"../a"`、`"a/b"`、`"a\\b"`、`"stone\n"`、`"a\u0000b"`、`"ａｂ"`（全角）、`" a"`、`"é"`、`"a:b"`。
  - `IsValid_LengthBoundary_32Ok33Rejected`（Fact）: `new string('a', 32)` が真、`new string('a', 33)` が偽。
  - `PngPath_BuildsRelativePath`（Fact）: `PngPath("stone2") == "mods/base/textures/stone2.png"`。
  - `JsonPath_BuildsRelativePath`（Fact）: `JsonPath("stone2") == "mods/base/textures/stone2.art.json"`。
  - `Paths_InvalidName_Throw`（Theory、3 行）: `"../x"`、`""`、`"A"` で `PngPath` と `JsonPath` の両方が `ArgumentException`。
  - 合計 30 件（6 + 18 + 1 + 1 + 1 + 3）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtNamesTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1246 件** = 1216 + 30）
- [ ] **Step 5: コミット**: `git add src/Core/Art tests/Core.Tests/Art && git commit -m "feat(art): validate art names and build texture paths"`（帰属表示 2 行）→ 作業ブランチと main へ push

### Task 6: 最終確認

モデル: `haiku`（コマンドを実行して結果を台帳に書くだけ）

- [ ] **Step 1:** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS、**1246 件**であること（実際の出力の件数を書く）。
- [ ] **Step 2:** `bash tools/license-check/check.sh` → 終了コード 0（`echo $?` で確かめる）。
- [ ] **Step 3:** `git diff --stat 33b4bb3..HEAD` に `src/Core/Art`、`tests/Core.Tests/Art`、`docs/` 以外が無いこと（`ArtCanvas.cs` などの既存ファイルが変わっていないことも確かめる）。
- [ ] **Step 4:** `git status` がきれいで、`git rev-parse HEAD` と `git rev-parse origin/main` が同じこと。
- [ ] **Step 5:** 台帳（`.superpowers/sdd/art-editor-phase2/progress.md`）に、Decisions a〜i を `Ruling:` の形で、各タスクのコミット範囲とテスト件数を書く。

## NOT RUN

この段階は Core だけで **Godot には触れない**（`src/Godot`、`scenes/`、`project.godot` は変更なし）。ヘッドレスで実行できるのは上のテストとライセンス検査だけ。次は実行していない（段階 4 以降の範囲）: ファイルへの書き込み（一時ファイル経由の置換、`ArtFileStore`）、Godot の `Image.LoadFromFile` での PNG の読み込み、PNG を実際の画像として開いた見た目の確認、Rust 版の実行による PNG の突き合わせ（cargo が使えず、期待値は Python による転記で得た。上の Global Constraints）。
