# アートエディタ 段階 3（atlas と mod の接続）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 描いた絵（16x16 RGBA の PNG）を、ブロックの `texture: "art:<name>"` から参照して、ゲーム内のブロックの面に貼れるようにする。(1) atlas を RGBA 化して絵のセルを足す、(2) `CellIndexFor` / UV、(3) `ModLoader` の `art:` 対応、(4) `ChunkMesher` の頂点色（絵の面は白 × AO）、(5) Godot の `AtlasTextureBuilder` の RGBA 化と PNG の読み込み。エディタ画面（段階 4）は含まない。

**Architecture:** 乗数 atlas（`BuildPixels`、1 画素 1 バイト）は残し、その隣に `BuildRgba` を足す（乗数セルは灰色の RGBA、絵のセルは絵のまま）。絵の名前の並び（atlas のセル順）は `BlockRegistry` が登録順に持ち、`ChunkMesher` と `AtlasTextureBuilder` は同じ並びを使う。`ModLoader` は PNG の存在・名前・セルの空きを登録前に検査し、だめなら警告して `Texture = null`（読み込みは落とさない。今の未知の模様と同じ）。PNG の読みは Core にデコーダを持たず Godot の `Image.LoadFromFile` に任せる（仕様書 §6）。Godot 側は仕様書が求める範囲（RGBA 化、PNG を atlas へ渡す配線）だけ触る。

**Tech Stack:** C# (.NET 8)、xUnit。Core は Godot 参照なし。Godot 4.3 .NET（Task 7〜8 のみ）。

**Spec:** `docs/superpowers/specs/2026-12-14-art-editor-design.md`（§8 atlas、§9 段階 3 の作業 9〜12、§10 R3・R4・R8、§11 NOT RUN）。見た目の仕様は `docs/superpowers/specs/` の visual 仕様（atlas は `TextureAtlasLayout`、頂点色は `AmbientOcclusion`）に従う。

## Global Constraints

- `src/Core` は Godot の型を使わない。Core のテストはヘッドレス。既存のテストと `BuildPixels` の結果は変えない（既存の `CellIndex` / `CellUv` / `IsKnown` も変えない）。
- 名前空間 `SandBox.Core`（atlas・mesher・registry）、`SandBox.Core.Art`（`ArtTile`）。識別子は英語、コメントは日本語。テストは `tests/Core.Tests/`。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`（各ステップに全文を書く）。基準は **1249 件**（HEAD bfb5cfa、Task 1 の前に 1 回実行して確かめ、違えば件数を書き換える）。Theory は行ごとに 1 件と数える。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も進める（`git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`、fast-forward のみ、force しない）。コミットの末尾は帰属表示 2 行（`Co-Authored-By` と `Claude-Session`）。
- 新しいファイルは `src/`・`tests/`・`docs/`・`mods/` の下（[ENGINE] の既存の行）。Task 8 で `tests/visual/fixtures/` を足すので、`tools/license-check/check.sh` で分類漏れが無いことを確かめる。
- 台帳は `.superpowers/sdd/art-editor-phase3/progress.md`（Ruling は `Ruling: <決めたこと> — <理由> — <間違っていた場合の費用>`）。
- 見た目（色味、AO との重なり、縁のにじみ、遠景）は、ヘッドレスのテストでは確かめられない。Task 8 で保存された画像を開いて記録するが、それまでは **NOT RUN**。テストの合格を見た目の確認と書かない。

## Decisions（仕様書が沈黙・曖昧な点の判断）

- a. **絵の名前の並びは `BlockRegistry.ArtTextureNames`（`art:` を除いた名前、最初に登録された順、重複なし）。** 仕様書は `artNames` の出どころを書いていない。レジストリが唯一の正本なら、mesher と atlas の並びがずれない。間違っていた場合の費用: 並びの持ち主の付け替え（呼び出し 2 か所）。
- b. **絵の升の数は `Columns * Rows - Patterns.Length = 11`（`ArtCapacity`）。** 12 個目の別名は `ModLoader` が警告して `Texture = null`。`BlockRegistry.Register` も 12 個目で `InvalidOperationException`（二重の安全網）。8x8 への拡張は後続（仕様書 §8）。
- c. **`IsArt(texture)` は「`art:` の後ろが `ArtNames.IsValid` を通る」ときだけ真。** `art:../x` や `art:Stone` は `IsArt` が偽・`IsKnown` も偽なので、`ModLoader` は既存の「未知の模様」の警告に落ちる。間違っていた場合の費用: 警告文の違いだけ。
- d. **`ModLoader` は PNG を `<mod>/textures/<name>.png` から、全 mod を名前順に探して最初のものを使う。** 仕様書は `mods/*/textures/<name>.png` とだけ書く。見つけたパスは `ModLoader.ArtTexturePaths`（名前 → パス）に残し、Godot 側がそれを読む。間違っていた場合の費用: 探索順の差し替え 1 か所。
- e. **絵のセルは `BuildRgba` では絵のまま（仕様書のテスト）。だが材質の `AlbedoColor = Gain(1.10)` が掛かるので、Godot に渡す直前に `ScaleArtCellsForGain`（各色を `Round(v / 1.10)`）で割り戻す。** 仕様書は頂点色を白 × AO にするだけで、この 1.10 倍に触れていない。割らないと絵が約 10% 明るく出る。乗数セルは乗数 1.0 = 232 の灰色で、この 1.10 倍と合って従来と同じになる（R3）。間違っていた場合の費用: 絵の明るさが 10% ずれるだけで、関数 1 つの差し替え。
- f. **絵のアルファは使わない（不透明パスで描く）。** 透明な画素は RGB=0 の黒で出る。半透明・抜きの描画は別の計画で、範囲外。台帳に記録し、最終タスクで GitHub の Issue にする（CLAUDE.md §7）。
- g. **形のあるブロック（`EmitBox`）が絵のとき、頂点色は白（AO なし。今の形ブロックと同じ規則）。** 間違っていた場合の費用: `EmitBox` の 1 行。
- h. **`ArtTileSource`（仕様書 §4 の名前）は作らない。** PNG の読みは Godot の `ArtTileLoader`、受け渡しは `ArtTile` 1 型で足りる。間違っていた場合の費用: 型の改名だけ。
- i. **PNG が 16x16 でない・読めない（R4）ときは、Godot 側で警告して乗数 1.0 の灰色の升にする（落とさない）。** `ModLoader` は存在だけを検査する（Core は PNG を解かない）。

## Review Focus

1. 既存の atlas・mesher の挙動が変わっていないこと: 既存テストの全件 PASS、Task 2 `BuildRgba_NoArts_PatternCellsMatchBuildPixels`。
2. mesher と atlas の升の並びが同じ名前表から出ること: Task 6 の統合テスト。
3. `ModLoader` の拒否の網羅（欠落・不正な名前・升の溢れ）と、読み込みが落ちないこと: Task 4。
4. 絵の面の頂点色が白 × AO で、乗数の面は従来どおりであること: Task 5。
5. Godot 側の変更が仕様の範囲を超えていないこと（`AtlasTextureBuilder`、`ArtTileLoader`、`ChunkNode` / `Main` の配線のみ）: Task 7。

### Task 1: 升の番号と UV（`IsArt` / `CellIndexFor` / `CellUvFor`）

モデル: `haiku`（規則と値がすべて決まっている）

**Files:**
- Modify: `src/Core/Rendering/Visual/TextureAtlasLayout.cs`
- Create: `tests/Core.Tests/TextureAtlasArtCellTests.cs`

**Interfaces:**
- Produces（`TextureAtlasLayout` に追加。既存は変えない）: `public const string ArtPrefix = "art:"`、`public const int ArtCapacity = Columns * Rows - 5`（= 11。5 は `ProceduralTile.Patterns.Length`、定数式にできなければ `static readonly`）、`public static bool IsArt(string? texture)`、`public static int CellIndexFor(string texture, IReadOnlyList<string> artNames)`、`public static Vec2 CellUvFor(string texture, IReadOnlyList<string> artNames, float u, float v)`。
- `CellIndexFor`: 模様名は `CellIndex` と同じ。`art:<name>` は `Patterns.Length + artNames.IndexOf(name)`。未知の模様・`IsArt` が偽の `art:` ・名前が `artNames` に無い・`artNames.Count > ArtCapacity`・`null` は `ArgumentException`。`CellUvFor`: 同じ升の求め方で、既存の `CellUv` と同じ式（半画素内側）。u・v が 0..1 の外は `ArgumentOutOfRangeException`。

- [ ] **Step 0: 基準の確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 1249 件 PASS。
- [ ] **Step 1: 失敗するテスト**（`TextureAtlasArtCellTests`）:
  - `IsArt_ReturnsExpected`（Theory、9 行）: `"art:stone2"` 真、`"art:a"` 真、`"art:a_1"` 真、`"art:"` 偽、`"art:Stone"` 偽、`"art:../x"` 偽、`"speckle"` 偽、`"ART:x"` 偽、`null` 偽。
  - `ArtCapacity_Is11`（Fact）: `11`。
  - `CellIndexFor_Pattern_EqualsCellIndex`（Theory、5 行 `speckle`/`grain`/`blocks`/`leafy`/`flat` → 0..4。`artNames` は `["a"]`）。
  - `CellIndexFor_ArtFirstAndSecond`（Fact）: `("art:stone2", ["stone2"])` → 5、`("art:b", ["a","b"])` → 6。
  - `CellIndexFor_EleventhArt_Is15`（Fact）: 名前 `n1`〜`n11`、`art:n11` → 15。
  - `CellIndexFor_Invalid_Throws`（Theory、5 行、`ArgumentException`）: `("art:b", ["a"])`、`("art:a", [])`、`("bogus", ["a"])`、`("art:", ["a"])`、`(null, ["a"])`。
  - `CellIndexFor_MoreThanCapacityNames_Throws`（Fact）: 12 個の名前を渡すと（`art:n1` でも）`ArgumentException`。
  - `CellUvFor_ArtCell5Corners`（Fact）: `("art:a", ["a"], 0, 0)` が `Vec2(0.2578125f, 0.2578125f)`、`(1, 1)` が `Vec2(0.4921875f, 0.4921875f)`（升 5 = 列 1・行 1）。
  - `CellUvFor_Cell15Corners`（Fact）: 11 個の名前の最後で `(0,0)` → `Vec2(0.7578125f, 0.7578125f)`、`(1,1)` → `Vec2(0.9921875f, 0.9921875f)`。
  - `CellUvFor_Pattern_EqualsCellUv`（Fact）: `CellUvFor("grain", ["a"], 0.3f, 0.7f) == CellUv("grain", 0.3f, 0.7f)`。
  - `CellUvFor_AllArtCells_StayInsideTheirCell`（Fact）: 11 升すべてで u,v ∈ {0, 0.5, 1} の UV が、その升の範囲 `[col/4, (col+1)/4]` × `[row/4, (row+1)/4]` に入り、0..1 に収まる。
  - `CellUvFor_OutOfRange_Throws`（Fact）: u = -0.1 と v = 1.1 で `ArgumentOutOfRangeException`。
  - 合計 28 件（9 + 1 + 5 + 1 + 1 + 5 + 1 + 1 + 1 + 1 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter TextureAtlasArtCellTests` → FAIL（ビルドできない）
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。`CellUv` と `CellUvFor` で式を共有する（升番号 → UV の private 関数）。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1277 件** = 1249 + 28）
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "feat(atlas): cell index and UV for art textures"`（帰属表示 2 行）→ 作業ブランチと main へ push

### Task 2: RGBA の atlas（`ArtTile` / `BuildRgba` / `ScaleArtCellsForGain`）

モデル: `sonnet`（既存の atlas を壊さない判断と、Gain の扱い）

**Files:**
- Create: `src/Core/Art/ArtTile.cs`、`tests/Core.Tests/TextureAtlasRgbaTests.cs`
- Modify: `src/Core/Rendering/Visual/TextureAtlasLayout.cs`

**Interfaces:**
- Produces: `namespace SandBox.Core.Art; public sealed record ArtTile(string Name, byte[] Rgba);`（`Rgba` は 1024 バイト、行優先）。`TextureAtlasLayout` に `public static byte[] BuildRgba(IReadOnlyList<ArtTile> arts)`（長さ `AtlasSize * AtlasSize * 4`、行優先 RGBA。模様セルは `BuildPixels` の値 b を `(b,b,b,255)`、未使用セルは `(232,232,232,255)`、`arts[i]` は升 `Patterns.Length + i` に絵のまま）。`public static byte[] ScaleArtCellsForGain(byte[] rgba, int artCount)`（新しい配列を返し、入力は変えない。絵の升の R,G,B を `Math.Round(v / ProceduralTile.Gain, MidpointRounding.AwayFromZero)`、A と他の升は変えない。Decisions e）。
- 例外（`ArgumentException`）: `arts` が 11 個を超える、`Rgba` の長さが 1024 でない、`Name` が `ArtNames.IsValid` でない、名前の重複。`ScaleArtCellsForGain` は `rgba.Length != 16384` または `artCount` が 0..11 の外。

- [ ] **Step 1: 失敗するテスト**（`TextureAtlasRgbaTests`。補助 `Tile(name)` は `(0,0)=(255,0,0,255)`、`(15,15)=(0,0,255,255)`、`(8,8)=(10,20,30,128)`、他は `(0,0,0,0)` の 16x16）:
  - `BuildRgba_NoArts_LengthIs16384`（Fact）。
  - `BuildRgba_NoArts_PatternCellsMatchBuildPixels`（Fact）: 升 0〜4 の全画素で `(R,G,B,A) == (p,p,p,255)`（`p = BuildPixels()` の同じ位置）。
  - `BuildRgba_NoArts_UnusedCellsAreGray232`（Fact）: 升 5〜15 の全画素が `(232,232,232,255)`。
  - `BuildRgba_OneArt_CellMatchesArtExactly`（Fact）: 升 5 の 256 画素が `Tile` のバイトと一致（`(16+x, 16+y)`）。
  - `BuildRgba_OneArt_OtherCellsUnchanged`（Fact）: 升 0〜4・6〜15 が `arts` 無しの結果と同一。
  - `BuildRgba_TwoArts_UseCells5And6`（Fact）: 2 枚目の絵が升 6（列 2・行 1）に入る。
  - `BuildRgba_Invalid_Throws`（Theory、3 行）: 12 枚、`Rgba` が 1023 バイト、同じ名前を 2 回。
  - `ScaleArtCellsForGain_RoundsPerChannel`（Theory、5 行 入力 → 期待）: `255 → 232`、`128 → 116`、`100 → 91`、`10 → 9`、`0 → 0`（升 5 の `(0,0)` に `(v,v,v,200)` を置いて検査）。
  - `ScaleArtCellsForGain_KeepsAlphaAndNonArtCells`（Fact）: A は変わらず、`artCount = 1` のとき升 0〜4・6〜15 は入力と同一。
  - `ScaleArtCellsForGain_DoesNotModifyInput`（Fact）。
  - `ScaleArtCellsForGain_Invalid_Throws`（Fact）: 長さ違い、`artCount = 12`、`artCount = -1`。
  - 合計 17 件（1 + 1 + 1 + 1 + 1 + 1 + 3 + 5 + 1 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter TextureAtlasRgbaTests` → FAIL
- [ ] **Step 3: 実装**: 上記 Interfaces のとおり。`BuildPixels` は触らない。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1294 件** = 1277 + 17）
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "feat(atlas): build the RGBA atlas with art cells"`（帰属表示 2 行）→ push

### Task 3: 絵の名前表（`IsArtTexture` / `BlockRegistry.ArtTextureNames`）

モデル: `haiku`

**Files:**
- Modify: `src/Core/Blocks/BlockDefinition.cs`、`src/Core/Blocks/BlockRegistry.cs`
- Create: `tests/Core.Tests/BlockRegistryArtTests.cs`

**Interfaces:**
- Produces: `BlockDefinition.IsArtTexture`（`Texture` が `TextureAtlasLayout.IsArt` を通れば真。record のプロパティ）。`BlockRegistry.ArtTextureNames`（`IReadOnlyList<string>`、`art:` を除いた名前、最初に登録された順、重複なし）。`Register` は 12 個目の別名で `InvalidOperationException`（Decisions b）、登録は行われない。

- [ ] **Step 1: 失敗するテスト**（`BlockRegistryArtTests`）:
  - `IsArtTexture_ReturnsExpected`（Theory、3 行）: `"art:a"` 真、`null` 偽、`"speckle"` 偽。
  - `ArtTextureNames_FreshRegistry_IsEmpty`（Fact）。
  - `ArtTextureNames_FirstRegistrationOrderWithoutDuplicates`（Fact）: テクスチャ `art:b`、`speckle`、`null`、`art:a`、`art:b` の順に登録 → `["b","a"]`。
  - `ArtTextureNames_InvalidArtName_NotListed`（Fact）: `art:Bad` を登録しても表に入らない。
  - `Register_TwelfthDistinctArtName_ThrowsAndDoesNotRegister`（Fact）: 11 個までは通り、12 個目で `InvalidOperationException`、`Count` が増えない。同じ名前の再利用は 12 個目でも通る。
  - `Register_SameArtNameAgain_IsAllowedAtCapacity`（Fact）: 11 個目の名前を使う別のブロックを足せる。
  - 合計 8 件（3 + 1 + 1 + 1 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter BlockRegistryArtTests` → FAIL
- [ ] **Step 3: 実装**: 上記のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1302 件** = 1294 + 8）
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "feat(blocks): track art texture names in the registry"`（帰属表示 2 行）→ push

### Task 4: `ModLoader` の `art:` 対応

モデル: `haiku`（拒否の条件と警告の対象が決まっている）

**Files:**
- Modify: `src/Core/Mods/ModLoader.cs`
- Create: `tests/Core.Tests/ModLoaderArtTextureTests.cs`

**Interfaces:**
- Consumes: Task 1 の `IsArt` / `ArtCapacity`、Task 3 の `ArtTextureNames`、`ArtNames.IsValid`。
- Produces: `public IReadOnlyDictionary<string, string> ArtTexturePaths`（名前 → PNG のフルパス）。`LoadBlocks` の `texture` 検査を、(1) `IsArt` が真なら PNG を全 mod の `<mod>/textures/<name>.png`（mod は名前順）から探し、見つからなければ警告（文面に `texture` と `art:<name>` を含む）して `Texture = null`、(2) 見つかったが、新しい別名で `ArtTextureNames.Count == ArtCapacity` なら警告して `Texture = null`、(3) 通れば `ArtTexturePaths[name]` に記録、(4) `IsArt` が偽で `IsKnown` も偽（`art:../x` など）は従来の「未知のパターン」警告、にする。模様名の挙動は変えない。読み込みは落とさず、ブロック自体は登録される。`LoadBlocks` が全 mod の一覧を使えるよう、呼び出しを調整する。

- [ ] **Step 1: 失敗するテスト**（`ModLoaderArtTextureTests`。補助は `ModLoaderStructureTests` の `Put` と同じ形。`blocks/*.json` と `textures/*.png`（`PngEncoder.Encode(new byte[1024], 16, 16)`）を一時フォルダに置く）:
  - `ArtInSameMod_IsKept`（Fact）: `texture: "art:stone2"`、PNG あり → `Texture == "art:stone2"`、警告 0 件、`ArtTexturePaths["stone2"]` がその PNG のフルパス、`registry.ArtTextureNames == ["stone2"]`。
  - `ArtInOtherMod_IsFoundAcrossMods`（Fact）: ブロックは mod `b`、PNG は mod `a` → 採用され、パスは `a` のもの。
  - `MissingPng_WarnsAndClearsTexture`（Fact）: `art:missing` → 警告が 1 件で `art:missing` を含み、`Texture == null`、ブロックは登録済み、`ArtTextureNames` は空。
  - `InvalidArtName_FallsBackToUnknownPatternWarning`（Theory、3 行 `"art:../x"`、`"art:Stone"`、`"art:"`）: 警告 1 件、`Texture == null`、登録済み。
  - `EleventhArtOk_TwelfthRejected`（Fact）: 別名 11 個（`n1`〜`n11`）はすべて採用、12 個目（`n12`）は警告して `Texture == null`、`ArtTextureNames.Count == 11`。
  - `TwoBlocksShareOneArt_UseOneSlot`（Fact）: 同じ `art:a` を使う 2 ブロックで `ArtTextureNames == ["a"]`、どちらも採用。
  - `PatternTextures_Unchanged`（Fact）: `grain` は保持、`bogus` は従来どおり警告して `Texture == null`。
  - `BlockJson_KeepsArtTextureString`（Fact、`BlockJson.Parse` に `"texture":"art:stone2"` → `Texture == "art:stone2"`）。
  - 合計 10 件（1 + 1 + 1 + 3 + 1 + 1 + 1 + 1）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ModLoaderArtTextureTests` → FAIL
- [ ] **Step 3: 実装**: 上記のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1312 件** = 1302 + 10）。続けて `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- mods; echo $?` → `0`。
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "feat(mods): accept art: texture references in blocks"`（帰属表示 2 行）→ push

### Task 5: `ChunkMesher` の頂点色と UV

モデル: `sonnet`（頂点色・UV・形ブロックにまたがる統合）

**Files:**
- Modify: `src/Core/Rendering/ChunkMesher.cs`
- Create: `tests/Core.Tests/ChunkMesherArtTests.cs`

**Interfaces:**
- Consumes: Task 1 の `CellUvFor`、Task 3 の `IsArtTexture` / `ArtTextureNames`。
- Behavior: 面の UV は `CellUvFor(def.Texture ?? DefaultPattern, registry.ArtTextureNames, …)`（`Build` の 4 つのオーバーロードの先頭で表を 1 回取る）。`IsArtTexture` の面（通常の面）の頂点色は `AmbientOcclusion.Apply(new Color32(255,255,255), level)`、形ブロックの箱の面は白（Decisions g）。それ以外は変えない（`def.Color` × AO）。

- [ ] **Step 1: 失敗するテスト**（`ChunkMesherArtTests`。`ChunkMesherUvTests` の `Setup` と同じ形。ブロック色は `new Color32(200,100,50)`）:
  - `ArtBlock_IsolatedFaces_AreWhite`（Fact）: 孤立した 1 ブロック → 24 頂点すべてが `(255,255,255)`。
  - `ArtBlock_ColorsEqualWhiteBlockColors_WithAoNeighbours`（Fact）: 同じ配置（床と、角に当たる 1 ブロックを隣に置いて AO が level 3 でない頂点を作る）を、(a) 色 `(255,255,255)` の通常ブロック、(b) 色 `(200,100,50)` の `art:a` ブロックで作り、`Colors` の列が一致する。さらに (b) に `(R,G,B)` が 255 未満の灰色（`R==G==B`）の頂点が 1 つ以上ある。
  - `ArtBlock_Uvs_UseArtCell`（Fact）: `art:a` 1 ブロックの全 24 頂点の UV が、面ごとに `CellUvFor("art:a", ["a"], …)` の角の並び `(0,0)(0,1)(1,1)(1,0)` と一致し、すべて升 5 の範囲 `[0.25, 0.5]` に入る。
  - `TwoArtNames_UseCells5And6`（Fact）: `art:a` を先に、`art:b` を後に登録 → 各ブロックの UV の升が 5 と 6。
  - `ArtBlockAndPatternBlock_ColorsAreIndependent`（Fact）: 同じチャンクに通常ブロック（色 `(200,100,50)`）と art ブロックを離して置く → 通常は従来の `def.Color` × AO、art は白。
  - `ArtShapedBlock_BoxFacesAreWhite`（Fact）: `art:a` の柱状の形ブロックの全頂点が `(255,255,255)`、UV は升 5。
  - 合計 6 件。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ChunkMesherArtTests` → FAIL
- [ ] **Step 3: 実装**: 上記のとおり。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1318 件** = 1312 + 6。既存の `ChunkMesher*` テストが変わらず通ること）
- [ ] **Step 5: コミット**: `git add src/Core tests/Core.Tests && git commit -m "feat(mesher): white-times-AO vertex colour and art cell UVs"`（帰属表示 2 行）→ push

### Task 6: Core の通し試験（mod → レジストリ → mesher → atlas）

モデル: `haiku`

**Files:**
- Create: `tests/Core.Tests/ArtAtlasIntegrationTests.cs`

**Interfaces:** Consumes: 全 Core の新 API。コードは足さない（足りないものがあれば前のタスクの欠陥として直す）。

- [ ] **Step 1: 失敗しうるテスト**:
  - `ModToMesherToAtlas_FaceUvSamplesTheDrawnPixel`（Fact）: 一時フォルダに mod を作り、`ArtCanvas`（`(0,0)=(255,0,0,255)`、`(15,15)=(0,0,255,255)`）の `PngEncoder.Encode(canvas)` を `textures/mine.png` に、`texture: "art:mine"` のブロックを `blocks/` に置く。`ModLoader.LoadMods` → `registry.ArtTextureNames == ["mine"]` → 孤立ブロックを `ChunkMesher` で作り、`ArtTile("mine", canvas.CompositeRgba())` で `BuildRgba` → 面の頂点 0 の UV（`(0,0)` の角）を atlas 画素 `(floor(u*64), floor(v*64))` に引くと `(255,0,0,255)`、頂点 2（`(1,1)` の角）では `(0,0,255,255)`。
  - `NoArtWorld_AtlasPatternCellsUnchanged`（Fact）: 絵が無い登録で `BuildRgba([])` の模様セルの RGB が `BuildPixels` と一致し、`ChunkMesher` の既存ブロックの UV が従来の `CellUv` と一致（Task 2・5 の全体版）。
  - 合計 2 件。
- [ ] **Step 2: 実行**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ArtAtlasIntegrationTests` → PASS（FAIL なら原因のタスクの実装を直す。テストの期待値を合わせない）
- [ ] **Step 3: 全件**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（**1320 件** = 1318 + 2）
- [ ] **Step 4: コミット**: `git add tests/Core.Tests && git commit -m "test(art): end-to-end check from mod file to atlas pixel"`（帰属表示 2 行）→ push

### Task 7: Godot 側（`ArtTileLoader`・`AtlasTextureBuilder`・配線）

モデル: `sonnet`（Godot の複数ファイルの統合）

**Files:**
- Create: `src/Godot/Visual/ArtTileLoader.cs`
- Modify: `src/Godot/Visual/AtlasTextureBuilder.cs`、`src/Godot/ChunkNode.cs`、`src/Godot/Main.cs`

**Interfaces:**
- Consumes: `BlockRegistry.ArtTextureNames`、`ModLoader.ArtTexturePaths`、`TextureAtlasLayout.BuildRgba` / `ScaleArtCellsForGain`。
- Produces: `ArtTileLoader.Load(IReadOnlyList<string> names, IReadOnlyDictionary<string,string> paths)` → `IReadOnlyList<ArtTile>`（`names` の順。`Image.LoadFromFile` → `Convert(Image.Format.Rgba8)` → 16x16 を検査し `GetData()` を使う。読めない・サイズ違い（R4、Decisions i）は `GD.PushWarning` して `(232,232,232,255)` の升）。`AtlasTextureBuilder.Build(IReadOnlyList<ArtTile> arts)`（`BuildRgba` → `ScaleArtCellsForGain(…, arts.Count)` → `Image.Format.Rgba8` → `GenerateMipmaps`）。引数なしの `Build()` は `Build(Array.Empty<ArtTile>())` に委譲して残す。`BlockMaterialFactory` は変えない（`VertexColorUseAsAlbedo`・`AlbedoColor = Gain` のまま）。`Main._Ready` は `ModLoader` を変数に取り、`LoadMods` の直後に `ChunkNode.Configure(BlockMaterialFactory.Create(AtlasTextureBuilder.Build(ArtTileLoader.Load(_registry.ArtTextureNames, loader.ArtTexturePaths))))` を呼ぶ。`ChunkNode.Configure` は静的な `_material` をセットし、`Rebuild` の `??=` は残す（`Configure` が無い経路の保険）。

- [ ] **Step 1: 実装**: 上記のとおり（Core のテストは増えない。Godot の型は Core に入れない）。
- [ ] **Step 2: ビルド**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 成功（警告 0 を確認。出力の件数を書く）。
- [ ] **Step 3: Core**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → **1320 件** PASS（変化なし）。
- [ ] **Step 4: ヘッドレスのスモーク**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラー・警告なしで終了（出力をそのまま台帳に貼る）。これは起動の確認で、絵が貼られるかは確かめない。
- [ ] **Step 5: コミット**: `git add src/Godot && git commit -m "feat(godot): RGBA atlas with art tiles loaded from mod PNGs"`（帰属表示 2 行）→ push

### Task 8: visual-check の台本（見た目の記録）

モデル: `sonnet`（画像を開いて評価する判断）

**Files:**
- Create: `tests/visual/fixtures/mods/arttest/blocks/tile.json`（`{"id":"arttest:tile","opaque":true,"color":[200,100,50],"texture":"art:arttest"}`）、`tests/visual/fixtures/mods/arttest/textures/arttest.png`（16x16、左半分 `(255,0,0)`・右半分 `(0,0,255)`、不透明。作り方は `python3`（`zlib`・`struct`）の一回限りのスクリプトをスクラッチに置いて実行し、スクリプトはコミットしない）、`tests/visual/scenarios/visual-art-texture.json`
- Modify: `tools/visual-check/run.sh`（`MODS_ONLY_BASE` を作った直後に、`tests/visual/fixtures/mods` があればその中身を `$MODS_ONLY_BASE/` へコピーする 1 行を足す）

**Interfaces:** 台本は `visual-texture.json` と同じ形式。`arttest:tile` 2 個と `base:stone` 2 個を並べ、`block_at` と `region_variation`（`min_stddev` は実測を見てから決める）の既存の検査だけを使う。新しい検査の種類は足さない。

- [ ] **Step 0: 基準の画像**: 段階 3 の最初のコミットの 1 つ前（この計画のコミット）で、`git worktree add` した別フォルダ（スクラッチ）から `tools/visual-check/run.sh tests/visual/scenarios/visual-texture.json <出力先A>` と `visual-ao-corner.json` を実行して画像を保存する（既存の見た目の基準）。
- [ ] **Step 1: 既存の台本**: 現在の HEAD で同じ 2 本を `<出力先B>` に実行。終了コード 0 と、A・B の保存画像を開いて見比べた結果（違いがあれば内容）を台帳に書く。**画像を開いて見るまで「変わらない」と書かない**。ミップマップ・灰色化（R3）の影響の有無がここで分かる。
- [ ] **Step 2: 新しい台本**: `tools/visual-check/run.sh tests/visual/scenarios/visual-art-texture.json <出力先C>` → 終了コード（0 を期待）。保存画像を開き、(a) art ブロックが赤と青の 2 色に見えるか、(b) オレンジの `color` が掛かっていないか、(c) AO の暗さが付いているか、(d) 縁のにじみ、を見たとおりに書く。見えなかった項目は書かず **NOT RUN**。
- [ ] **Step 3: 不具合の扱い**: 見つけた不具合は CLAUDE.md §7 に従う。再現する台本を足して直す。判断が要るものは GitHub の Issue にする。Decisions f（半透明の画素が黒で出る）は **Issue にして**番号を台帳と最終報告に書く（`gh issue create`）。
- [ ] **Step 4: コミット**: `git status` で Godot の `.import` などの生成物が混ざっていないことを確かめてから、`git add tests/visual tools/visual-check && git commit -m "test(visual): add an art texture scenario"`（帰属表示 2 行）→ push

### Task 9: 最終確認

モデル: `haiku`

- [ ] **Step 1:** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS、**1320 件**（実際の出力の件数を書く）。
- [ ] **Step 2:** `bash tools/license-check/check.sh; echo $?` → `0`。
- [ ] **Step 3:** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 成功。`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → エラーなし。`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- mods; echo $?` → `0`。
- [ ] **Step 4:** `git diff --stat <この計画のコミット>..HEAD` に、`src/Core`、`src/Godot/Visual`、`src/Godot/ChunkNode.cs`、`src/Godot/Main.cs`、`tests/`、`tools/visual-check/run.sh` 以外が無いこと。`git status` がきれいで、`git rev-parse HEAD` と `git rev-parse origin/main` が同じこと。
- [ ] **Step 5:** 台帳に Decisions a〜i を `Ruling:` の形で、各タスクのコミット範囲とテスト件数、Issue の番号を書く。最終報告は台帳の判断をすべて含める。

## NOT RUN

- 描いた絵がエンジン上でどう見えるか（色味、AO との重なり、縁のにじみ、`NearestWithMipmaps` での遠景、Gain の割り戻しの効き）。Task 8 で画像を開いて記録した項目だけが確認済みで、記録の無い項目は **未実施**。
- `Image.LoadFromFile` による実際の PNG の読み込み（Task 7 のスモークは起動の確認のみ。Task 8 の台本が通れば読み込みも通ったことが分かるが、その結果が出るまでは未実施）。
- 16x16 でない PNG、壊れた PNG の読み込み時の挙動（R4）。
- 半透明・透明の画素の描画（Decisions f。Issue にする）。
- 絵を保存した直後の再起動なしの反映（段階 4 以降）。エディタ画面、入力、`res://` への保存は本段階の範囲外。
