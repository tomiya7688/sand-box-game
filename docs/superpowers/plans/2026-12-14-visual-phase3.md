# Visual Phase 3 (atlas・手続き模様・縁の暗さ) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 不透明ブロックと形のあるブロックの面に、Core が手続き生成した 16x16 の模様（縁の暗さ込み）を atlas と UV で貼り、ブロック定義の任意項目 `texture` で模様を選べるようにする。台本 A3（`visual-texture`）を足す。

**Architecture:** 模様は Core の `ProceduralTile`（整数ハッシュで決定的な 256 バイト）、atlas の升目と UV は `TextureAtlasLayout`（4x4 升・64x64 画素のバイト列も作る）。`MeshData.Uvs`（`Vec2`）を `ChunkMesher` が全頂点に出す。Godot 側は Core のバイト列を `ImageTexture` にして `StandardMaterial3D` に貼るだけで、`MeshConverter` が UV を渡す。ブロックのシェーダは書かない。

**Tech Stack:** C# (.NET 8)、xUnit、Godot 4.3 (.NET)、Compatibility、Xvfb + llvmpipe

**Spec:** `docs/superpowers/specs/2026-12-13-visual-design.md`（4.0、4.c「模様」「UV と atlas」、5.1、5.2 の `region_variation`、6、7.2 R3・R7・R9、8 の段階 3）

**Baseline:** Core テストは現在 **633 passed**（段階 2 完了時点）。

| Task | 内容 | model | 期待する合計（633 + 追加） |
|---|---|---|---|
| 1 | `ProceduralTile`: 整数ハッシュと 5 パターンの 16x16 模様、縁の暗さ（Core） | haiku | 633 + 30 = **663** |
| 2 | `TextureAtlasLayout` と `Vec2`: 升目・UV・64x64 のバイト列（Core） | haiku | 663 + 31 = **694** |
| 3 | ブロック定義の `texture`、`MeshData.Uvs`、`ChunkMesher` の UV 出力 | sonnet | 694 + 19 = **713** |
| 4 | Godot 側: atlas の `ImageTexture`、材質、`MeshConverter` の UV（ビルドのみ） | sonnet | 713 + 0 = **713** |
| 5 | `region_variation` の期待値と台本 `visual-texture.json` | sonnet | 713 + 17 = **730** |

## Global Constraints

- `src/Core` は Godot を参照しない（名前空間 `SandBox.Core`、テストは `tests/Core.Tests`、名前空間 `Core.Tests`）。識別子は英語、コメントは日本語。Godot 側は `src/Godot`（名前空間 `SandBox.GodotLayer`）に置き、ビルドだけで検証する。
- コマンド: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`、ビルド `... dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。各タスクの終わりに全件を実行し、件数が上の表の期待値と一致すること。Theory の行は 1 件ずつ数える。
- 仕様 4.c の値（変えない）:
  - 16x16 の輝度乗数マップ。外部の画像ファイルは使わない。乱数は `System.Random` を使わず整数ハッシュ（実行間・OS 間で同じ結果）。
  - パターン: `speckle`（既定、省略時）・`grain`・`blocks`・`leafy`・`flat`。
  - 縁の暗さ: タイルの外周 1 画素に **0.90** を掛けて焼き込む（全パターン、`flat` も）。
  - atlas: **4x4 升**のタイル（**64x64 画素**）、1 つの `ImageTexture`、`TextureFilter = NearestWithMipmaps`、リピートなし。UV はセルの端から**半画素内側**へ寄せる。
  - ブロックの色は頂点色（AO 込み）、模様は atlas の乗数。`VertexColorUseAsAlbedo = true`、`AlbedoTexture = atlas`。面の明暗は実ライトで出し、頂点色にも模様にも焼かない。
  - `ChunkMesher` は各面の 4 頂点に (0,0)(0,1)(1,1)(1,0) の順で UV を渡す。
- 新しいアート素材ファイルは足さない。`mods/base/` のブロック JSON は変えない（`texture` を省略した既存ブロックはすべて `speckle`）。
- コミット末尾に実装した model の `Co-Authored-By: Claude <Model> 5.5 <noreply@anthropic.com>` と controller 指定の `Claude-Session:` 行。コミットのたびに `git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`（CLAUDE.md §4、force しない）。PR は作らない。
- 新しいファイルを足したら `tools/license-check/check.sh` が通ること（`src/` `tests/` は [ENGINE]）。
- NOT RUN の規則: Godot の起動・描画・撮影は実行していない結果として「未実施（NOT RUN）」と書く。撮影（A3 の実行と PNG の確認）は段階 3 の最終レビューで controller が行い、この計画のタスクには含めない。見た目の判断は PNG を開いてから（CLAUDE.md §8）。
- 台帳は `.superpowers/sdd/visual-phase3/progress.md`（git 管理外）。各タスクは 実装 → タスクレビュー。`model` は必ず指定、修正ラウンドは 1 段上。
- 範囲外（足さない）: 水・影・Glow、形のあるブロックの AO、`AnimatedBlockNode`（動くブロックは単色のまま）、`mods/base` の `texture` 指定、シェーダ。

## Review Focus

1. mod が `texture` を省略・null にした、または未知の名前（`"marble"`）を書いた: クラッシュせず `speckle` で描かれ、未知の名前は警告になること（Task 3）。
2. 形のあるブロック（柵・階段・ドア）: `Uvs` が `Vertices` と同じ数で出ること。ずれると Godot の `AddSurfaceFromArrays` が失敗する（Task 3、4 のガード）。
3. セルの境界: UV が自分のセルの外に出ない（隣の模様が混ざらない）こと。ミップマップでの混ざりは未確認（Task 2。実機は NOT RUN）。
4. 決定性: `ProceduralTile` のハッシュが固定値で一致し、同じ入力は同じバイト列であること（Task 1。OS 間の一致の根拠）。
5. 全体の明るさのずれ: 模様の乗数で画面が暗くなる／色が変わると、既存の台本（`image_mean_color`、輝度比）が退行しうる。補正（`Gain`）の効き方は NOT RUN で、最終レビューの撮影で再較正する（Task 4、5）。

## Task 1: ProceduralTile（Core）— 実装: haiku

**Files:** Create `src/Core/Rendering/Visual/ProceduralTile.cs`, `tests/Core.Tests/ProceduralTileTests.cs`

**Interfaces — Produces:**
```csharp
namespace SandBox.Core;
public static class ProceduralTile {
    public const int Size = 16;
    public const double Gain = 1.10;                       // byte 255 = 乗数 Gain
    public const double EdgeFactor = 0.90;                 // 外周 1 画素
    public static readonly string[] Patterns = { "speckle", "grain", "blocks", "leafy", "flat" }; // 順番 = atlas のセル番号
    public static uint Hash(int seed, int x, int y);       // unchecked の uint 演算
    public static byte[] Generate(string pattern, int seed); // Size*Size バイト、行優先 (y*16+x)。未知のパターンは ArgumentException
    public static double Decode(byte b);                   // b / 255.0 * Gain
}
```
- `Hash`: `h = (uint)seed*0x9E3779B1u ^ (uint)x*0x85EBCA6Bu ^ (uint)y*0xC2B2AE35u` のあと `h ^= h>>16; h *= 0x85EBCA6B; h ^= h>>13; h *= 0xC2B2AE35; h ^= h>>16`。`Signed(h) = h / 4294967295.0 * 2 - 1`（private、-1..1）。
- 乗数 m（各画素）: `speckle` = `1 + 0.06·S(seed,x,y)`。`grain` = `1 + 0.08·S(seed,-1,y) + 0.03·S(seed,x,y)`。`blocks` = `(目地 ? 0.82 : 1.0) · (1 + 0.06·S(seed,x,y))`、目地 = `y % 4 == 3 || x % 8 == ((y / 4) % 2 == 0 ? 0 : 4)`（レンガ状にずらす。仕様は「4 画素ごと」のみなので決定事項に記録）。`leafy` = `1 + 0.10·S(seed, x/2, y/2)`。`flat` = 1.0。外周（x または y が 0 か 15）は m × `EdgeFactor`。最後に 0..Gain に挟み、byte = `Math.Round(m / Gain * 255, MidpointRounding.AwayFromZero)`。

- [ ] 1. テスト（30 件）:
  - `Hash` の固定値 Theory 3 行: (1,2,3)→1488748137、(0,0,0)→0、(7,15,15)→1962960570 = 3。
  - 全パターンで長さ 256（Theory 5 行）= 5。同じ (pattern, seed) で同じバイト列（Theory 5 行）= 5。
  - `speckle` で seed 1 と 2 が異なる = 1。5 パターンの出力（seed 1）がすべて互いに異なる = 1。
  - `flat` の内側 (1..14) はすべて 232（1.0/1.1×255 = 231.8）= 1。
  - 外周 60 画素の平均が内側の平均より小さい（Theory 5 行）= 5。
  - すべての画素の `Decode` が 0.65 以上 1.10 以下（Theory 5 行）= 5。
  - 未知のパターン（`"marble"`）で `ArgumentException` = 1。
  - `blocks`: 内側の目地画素の平均が、内側の非目地画素の平均より `Decode` で 0.10 以上小さい = 1。
  - `Decode(232)` が 1.0 に 0.005 以内 = 1。
  - `leafy`: 内側の 2x2 ブロック (2,2)(3,2)(2,3)(3,3) が同じバイト = 1。
- [ ] 2. 実行して失敗（コンパイルエラー）を確かめる。
- [ ] 3. 実装。
- [ ] 4. `dotnet test` — 期待: **Passed 663**（633 + 30）、失敗 0。
- [ ] 5. コミット: `feat(core): 手続き模様 ProceduralTile を足す`。push 2 本。

## Task 2: TextureAtlasLayout と Vec2（Core）— 実装: haiku

**Files:** Create `src/Core/Rendering/Vec2.cs`, `src/Core/Rendering/Visual/TextureAtlasLayout.cs`, `tests/Core.Tests/TextureAtlasLayoutTests.cs`

**Interfaces — Produces:**
```csharp
namespace SandBox.Core;
public readonly record struct Vec2(float X, float Y);          // UV（X=U, Y=V、V は画像の上から下）
public static class TextureAtlasLayout {
    public const int Columns = 4, Rows = 4, TileSize = 16, AtlasSize = 64;
    public const string DefaultPattern = "speckle";
    public const int AtlasSeed = 1;                             // atlas の全タイルを作る seed（固定）
    public static bool IsKnown(string? pattern);                // Patterns に含まれる（大文字小文字を区別、null は false）
    public static int CellIndex(string pattern);                // ProceduralTile.Patterns の添字。未知は ArgumentException
    public static Vec2 CellUv(string pattern, float u, float v);// u, v は 0..1 の外で ArgumentOutOfRangeException
    public static byte[] BuildPixels();                         // AtlasSize*AtlasSize バイト（1 画素 1 バイト、行優先）
}
```
**Consumes:** `ProceduralTile.Patterns / Generate / Size`。

- `CellUv`: セルは `col = index % 4`, `row = index / 4`。`U = (col·16 + 0.5 + u·15) / 64`、`V = (row·16 + 0.5 + v·15) / 64`（セルの端から半画素内側）。
- `BuildPixels`: パターン i のタイルを `Generate(Patterns[i], AtlasSeed)` で作ってセル i へ置く。使わないセルは 232（乗数 1.0）で埋める。

- [ ] 1. テスト（31 件）:
  - `CellUv` Theory 5 行: (speckle,0,0)→(0.0078125, 0.0078125)、(speckle,1,1)→(0.2421875, 0.2421875)、(grain,0,0)→(0.2578125, 0.0078125)、(flat,0,0)→(0.0078125, 0.2578125)、(flat,1,1)→(0.2421875, 0.4921875) = 5。
  - `CellUv` の範囲外 Theory 2 行（u=-0.1、v=1.1）で例外 = 2。未知のパターンで `CellIndex` と `CellUv` がそれぞれ `ArgumentException` = 2。
  - `CellIndex` Theory 5 行（speckle 0、grain 1、blocks 2、leafy 3、flat 4）= 5。`IsKnown` Theory 5 行（speckle・flat は true、""・"Speckle"・null は false）= 5。
  - 5 パターンそれぞれ、(u,v) が (0,0)(1,1) のとき UV×64 がそのセルの矩形（col·16 以上 col·16+16 以下）に収まる（Theory 5 行）= 5。
  - `BuildPixels` の長さ 4096 = 1。各セルが `Generate(pattern, AtlasSeed)` と一致（Theory 5 行）= 5。使わないセル（col 3, row 3）がすべて 232 = 1。
- [ ] 2. 失敗を確かめる。3. 実装。
- [ ] 4. `dotnet test` — 期待: **Passed 694**（663 + 31）。
- [ ] 5. コミット: `feat(core): atlas の升目・UV・画素列を足す`。push 2 本。

## Task 3: `texture` 項目、MeshData.Uvs、ChunkMesher の UV — 実装: sonnet

**Files:** Modify `src/Core/Blocks/BlockDefinition.cs`, `src/Core/Mods/BlockJson.cs`, `src/Core/Mods/ModLoader.cs`, `src/Core/Rendering/MeshData.cs`, `src/Core/Rendering/ChunkMesher.cs`; Create `tests/Core.Tests/BlockTextureJsonTests.cs`, `tests/Core.Tests/ChunkMesherUvTests.cs`

**Interfaces — Produces:**
```csharp
public record BlockDefinition(string Name, bool IsOpaque, Color32 Color, string? Behavior = null, BlockShape? Shape = null, string? Texture = null);
// MeshData: public List<Vec2> Uvs { get; } = new();   // 常に Vertices と同じ数
```
**Consumes:** `TextureAtlasLayout.IsKnown / CellUv / DefaultPattern`。

- `BlockJson`: 許可キーに `texture` を足す。文字列でなければ（null は省略と同じ）`error` に「texture が文字列ではありません」を入れて null を返す。名前の存在確認はここでしない（`behavior` と同じく `ModLoader` で行う）。
- `ModLoader.LoadBlocks`: `def.Texture` が `TextureAtlasLayout.IsKnown` でなければ `_report.Warn($"{file}: texture が未知のパターンです: {name}")` を出し、`def with { Texture = null }` で登録する（`behavior` の扱いに合わせる）。
- `ChunkMesher`: パターン = `def.Texture ?? DefaultPattern`。通常の面は 4 頂点に (0,0)(0,1)(1,1)(1,0) の順で `CellUv(pattern, u, v)` を `Uvs` へ足す。`EmitBox` にも `pattern` を引数で渡し、同じ 4 つの UV を箱の各面へ出す（部分箱でも 0..1 を面全体に引き伸ばす。決定事項）。AO の対角線の入れ替えはインデックスだけなので UV に影響しない。

- [ ] 1. テスト（19 件）。`BlockTextureJsonTests`（8 件）:
  - `texture` を省略すると `Texture` が null = 1。`"texture":"grain"` で "grain" = 1。`"texture":null` は省略と同じ（null）= 1。
  - `"texture"` が 5・true・[] のとき def が null で error に "texture" を含む（Theory 3 行）= 3。
  - `ModLoader`（一時フォルダに mod を書く。`ModLoaderTests` と同じ作り方）: 未知の `"marble"` は警告 1 件（"texture" を含む）で、登録されたブロックの `Texture` が null = 1。`"blocks"` は警告なしで "blocks" のまま = 1。
  - `ChunkMesherUvTests`（11 件、(5,5,5) 付近、`ChunkMesherAoTests` の `Setup` に倣う）:
    1. 隣り合う 2 ブロック（共有面が省かれる）で `Uvs.Count == Vertices.Count` = 1。
    2. 単一ブロック（テクスチャ省略）の 6 面すべてで、各面の 4 頂点の UV が `CellUv("speckle",0,0)`, `(0,1)`, `(1,1)`, `(1,0)` の順 = 1。
    3. `Texture = "flat"` のブロックの頂点 0 の UV が `CellUv("flat",0,0)` = 1。
    4. 同じチャンクの `grain` ブロックと省略ブロックで、それぞれ自分のセルの UV を持つ = 1。
    5. 形のあるブロック（`Texture = "grain"` のフェンス）で `Uvs.Count == Vertices.Count` かつ頂点 0 が `CellUv("grain",0,0)` = 1。
    6. AO で対角線が反転する面（`ChunkMesherAoTests` の角だけの配置）でも、その面の UV が上記の 4 つの順のまま = 1。
    7. 5 パターンそれぞれのブロックで、全 UV が 0..1 に収まり、セルの矩形に収まる（Theory 5 行）= 5。
- [ ] 2. 実行して失敗を確かめる（既存 694 は通ったまま）。
- [ ] 3. 実装（上の「Interfaces」と箇条書きのとおり）。
- [ ] 4. `dotnet test` — 期待: **Passed 713**（694 + 19）。`ChunkMesherTests`・`ChunkMesherShapeTests`・`ChunkMesherAoTests`・`ModLoaderRealDataTests` が無修正で通ること。`dotnet build SandBoxGame.csproj` が警告 0・エラー 0。
- [ ] 5. コミット: `feat(core): ブロックの texture 項目と頂点の UV を足す`。push 2 本。

## Task 4: Godot 側の atlas・材質・UV（ビルドのみ）— 実装: sonnet

**Files:** Create `src/Godot/Visual/AtlasTextureBuilder.cs`, `src/Godot/Visual/BlockMaterialFactory.cs`; Modify `src/Godot/MeshConverter.cs`, `src/Godot/ChunkNode.cs`

Core を Godot に出さない保ち方: Core が作るのは `byte[]`（`TextureAtlasLayout.BuildPixels`）と `Vec2` だけ。`Image`・`ImageTexture`・`StandardMaterial3D` はこの Task の 4 ファイルにしか現れない。

**Interfaces — Produces:**
```csharp
namespace SandBox.GodotLayer;
public static class AtlasTextureBuilder { public static ImageTexture Build(); }
public static class BlockMaterialFactory { public static StandardMaterial3D Create(Texture2D atlas); }
```
**Consumes:** `TextureAtlasLayout.BuildPixels / AtlasSize`、`ProceduralTile.Gain`、`MeshData.Uvs`。

- [ ] 1. `AtlasTextureBuilder.Build`: 1 画素 1 バイトを R=G=B に広げた RGB8 の `Image`（64x64）を `Image.CreateFromData` で作り、`GenerateMipmaps()` してから `ImageTexture.CreateFromImage`。（`L8` ではなく RGB8 にする。Compatibility での `L8` の見え方が未確認なため。）
- [ ] 2. `BlockMaterialFactory.Create`: `VertexColorUseAsAlbedo = true`、`AlbedoTexture = atlas`、`AlbedoColor = new Color(g, g, g)`（`g = (float)ProceduralTile.Gain`。乗数 1.10 を byte 255 に収めた分を戻す。決定事項）、`TextureFilter = BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps`、`TextureRepeat = false`。
- [ ] 3. `MeshConverter.ToArrayMesh`: `data.Uvs.Count == data.Vertices.Count` のときだけ `Vector2[]` を作って `arrays[(int)Mesh.ArrayType.TexUV]` へ入れる（Core の UV の V は画像の上から下で、Godot と同じ向き。反転しない）。数が違うときは UV なしで進む（落とさない）。
- [ ] 4. `ChunkNode`: `_material ??= BlockMaterialFactory.Create(AtlasTextureBuilder.Build());`（全チャンクで共有、今の `StandardMaterial3D` 直書きを置き換える）。
- [ ] 5. `dotnet build SandBoxGame.csproj` — 期待: 警告 0・エラー 0。`dotnet test tests/Core.Tests` — 期待: **Passed 713**（変化なし）。`tools/license-check/check.sh` が通る。Godot の起動、`AlbedoColor` の 1.10、sRGB の見え方、ミップマップのにじみ、模様の見た目は **未実施（NOT RUN）**。
- [ ] 6. コミット: `feat(godot): atlas のテクスチャと材質、UV の受け渡しを足す`。push 2 本。

## Task 5: region_variation の期待値と台本 visual-texture — 実装: sonnet

**Files:** Modify `src/Core/Rendering/Visual/ImageMetrics.cs`, `src/Core/Verification/Scenario.cs`, `src/Core/Verification/ScenarioJson.cs`, `src/Core/Verification/ExpectationEvaluator.cs`, `tests/Core.Tests/ImageMetricsTests.cs`, `tests/Core.Tests/ExpectationEvaluatorTests.cs`, `tests/Core.Tests/ScenarioJsonTests.cs`; Create `tests/visual/scenarios/visual-texture.json`

**Interfaces — Produces:**
```csharp
public static double ImageMetrics.LuminanceStdDev(PixelBuffer img, PixelRect r);     // 画素ごとの輝度の母標準偏差（0〜255）。矩形が外・空なら ArgumentOutOfRangeException
public sealed record RegionVariationExpect(WorldPoint At, int Half, double MinStdDev) : Expectation;
```
JSON: `{ "region_variation": { "at": [x,y,z], "half": 4, "min_stddev": 1.0 } }`。`half` は省略可（既定 4、9x9 の窓）で 0〜32 の整数、`at` と `min_stddev` は必須、未知のキーはエラー。`IsImageExpectation` に含め、`EvaluateImage` は `ProjectToScreen(At)` の画素の `WindowAround(img, x, y, Half)` で `LuminanceStdDev ≥ MinStdDev` を見る。投影できないときは `Passed=false`・`Actual` に「投影」を含む理由（他の点の検査と同じ）。種別名は `region_variation`。

台本 `visual-texture.json`（`visual-light.json` と同じ形式）: プレイヤー (10.5, 11.5, 6.5)、yaw 0、pitch −60、石を (10,9,4) と (11,9,4)（上面 y=10.0）。snap `01-texture`（`within_seconds` 5）に `block_at`（(10,9,4) が `base:stone`）、`region_variation`（`at` (10.5,10.0,4.5)、`half` 4、`min_stddev` 1.0）、`point_luminance_ratio`（`a` = 継ぎ目 (11.0,10.0,4.5)、`b` = ブロック中央 (10.5,10.0,4.5)、`max` 0.97）。点としきい値は初期値で、撮影での較正は最終レビュー（NOT RUN）。

- [ ] 1. テスト（17 件）。`ImageMetricsTests`（4 件）: 一様な矩形で 0 = 1。黒と白の 2 画素で 127.5（許容 1e-6）= 1。矩形の外の画素の違いは無視される = 1。矩形が画像の外で例外 = 1。`ExpectationEvaluatorTests`（4 件）: 市松の画像で合格し `Kind == "region_variation"` = 1。一様な画像で不合格 = 1。投影が null で不合格かつ `Actual` に「投影」= 1。`IsImageExpectation(RegionVariationExpect)` が true = 1。`ScenarioJsonTests`（9 件）: `half` 省略で 4 = 1。`half` 指定 = 1。`at` なしでエラー = 1。`min_stddev` なしでエラー = 1。`half` が 0.5・-1・33 でエラー（Theory 3 行）= 3。未知のキーでエラー = 1。`visual-texture.json` が読め、名前・snap 名・`block_at`・`RegionVariationExpect`（`At`・`Half` 4・`MinStdDev` 1.0）・`PointLuminanceRatioExpect`（`A`・`B`・`Max` 0.97・`Min` null）を検査 = 1。既存の `Parse_VisualScenarioFiles` の一覧にも台本を足す（件数は増えない）。
- [ ] 2. 失敗を確かめる。3. 実装。
- [ ] 4. `dotnet test` — 期待: **Passed 730**（713 + 17）。`tools/license-check/check.sh` が通る。台本の撮影は **未実施（NOT RUN）**。
- [ ] 5. コミット: `test(visual): 模様の台本（A3）と region_variation を足す`。push 2 本。

## Decisions to record

- Ruling: 乗数の byte 化は `m / 1.10 × 255`（255 = 1.10）とし、Godot 側の `AlbedoColor` を 1.10 にして戻す — 仕様の乗数範囲 0.80〜1.10 は 1.0 を超え、1.0 上限の texture にそのまま入らない — 外れた場合: `AlbedoColor` が 1 超を受け付けず画面が約 9% 暗くなる。`ProceduralTile.Gain` を 1.0 に変え（上限を 1.0 に挟む）、全体の明るさを台本で再較正する。
- Ruling: byte はそのまま乗数として扱い、sRGB の補正をしない — 仕様は「乗数を byte に量子化」のみ。Godot の albedo テクスチャは sRGB として読まれる見込みで、模様の振れ幅が線形で約 2 倍に見える可能性がある（未確認・NOT RUN） — 外れた場合: 模様が強すぎる。`ProceduralTile` の byte 化 1 か所に sRGB の符号化を足して直す。
- Ruling: `blocks` の目地は `y % 4 == 3` の横目地と、行ごとに 4 ずらした `x % 8` の縦目地（レンガ状） — 仕様は「4 画素ごとに目地（−18%）」とだけ書く — 外れた場合: 格子状が良ければ縦目地を `x % 4 == 3` にする。テストの目地判定だけ直す。
- Ruling: 未知の `texture` はブロックを拒否せず、警告のうえ `speckle` にする — `behavior` の存在確認と同じ扱いで、綴りの間違いでブロック 1 つが消えない — 外れた場合: 厳しくしたければ `BlockJson` でエラーにする。1 か所。
- Ruling: 形のあるブロックの部分箱は UV の 0..1 を面全体に引き伸ばす — 初期段階の簡単さを優先し、箱の寸法に合わせた切り出しは範囲外 — 外れた場合: 細い柵で模様が縦に伸びて見える。箱の寸法から UV を計算する変更を後で足す。
- Ruling: atlas の seed は固定の 1、パターンごとに 1 タイル — 仕様の atlas は「パターンの atlas 位置」に写すだけで、ブロックごとの違いは求めていない — 外れた場合: 同じパターンのブロックが同じ模様に見える。seed を `texture` 名の組へ広げる（atlas の升目の追加が要る）。
- Ruling: `mods/base` のブロックには `texture` を足さない — 見た目の内容は mod の仕事で、足すと既存台本のしきい値が同時に動く — 外れた場合: 草を `leafy` に、柵を `grain` にする JSON の変更だけで済む。
- Ruling: 縁の暗さ（A3）は既存の `point_luminance_ratio`（継ぎ目の点 / 中央の点）で測り、新しい期待値は `region_variation` だけ — 仕様 5.2 の一覧に縁の専用の種類が無い — 外れた場合: 窓が継ぎ目の幅に対して広くて比が 1 に寄る。点を継ぎ目に近づけるか、`point_luminance_ratio` の窓の大きさを調べる。
- Ruling: 台本の点としきい値（`min_stddev` 1.0、`max` 0.97）は初期値で、較正は最終レビューの撮影後 — 撮影はこの計画の外 — 外れた場合: しきい値と点を直すだけ。既存台本（`visual-sky-fog`・`visual-light`・`visual-ao-corner`）も模様で値が動くので同時に較正する。
