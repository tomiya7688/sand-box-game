# 見た目の段階 4（水）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development. Steps use checkbox (`- [ ]`) syntax. 各タスクの「モデル」は CLAUDE.md §2 の階層（haiku / sonnet）。実装 → タスクレビューの順に回し、レビューを省かない。

**Goal:** 半透明で、深いほど濃く、波で動き、岸に泡が出る水を足す。水は新しいブロック種 `base:water`（`liquid: true`）。Core が水メッシュ・波の式・色の式を持ち、Godot は `water.gdshader` で同じ式を実装する。ゴール C1〜C4 を台本で撮って測り、画像を開いて判断する。

**Architecture:** `BlockDefinition.Liquid` を足し、`ChunkMesher` が液体の面を `MeshData.Water`（固体のメッシュとは別）へ出す。水の頂点には深さ `depth01`・岸 `shore01`・波の振幅 `amp01` を持たせる（深度テクスチャは使わない）。`WaterWave`/`WaterParams`/`WaterShading`（Core）が式と定数の唯一の出所で、シェーダは uniform で受ける。`MeshConverter` は 2 サーフェスの `ArrayMesh` を作り、`ChunkNode` が水サーフェスにだけ水の材質を割り当てる。台本の検査は、前の撮影を参照する新しい期待値と、撮影ごとの `water_time`（波の時刻の固定）で拡張する。

**Tech Stack:** C# (.NET 8)、xUnit、Godot 4.3 (.NET、Compatibility)、`.gdshader`、`tools/visual-check/run.sh`（Xvfb + llvmpipe）

**Spec:** `docs/superpowers/specs/2026-12-13-visual-design.md`（§1.2 ゴール C、§4.b パレット、§4.d 水、§4.e 後処理、§5.1/5.2 テスト、§7 R3/R4/R8、§8 段階 4）。前提の段階 1〜3 は実装済み（`VisualPalette`、`FogMath`、`ImageMetrics`、`EnvironmentBuilder`、`AmbientOcclusion`、`ProceduralTile`、`TextureAtlasLayout`、`MeshData.Uvs`、`BlockMaterialFactory`、台本の画素の期待値）。

## Global Constraints

- `src/Core` は Godot を参照しない。識別子は英語、コメントは日本語。各タスクの終わりでコミットする。
- 水のブロック定義: `mods/base/blocks/water.json` = `{ "id": "base:water", "opaque": false, "color": [132, 204, 196], "liquid": true }`。`liquid` は任意キー（既定 false）。`BlockDefinition` の新しい項目 `Liquid` は **末尾の任意引数 `bool Liquid = false`**（既存の約 127 の呼び出しを壊さない）。
- 水メッシュ: 出す面は上面（上が空気、または液体でも「覆うブロック」でもない透過ブロック）と、側面（隣が `Covers` でなく、同じ液体でもない）。水と水の間は出さない。**下面は出さない。** 上面の y は `y + 0.875`。上に水が連なる側面の上端は `y + 1.0`、連ならなければ `y + 0.875`。
- 水の頂点データ（Core は float で持つ。Godot の `Color(R,G,B,A)` へ 0..1 でそのまま渡す）:
  - `Depth01 = d / 8`。`d` はそのブロックから下へ連なる水（同じ液体）ブロックの数（自分を含む）、最大 8。ブロック単位の値。
  - `Shore01 = n / 4`。`n` は頂点を囲む水平 4 ブロック（頂点の y 層）のうち「液体でない不透明（`Covers`）ブロック」の数。
  - `Amp01 = 1 - 0.6 * Shore01`。A = 1。
- 波 `WaterWave.Height(x, z, t, p)` = `Σ_{i=0..2} A_i * sin(dot(k_i, (x, z)) + ω_i * t + φ_i)`。`k_i = normalize(Directions[i]) * (2π / Wavelengths[i])`、`ω_i = (2π / Wavelengths[i]) * Speeds[i]`。
  - `Amplitudes = {0.040, 0.025, 0.012}`、`Directions = {(1.0, 0.3), (-0.6, 1.0), (0.2, -1.0)}`、`Wavelengths = {6.0, 3.1, 1.7}`、`Speeds = {0.8, 1.1, 1.5}`、`Phases = {0.0, 1.7, 4.1}`。`|h| <= 0.077`。
  - `WaterWave.Slope(x, z, t, p)` は解析式で ∂h/∂x、∂h/∂z を返す。法線は `(-hx, 1, -hz)`。
- 水の色: `depthFactor = 1 - exp(-3.0 * depth01)`、`color = lerp(water_shallow, water_deep, depthFactor)`、`alpha = lerp(0.45, 0.88, depthFactor)`。`water_shallow = (132,204,196)`、`water_deep = (30,92,124)`、`foam = (250,246,236)`（`VisualPalette` に足す）。
- 空の反射: `f = pow(1 - dot(N, V), 3)`、水の色を `sky_horizon` へ `f * 0.6` まで混ぜる。SSR なし。`SPECULAR` と `ROUGHNESS = 0.12`。`render_mode blend_mix, depth_draw_never, cull_back;`。
- 泡: `foam = smoothstep(0.35, 1.0, shore01)`、`foam *= 0.6 + 0.4 * sin(波の位相 + 世界座標の高周波ノイズ)`（シェーダ内の整数ハッシュ。外部テクスチャなし）。最終色 `mix(水の色, foam 色, foam * 0.85)`、アルファは `max(alpha, foam)`。
- `time_override`（uniform、負なら `TIME` を使う）で時刻を固定できる。検査のときだけ使う。
- 水の頂点高さは `h * amp01` を足す（すべての水の頂点に同じ式。上面と側面の継ぎ目を割らないため）。
- テスト実行: `export DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH` のうえで `dotnet test tests/Core.Tests`。ビルド: `dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。**最初に基準の件数を 1 回測って台帳に書き**、各タスクは足した件数だけ増えることを確かめる。
- エンジン上の見た目（シェーダ、半透明、波、泡）は撮影するまで **NOT RUN**。実行した結果と、画像を開いて読んだ所見だけを「確認済み」と書く（CLAUDE.md §5、§8）。
- 新しいファイルを足したら `bash tools/license-check/check.sh` が通ること（`src/`・`tests/`・`tools/`・`mods/base/` は [ENGINE] で分類済み）。作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も同じコミットへ進める（`git push origin <ブランチ>:refs/heads/main`、force しない）。

## Rulings（この計画で決めたこと）

- Ruling: 水は `IsOpaque = false` のまま、レイキャスト（`PlayerController.RaycastLook`）には当たらない — 既存の判定を変えず、プレイヤーは水を壊せず水越しに置ける — 外れた場合: 水を狙えるようにするとき、判定に `Liquid` を足す 1 行。
- Ruling: `liquid: true` と `shape`、または `opaque: true` の組み合わせは `BlockJson` が場所つきエラーで拒否する — 水メッシュと形メッシュ・不透明面の二重出力を避ける — 外れた場合: 検査を緩めるだけ。
- Ruling: 水の下面は出さない — 見上げる視点は仕様の対象外（水中は §6 で対象外）で、`cull_back` では上向きの面は下から見えない — 外れた場合: 水中の見た目を作るときに足す。
- Ruling: `shore01` は仕様の式（頂点を囲む水平 4 ブロック中の岸の数 / 4）のまま実装する。直線の岸の頂点は 2/4 = 0.5 で、`smoothstep(0.35, 1.0, 0.5) ≒ 0.14` と泡が弱く出る — 初期案の数値を変えずに C4 を実測で判断するため — 外れた場合: C4 が通らなければ泡の `smoothstep` の下端（0.35）を `WaterShading` の定数で下げる（較正。Task 9 で記録）。
- Ruling: 波と色の定数は Core（`WaterParams`/`WaterShading`/`VisualPalette`）が出所で、波の式は `water_wave.gdshaderinc` に 1 回だけ書き、`water.gdshader` と比較用シェーダの両方が `#include` する — 式の二重実装を 1 箇所にする（R4） — 外れた場合: Compatibility で `#include` が使えなければ、式を両方のシェーダへ複写して比較ハーネスで一致を守る。

## Review Focus

1. 水の面の出し方: 水と水の間、下面なし、上面の高さ、側面の上端、未読込チャンクの隣（空気扱い）。Task 4。
2. `depth01` の数え方（自分を含む・最大 8）と、`shore01` の頂点ごとの数え方（頂点を囲む 4 ブロック）。Task 4。
3. 固体メッシュ・AO・既存テストが変わらない（水は `Covers` でなく AO に影響しない）。Task 1、4。
4. Core の式（`WaterWave`/`WaterShading`）とシェーダ定数が同じ出所から来て、比較ハーネスが通る。Task 2、3、6、7。
5. 期待値の前の撮影の参照、`water_time` の反映、画素を人が読んだ結果。NOT RUN の残し方。Task 5、8、9。

---

### Task 1: `liquid` をブロック定義に足す

モデル: `haiku`（1 項目を足す機械的な変更。値とテストは下に全部ある）

**Files:**
- Modify: `src/Core/Blocks/BlockDefinition.cs`（末尾に `bool Liquid = false`）、`src/Core/Mods/BlockJson.cs`（`Allowed` に `"liquid"`、読み取り、検査）
- Create: `mods/base/blocks/water.json`
- Test: `tests/Core.Tests/BlockLiquidJsonTests.cs`（新規）、`tests/Core.Tests/ModLoaderRealDataTests.cs`（追加）

**Interfaces:** consumes: 既存の `BlockJson.Parse`。produces: `BlockDefinition.Liquid`（bool）。

- [ ] `BlockJson` が `liquid` を真偽値として読む（既定 false）。真偽値でなければ `"liquid が真偽値ではありません"`。`liquid: true` で `shape` があるとき `"liquid と shape は同時に指定できません"`、`opaque: true` のとき `"liquid と opaque: true は同時に指定できません"`。読み取りは既存の `movable` の書き方に合わせる。
- [ ] テスト（`BlockLiquidJsonTests`）: (1) `liquid` 省略で `Liquid == false`。(2) `{"id":"t:w","opaque":false,"color":[1,2,3],"liquid":true}` で `Liquid == true`、`IsOpaque == false`。(3) `"liquid": "yes"` は上の文言のエラー。(4) `liquid:true` + `shape` はエラー。(5) `liquid:true` + `opaque:true` はエラー。エラー文言は既存のテストの検査の仕方（場所つき）に合わせる。
- [ ] `mods/base/blocks/water.json` を作る（上の Global Constraints の内容）。`ModLoaderRealDataTests` に、本体 mod を読んだ登録簿で `base:water` が `Liquid == true`、`IsOpaque == false`、`Color == (132,204,196)` であるテストを足す。
- [ ] `grep -rn "movable" docs mods README* 2>/dev/null` で mod 形式の文書があれば、`liquid` を同じ書式で 1 行足す。
- [ ] `dotnet test tests/Core.Tests` が全件通る。`bash tools/license-check/check.sh`。コミット。

### Task 2: `WaterParams` と `WaterWave`（Core）

モデル: `haiku`（2 ファイル、値は仕様で全部決まっている）

**Files:**
- Create: `src/Core/Rendering/Visual/WaterParams.cs`、`src/Core/Rendering/Visual/WaterWave.cs`
- Test: `tests/Core.Tests/WaterWaveTests.cs`

**Interfaces:** produces: `WaterParams`（`IReadOnlyList<double> Amplitudes, Wavelengths, Speeds, Phases`、`IReadOnlyList<(double X, double Z)> Directions`、`static WaterParams Default`、`double MaxHeight`（= Amplitudes の和 = 0.077））。`WaterWave.Height(double x, double z, double t, WaterParams p) : double`、`WaterWave.Slope(...) : WaveSlope`（`readonly record struct WaveSlope(double Hx, double Hz)`）。`Directions` は呼び出しの中で正規化する。

- [ ] `Default` に Global Constraints の 5 つの配列をそのまま持たせる。配列の長さは 3 で揃うことをコンストラクタで検査（不一致は `ArgumentException`）。
- [ ] テスト:
  - `Height(0, 0, 0, Default)` ≈ `0.014972`（許容 1e-4。内訳: `0.025*sin(1.7) + 0.012*sin(4.1)`）。
  - 値域: x, z を −50〜50 の 7 ずつ刻み、t を 0〜20 の 0.5 刻みで走査し、すべて `|h| <= 0.077 + 1e-9`。`Default.MaxHeight == 0.077`（許容 1e-12）。
  - 周期: `Amplitudes = {0.04, 0, 0}` の `WaterParams` では、`Height(x, z, t + 7.5) == Height(x, z, t)`（許容 1e-9。周期 = 波長 6.0 / 速さ 0.8 = 7.5）。第 2 波 {0,0.025,0} は周期 `3.1/1.1`、第 3 波 {0,0,0.012} は `1.7/1.5` も同様。
  - 勾配: 10 点で `Slope` が中心差分（刻み 1e-4）と許容 1e-6 で一致。
  - 異なる (x, z) で値が異なる（定数でない）こと。
- [ ] `dotnet test` 全件通過、コミット。

### Task 3: `WaterShading` と水のパレット（Core）

モデル: `haiku`

**Files:**
- Modify: `src/Core/Rendering/Visual/VisualPalette.cs`（`WaterShallow`、`WaterDeep`、`Foam` を `Rgb8` で。出典の節をコメントに書く。ほか `WaterRoughness = 0.12f`）
- Create: `src/Core/Rendering/Visual/WaterShading.cs`
- Test: `tests/Core.Tests/WaterShadingTests.cs`、`tests/Core.Tests/VisualPaletteTests.cs`（追加）

**Interfaces:** produces（すべて static）: 定数 `DepthFalloff = 3.0`、`AlphaShallow = 0.45`、`AlphaDeep = 0.88`、`FresnelPower = 3.0`、`FresnelMax = 0.6`、`FoamStart = 0.35`、`FoamEnd = 1.0`、`FoamMix = 0.85`。関数 `DepthFactor(double depth01)`、`Alpha(double depth01)`、`Color(double depth01) : (double R, double G, double B)`（0..255）、`FoamAmount(double shore01)`（smoothstep(FoamStart, FoamEnd, shore01)）。

- [ ] テスト: `DepthFactor(0) == 0`、`DepthFactor(1)` ≈ `0.950213`（許容 1e-6）。`Alpha(0) == 0.45`、`Alpha(1)` ≈ `0.858592`（許容 1e-5）、`Alpha(0.125)` 〜 `Alpha(1)` が 0.125 刻みで単調増加。`Color(0)` = (132,204,196)、各チャンネルが depth01 に対し R・G・B とも単調減少し、`Color(1)` は depthFactor 0.950213 での lerp（R ≈ 36.1、G ≈ 97.6、B ≈ 129.6、許容 0.1）。`FoamAmount(0.35) == 0`、`FoamAmount(1.0) == 1`、`FoamAmount(0.5)` ≈ `0.1418`（許容 1e-3）、単調非減少。
- [ ] `VisualPaletteTests` に 3 色の値を足す（上の RGB）。
- [ ] 全件通過、コミット。

### Task 4: `MeshData.Water` と `ChunkMesher` の水メッシュ

モデル: `sonnet`（面の出し方・頂点ごとの数え方の判断が要る。レビューも `sonnet`）

**Files:**
- Modify: `src/Core/Rendering/MeshData.cs`（`WaterMeshData Water { get; } = new()` を足す。`WaterMeshData` は同ファイルか新規 `WaterMeshData.cs`）、`src/Core/Rendering/ChunkMesher.cs`
- Test: `tests/Core.Tests/ChunkMesherWaterTests.cs`（新規。登録簿・ワールドの作り方は `ChunkMesherAoTests.cs` の `Setup()` に合わせ、水は `new BlockDefinition("t:water", false, new Color32(132,204,196), Liquid: true)`）

**Interfaces:** produces: `WaterMeshData`（`List<Vec3> Vertices`、`List<Vec3> Normals`、`List<WaterVertex> Data`、`List<int> Indices`）、`readonly record struct WaterVertex(float Depth01, float Shore01, float Amp01)`。3 つのリストの頂点数は常に一致。三角形は固体と同じ向き（外側から見て反時計回り）で、`MeshConverter` が既存どおり巻き順を入れ替える。consumes: Task 1 の `Liquid`、既存の `Covers`、`ReadCell`、`Faces`。

- [ ] `Build` の格子ループで、`def.Liquid` のブロックを `Shape` / 不透明の分岐より前に処理する（`hiddenCells`・`animatedBlockIds` に含まれるものは出さない）。固体のメッシュ（`mesh.Vertices` 等）には何も足さない。
- [ ] 面: 上面は上の隣が空気または「液体でなく `Covers` でない」とき。側面は隣が `Covers` でなく、隣が同じ `Liquid` ブロックでもないとき。下面なし。四角形の頂点順は `Faces` と同じで、インデックスは `(0,1,2)(0,2,3)`（AO の分割は水では使わない）。
- [ ] 頂点位置: 上面は y を `y + 0.875`。側面は `Faces` の y=1 の頂点を、上のブロックが同じ液体なら `y + 1.0`、そうでなければ `y + 0.875` にする。
- [ ] `Depth01`: 自分を含めて下へ同じ液体が連なる数 `d`（最大 8）/ 8。`Shore01`: 頂点（面の角）を囲む水平 4 ブロック（頂点の x, z の両側 × 両側、ブロックの y 層）のうち `Covers` かつ非液体の数 / 4。`Amp01 = 1 - 0.6 * Shore01`。頂点は面ごとに別に出す（共有しない）。
- [ ] テスト（各 1 件以上。値は Global Constraints）:
  1. 空気の中の水 1 ブロック: 頂点 20（上面 + 側面 4）。下向き法線なし。上面の全頂点の y が `y + 0.875`。`Water` の 3 リストの個数が一致。固体の `Vertices` は 0。
  2. 水を縦に 2 つ: 間の面が出ない。下のブロックの上面なし。下のブロックの側面の上端は `y + 1.0`、上のブロックの側面の上端は `y + 0.875`。
  3. 水を横に 2 つ: 共有する側面が出ない。
  4. 石の床の上の水柱 3 → 最上段の上面の全頂点 `Depth01 == 3/8`、中段の側面 `2/8`。高さ 10 の水柱の最上段は `1.0`（8 で頭打ち）。
  5. 岸: 水 1 ブロックの西に石、他は空気 → 上面の西側の 2 頂点（x = ブロックの x）の `Shore01 == 0.5`、`Amp01 == 0.7`、東側の 2 頂点は 0・1.0。四方と斜めを石で囲むと全頂点 `0.75`・`Amp01 == 0.55`。
  6. 水の上に石 → その水の上面は出ない。水の隣の石の水側の面は固体として出る（石のメッシュの面数は水があっても同じ）。
  7. チャンク境界（隣が未読込）: 境界側の側面が出る。
  8. AO: 平らな石の床の上に水を置いても、石の上面の頂点色は基本色のまま（水は AO を作らない）。
  9. `liquid` でない半透明ブロックは `Water` に出ない（`Water.Vertices.Count == 0`）。
- [ ] 既存の `ChunkMesher*Tests` を含め全件通過。`git diff --stat` で固体の出力コードの変更が水の分岐の追加だけであることを確かめる。コミット。

### Task 5: 台本の拡張（Core）: `water_time` と新しい期待値

モデル: `haiku`（複数ファイルだが、仕様は下に全部書いてある。レビューは `haiku`）

**Files:**
- Modify: `src/Core/Verification/Scenario.cs`、`ScenarioJson.cs`、`ExpectationEvaluator.cs`、`IImageProbe.cs`、`src/Core/Rendering/Visual/ImageMetrics.cs`（必要なら）
- Test: `tests/Core.Tests/ScenarioJsonTests.cs`、`ExpectationEvaluatorTests.cs`、`ImageMetricsTests.cs`（追加）

**Interfaces:**
- `SnapStep` に末尾の任意引数 `double? WaterTime = null`（JSON の `"water_time"`: 0〜1000 の数、省略可）。
- `IImageProbe` に `PixelBuffer? Previous(string snapName)`（今より前の撮影の画像。無ければ null）。
- 新しい期待値（JSON 名: 型）:
  - `frame_diff_ratio`: `FrameDiffRatioExpect(string Against, double[] Region /*x0,y0,x1,y1 を画面の 0..1 の割合*/, int Tolerance, double? Min, double? Max)`。`Against` は台本の中で**この撮影より前**の `snap` 名（パーサが検査し、無い・後ろならエラー）。`Tolerance` は 0〜255、省略時 3。Region 内の画素のうち、いずれかのチャンネルの差が `Tolerance` を超える割合を比べる。`min`/`max` の少なくとも一方が必要。2 枚の大きさが違う、`Previous` が null なら失敗（理由を `Actual` に書く）。
  - `point_foam_brightness`: `PointFoamBrightnessExpect(WorldPoint Shore, WorldPoint Center, double MinDelta)`。`lum(Shore の 5x5 窓) - lum(Center の 5x5 窓) >= MinDelta`。
  - `point_color_distance`: `PointColorDistanceExpect(WorldPoint A, WorldPoint B, double? Min, double? Max)`。5x5 窓の平均 RGB のユークリッド距離が範囲内。
  - `point_blue_red_delta`: `PointBlueRedDeltaExpect(WorldPoint A, WorldPoint B, double MinDelta)`。`(B−R)(A) - (B−R)(B) >= MinDelta`（5x5 窓の平均）。
- `ExpectationEvaluator.IsImageExpectation` と `ImageKind`/`ImageExpected` に 4 つを足す。投影できない点は既存と同じ理由文で失敗。

- [ ] `ScenarioJson` のパーサの許可キー表に 4 つの名前と `water_time` を足す。パーサは既存の `point_luminance_ratio` の書き方に合わせる（`CheckKeys`、`RequireNumber`、`ParseWorldPoint`）。`frame_diff_ratio` の `against` は、`names`（既出のスナップ名の集合）に入っているときだけ受ける。
- [ ] テスト: 各期待値のパース（正常 1、必須キー欠落 1、範囲外 1）。`against` が未来や存在しない名前で場所つきエラー。`water_time` の読み取りと範囲外。評価: 合成した 2 枚の `PixelBuffer`（全面 (100,100,100) と、右半分だけ (140,100,100)）で `frame_diff_ratio` の Region 全体が 0.5、左半分だけの Region が 0.0（Tolerance 3）。`point_foam_brightness` は明るい点・暗い点の合成画像で ±。`point_color_distance` は同色で 0、(0,0,0) と (30,40,0) で 50。`point_blue_red_delta` は (B−R) が 90 と 60 の合成画像で 30。`Previous` が null の失敗。既存の fake probe（`ExpectationEvaluatorTests` のもの）に `Previous` を足す。
- [ ] 全件通過、コミット。

### Task 6: Godot: 水の 2 サーフェスとシェーダと材質

モデル: `sonnet`（シェーダ・描画の設計。レビューも `sonnet`）

**Files:**
- Create: `src/Godot/Visual/Shaders/water_wave.gdshaderinc`（波の式。`WaterParams` の uniform を使う `float water_height(vec2 xz, float t)` と勾配 `vec2 water_slope(vec2 xz, float t)`）、`src/Godot/Visual/Shaders/water.gdshader`、`src/Godot/Visual/WaterMaterialFactory.cs`
- Modify: `src/Godot/MeshConverter.cs`、`src/Godot/ChunkNode.cs`、`src/Godot/Main.cs`（材質の用意と `ChunkNode.ConfigureWater` の呼び出しだけ）

**Interfaces:** consumes: Task 2〜4 の Core（`WaterParams.Default`、`WaterShading` の定数、`VisualPalette` の水色、`MeshData.Water`）。produces: `MeshConverter.ToChunkMesh(MeshData) : ChunkMeshSurfaces`（`record ChunkMeshSurfaces(ArrayMesh Mesh, int SolidSurface, int WaterSurface)`、無いサーフェスは -1）。既存の `ToArrayMesh`（固体だけ）は残す。`WaterMaterialFactory.Create() : ShaderMaterial`、`static void SetTimeOverride(float seconds)`（負で `TIME` に戻す）。`ChunkNode.ConfigureWater(ShaderMaterial)`。

- [ ] `MeshConverter.ToChunkMesh`: 固体の頂点があれば先に固体のサーフェスを、水の頂点があれば次に水のサーフェスを `AddSurfaceFromArrays` で足す。水のサーフェスは頂点・法線・`Color(Depth01, Shore01, Amp01, 1)`・インデックス。巻き順の入れ替え (0,2,1) は固体と同じ。UV なし。
- [ ] `ChunkNode.Rebuild`: `ToChunkMesh` の結果を `Mesh` に入れ、固体サーフェスに `SetSurfaceOverrideMaterial(固体, 共有の固体材質)`（従来の `MaterialOverride` はやめ、サーフェスごとに割り当てる）、水サーフェスに水材質を割り当てる。
- [ ] `water_wave.gdshaderinc`: uniform `vec3 wave_amp, wave_wavelength, wave_speed, wave_phase; vec2 wave_dir0, wave_dir1, wave_dir2;` を宣言し、Global Constraints の式（`k = normalize(dir) * 2π/λ`、`ω = 2π/λ * 速さ`）を実装。`WaterMaterialFactory` が `WaterParams.Default` の値を `SetShaderParameter` で渡す（定数を GDScript/シェーダ側に複写しない）。
- [ ] `water.gdshader`（spatial、`render_mode blend_mix, depth_draw_never, cull_back;`）: `#include "water_wave.gdshaderinc"`。`vertex()` は世界座標の x, z を `MODEL_MATRIX` から出し、`VERTEX.y += water_height(xz, t) * COLOR.b`（`COLOR.b` = `amp01`）。`t = time_override >= 0.0 ? time_override : TIME`。`fragment()`: `depth01 = COLOR.r`、`shore01 = COLOR.g`。色・アルファ・フレネル・泡は Global Constraints の式。定数（`depth_falloff`、アルファ、フレネル、泡の smoothstep の端、泡の混合）は uniform にして、`WaterMaterialFactory` が `WaterShading` の定数から渡す。法線は上向きの面だけ `normalize(vec3(-hx, 1, -hz))`（`hx, hz` は `water_slope * amp01`）を視点空間へ回す。`SPECULAR = 0.5; ROUGHNESS = 0.12;`。泡の揺れの高周波ノイズは `uint` の整数ハッシュ（テクスチャなし）。色の uniform は `source_color` ヒントを付ける。
- [ ] `Main._Ready`（既存の `ChunkNode.Configure` の近く）で `ChunkNode.ConfigureWater(WaterMaterialFactory.Create())`。`scenes/Main.tscn` は触らない。
- [ ] `dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。`dotnet test tests/Core.Tests` 全件通過。Godot の起動確認: `/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300`（シェーダのコンパイルエラーは headless では出ない場合があるので、**見た目とシェーダの動作は Task 9 の撮影まで NOT RUN と書く**）。コミット。

### Task 7: 波の式の比較ハーネス（R4）

モデル: `sonnet`（レンダリングの読み戻しの設計）

**Files:**
- Create: `src/Godot/Visual/Shaders/water_parity.gdshader`（canvas_item。`#include "water_wave.gdshaderinc"`）、`src/Godot/Visual/WaterParityCheck.cs`、`tools/visual-check/water-parity.sh`
- Modify: `src/Godot/Main.cs`（引数 `--water-parity` のときだけ `WaterParityCheck` を走らせて終了する分岐。通常起動と `--visual-check` は変えない）

**Interfaces:** consumes: Task 6 の `water_wave.gdshaderinc`、`WaterMaterialFactory` の uniform 設定、Core の `WaterWave.Height`。produces: 終了コード 0（一致）/ 1（不一致）と、`<出力先>/water-parity.json`（各点の C# の値、シェーダの値、差）。

- [ ] 比較用の小さな `SubViewport`（16x1、`ColorRect` に `water_parity.gdshader`）を描く。シェーダは画素ごとに `(x, z)` を `FRAGCOORD` から決め（例: `x = FRAGCOORD.x * 1.37 - 9.0`、`z = FRAGCOORD.x * 0.61 + 2.0`）、`t` は uniform。`h` を `(h + 0.077) / 0.154` に正規化して 16 ビットに分け、R に上位 8 ビット、G に下位 8 ビットで出す（`COLOR`）。C# は読み戻した画素から `h` を復元し、同じ `(x, z, t)` の `WaterWave.Height` と比べる。`t` は 0.0、1.3、7.9 の 3 通り。許容は 5e-4。
- [ ] `water-parity.sh` は `run.sh` と同じ仕組み（Xvfb、`gl_compatibility`、`XDG_DATA_HOME` を一時フォルダにして普段のワールドを触らない、`SANDBOX_MODS_DIR` は不要）で Godot を `-- --water-parity --out <dir>` で起動し、終了コードを返す。
- [ ] 実行: `tools/visual-check/water-parity.sh`。結果（一致・不一致、最大の差）を台帳に書く。実行できなければ **NOT RUN** と理由を書く。不一致なら原因を直す（シェーダの式、定数の渡し方）。コミット。

### Task 8: ハーネスの配線（`water_time`、前の撮影の参照）

モデル: `sonnet`（既存のハーネスの非同期の流れを読んで入れる）

**Files:** Modify: `src/Godot/VisualCheckHarness.cs`

**Interfaces:** consumes: Task 5 の `SnapStep.WaterTime`、`IImageProbe.Previous`、Task 6 の `WaterMaterialFactory.SetTimeOverride`。

- [ ] 撮影を始めるとき（`Run` が `SnapStep` を取り出す箇所）、`snap.WaterTime` があれば `SetTimeOverride(値)`、無ければ前の値のまま。時刻を変えたあと、**少なくとも 2 フレーム描画してから** `GetImage()` する（`SaveSnapAsync` の待ちを確かめ、足りなければ足す）。
- [ ] 撮影した画像（`PixelBuffer`）を、スナップ名をキーにして `_pastShots`（`Dictionary<string, PixelBuffer>`）に保存し、`ScreenProbe` の `Previous(name)` がそれを返す。画像の保存と画素の期待値の評価の順序（保存後に評価）は変えない。
- [ ] 既存の台本（`tests/visual/scenarios/*.json`）が動作を変えないこと: `water_time` を使わない台本は時刻の扱いが従来と同じ（`time_override` の初期値は負）。
- [ ] `dotnet build`（警告 0・エラー 0）、`dotnet test` 全件通過。既存の台本を 1 本（例: `visual-sky-fog.json`）`tools/visual-check/run.sh` で再実行し、結果を台帳に書く（実行できなければ NOT RUN）。コミット。

### Task 9: 水の台本・撮影・較正・画像の判断

モデル: `sonnet`（較正と画像の判断）

**Files:**
- Create: `tests/visual/scenarios/visual-water.json`（生成用の一時スクリプトは scratchpad に置き、コミットしない）
- Output: `tests/visual/out/`（`01-water-t0.png`、`02-water-t1.png`。`tests/visual/out` は実行のたびに作り直される）

**Interfaces:** consumes: Task 1〜8 のすべて。

- [ ] 台本の `setup`: `player: [8.5, 13, 9.5]`、`yaw_degrees: 0`、`pitch_degrees: -40`。地形は平ら（`y < 8` が石、`y = 8` が草。`FlatTerrainGenerator`）。`setup.blocks` は上書きで置ける。
  - 浅い池 S: `base:water` を x = 4..7、z = 2..5、y = 8（16 個）。深さ 1、底は y = 7 の石。西の岸は x = 3 の草。
  - S の底の一部を草にする: `base:grass` を x = 4..5、z = 2..5、y = 7（8 個。水の下の色が透ける差を作る）。
  - 深い池 D: `base:water` を x = 10..13、z = 2..5、y = 4..8（80 個）。深さ 5、底は y = 3 の石。
- [ ] 手順: `{ "wait": 1.0 }`、`{ "snap": "01-water-t0", "water_time": 0.0, ... }`、`{ "snap": "02-water-t1", "water_time": 1.7, ... }`。期待値（**値はすべて初期案。最初の撮影を開いて較正し、変えた理由と値を台帳に書く**）:
  - 01: `block_at (4,8,2) = base:water`、`block_at (10,4,2) = base:water`。
  - C1: `point_color_distance { a: [4.5, 8.875, 3.5] (草の底の上), b: [6.5, 8.875, 3.5] (石の底の上), min: 6 }`（底の色が透けて残る）と、`point_color_distance { a: [4.5, 8.875, 3.5], b: [2.5, 9.0, 3.5] (岸の草), min: 6 }`（水の画素が水なしの草と一致しない）。
  - C2: `point_luminance_ratio { a: [11.5, 8.875, 3.5] (深い), b: [6.5, 8.875, 3.5] (浅い、石の底), max: 0.8 }`、`point_blue_red_delta { a: [11.5, 8.875, 3.5], b: [6.5, 8.875, 3.5], min_delta: 4 }`。
  - C4: `point_foam_brightness { shore: [10.15, 8.875, 3.5], center: [11.5, 8.875, 3.5], min_delta: 3 }`（岸の頂点の 5x5 窓と池の中央）。
  - 02: C3: `frame_diff_ratio { against: "01-water-t0", region: <水面を含む画面の矩形>, tolerance: 3, min: 0.005 }` と、`frame_diff_ratio { against: "01-water-t0", region: [0, 0, 1, 0.2], tolerance: 3, max: 0.0 }`（水の無い上端は一致）。矩形は 01 の画像を開いて、水面だけを囲むように決める。
- [ ] 実行: `tools/visual-check/run.sh tests/visual/scenarios/visual-water.json`。**結果を実行したとおりに書く。** 不合格なら、しきい値を合わせる前に画像を開いて原因を見る（位置のずれ、`time_override` が効いていない、泡が弱い等）。泡が弱いときは Ruling の手順（`WaterShading.FoamStart` を下げ、Core のテストの期待値を更新）で直し、Task 3 のテストと整合させる。
- [ ] 画像を開いて（`Read` で `tests/visual/out/01-water-t0.png`、`02-water-t1.png`）、次を文章で書く: 水が半透明で底が見えるか、深い池が濃いか、岸に明るい縁があるか、2 枚で水面の模様が変わっているか、継ぎ目・チャンク境界の割れ・水面の並び順の乱れ（R8）がないか。見ていない項目は「未実施（NOT RUN）」。
- [ ] 動き（波の滑らかさ）を動画で見る必要はない（C3 は 2 枚の差で測る）。見た目の「良さ」の最終判断（オーナーの好み）は、完成が近い段階の画像だけをオーナーへ見せる。
- [ ] `bash tools/license-check/check.sh`、`dotnet test` 全件通過。コミット。台帳（`.superpowers/sdd/<計画名>/progress.md`）の Rulings を最終報告へまとめてからワークスペースを削除する（CLAUDE.md §3）。

## 最終レビュー（ブランチ全体）

モデル: `sonnet`。Review Focus の 5 点、仕様 §4.d・§5・§8 段階 4 への適合、`git diff` に保存形式（`ChunkSerializer`）の変更が無いこと、`scenes/Main.tscn` に変更が無いこと、報告に「実行したもの」と「NOT RUN」が混ざっていないことを見る。

## 仕様との対応（セルフレビュー）

| 仕様 | タスク |
|---|---|
| §4.d ブロックとデータ（`liquid`） | 1 |
| §4.d 波（`WaterWave`/`Slope`/値域） | 2 |
| §4.d 色・半透明・泡の式（`WaterShading`、パレット） | 3 |
| §4.d 水メッシュ（面、高さ、`depth01`/`shore01`/`amp01`） | 4 |
| §5.2 新しい期待値（`frame_diff_ratio`、`point_foam_brightness`、`time_override`） | 5、8 |
| §4.d シェーダ、2 サーフェス、`SetSurfaceOverrideMaterial` | 6 |
| §7 R4 比較ハーネス | 7 |
| §1.2 C1〜C4、`visual-water.json` | 9 |
| §7 R3（頂点色の色空間）| 6（水の頂点色はデータで、`source_color` を付けない。固体は変えない）、9 で撮影して確認 |
| §7 R8（水の並び順） | 9（1 枚の水面と池 2 つで確認。乱れが出たら Issue にする） |
