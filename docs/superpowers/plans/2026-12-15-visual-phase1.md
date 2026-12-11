# 見た目 段階 1（空・霧・光・トーンマップ・画素測定の土台）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 空の色（`ProceduralSkyMaterial`）、距離霧、太陽と環境光、トーンマップ（Filmic）と調整を Godot の `Environment` で当て、グラフィックプリセット（Low/Medium/High）に従わせる。あわせて、保存した画面の画素を測る土台（Core の `ImageMetrics`）と、それを使う台本の期待値 5 種を作る。

**Architecture:** 色・光・霧・トーンマップの値は Core の `VisualPalette`（定数）に置き、`FogMath`・`FaceBrightness` が予測値を出す。画素の測定は Core の `ImageMetrics`（`PixelBuffer` = RGBA の `byte[]` を受け取る）。PNG の復号は Core に入れず、Godot 側が撮影した `Image` を `PixelBuffer` に変えて Core へ渡す。Godot 側は `EnvironmentBuilder`・`SunBuilder` が `VisualPalette` から `WorldEnvironment` と `DirectionalLight3D` を組み、`Main` が足し、`GraphicsApplier` がプリセットの Glow だけを切り替える。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)、Compatibility レンダラー、Xvfb + llvmpipe

**Spec:** `docs/superpowers/specs/2026-12-13-visual-design.md`（第 4.a・4.b・4.e、5.1・5.2、7.2 の R1・R2、8 の段階 1）、`docs/superpowers/specs/2026-12-14-graphics-settings-design.md`（プリセット。Environment の設定はプリセットに従う）

## Global Constraints

- `src/Core` は Godot を参照しない（名前空間 `SandBox.Core`、テストは `tests/Core.Tests`、名前空間 `Core.Tests`）。識別子は英語、コメントは日本語。
- コマンド: テスト `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`、ビルド `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。現在のテスト件数は **513**（実測）。各タスクの終わりに全件を実行し、件数が減っていないことを確かめる。
- コミットの末尾に `Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>`（haiku の実装者の分。controller が付ける行がある場合はそれに従う）と、controller が指定する `Claude-Session:` 行を付ける。
- コミットのたびに `git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main` の両方（CLAUDE.md §4）。PR は作らない。
- 新しいファイルを足したら `tools/license-check/check.sh` が通ること（`src/` `tests/` `tools/` `docs/` は [ENGINE]）。
- NOT RUN の規則: エンジン上の動作・見た目・速度は、実際に実行した結果だけを書く。実行していないものは「未実施（NOT RUN）」と書く。実装者の報告は自分で再実行して確かめてから台帳に写す。ヘッドレス起動は描画しないので、Environment の効果の確認にならない。
- 見た目の判断の規則（CLAUDE.md §8）: 保存された画像（PNG）を実際に開いてから「良い」「問題ない」と書く。数値の合格だけで見た目を判断しない。
- 台帳は `.superpowers/sdd/visual-phase1/progress.md`（git 管理外）。判断は `Ruling: <決めたこと> — <理由> — <間違っていた場合の費用>`。
- 各タスクは 実装サブエージェント → タスクレビュー の順。`model` は必ず指定する。修正ラウンドは 1 段上。
- 段階 1 の範囲外（足さない）: 頂点 AO、模様、水、影の本採用、`ColorGrading`、LUT、`region_variation`・`frame_diff_ratio`・`point_foam_brightness`。

## Review Focus

1. `VisualPalette` の値が仕様書の第 4.a・4.b・4.e の表と完全に一致すること（Task 1）。
2. `ImageMetrics` が Godot 型を一切使わず、範囲外・長さ不一致で例外を投げること。窓（5x5）が端で切り詰められること（Task 3）。
3. 画素の期待値が、撮影後に 1 回だけ評価され、`within_seconds` の待ちに混ざらないこと。画像が無い・投影できないときは失敗として理由つきで残ること（Task 4、7）。
4. Environment の値が `VisualPalette` からだけ来ていて、Godot 側に数値の直書きが無いこと。Glow が High だけで、`--visual-check`（Medium 固定）では切れていること（Task 5〜6）。
5. NOT RUN の明記: Compatibility での `ProceduralSkyMaterial`・霧・調整・Filmic・Glow の効き、見た目、フレーム時間（Task 8 の結果に従って書く）。

## ファイル構成

```
src/Core/Rendering/Visual/   VisualPalette.cs  FogMath.cs  FaceBrightness.cs  PixelBuffer.cs  ImageMetrics.cs
src/Core/Verification/       Scenario.cs（期待値を追加）  ScenarioJson.cs  ExpectationEvaluator.cs  IImageProbe.cs（新規）
src/Core/Graphics/           GraphicsPreset.cs  GraphicsPresets.cs（GlowEnabled を追加）
src/Godot/Visual/            EnvironmentBuilder.cs  SunBuilder.cs
src/Godot/                   Main.cs  GraphicsApplier.cs  VisualCheckHarness.cs
tests/visual/scenarios/      visual-sky-fog.json  visual-light.json
```

---

## Task 1: VisualPalette・FogMath・FaceBrightness（Core）— 実装: haiku

**Files:** Create `src/Core/Rendering/Visual/VisualPalette.cs`, `FogMath.cs`, `FaceBrightness.cs`; Create `tests/Core.Tests/VisualPaletteTests.cs`, `FogMathTests.cs`, `FaceBrightnessTests.cs`

**Interfaces — Produces:**
```csharp
namespace SandBox.Core;
public readonly record struct Rgb8(byte R, byte G, byte B);
public static class VisualPalette {
    public static readonly Rgb8 SkyTop = new(124,170,206), SkyHorizon = new(247,222,186),
        GroundHorizon = new(226,200,168), GroundBottom = new(150,140,120),
        Fog = new(238,214,182), Sun = new(255,236,204), Ambient = new(176,188,208);
    public static readonly Vec3 SunDirection;            // L = normalize(0.45, 0.75, 0.50)。太陽へ向かう向き
    public const float SunEnergy = 1.15f, AmbientEnergy = 0.7f, SkyCurve = 0.15f,
        FogDensity = 0.012f, FogSkyAffect = 0.5f,
        TonemapWhite = 6.0f, TonemapExposure = 1.0f,
        AdjustBrightness = 1.0f, AdjustContrast = 1.06f, AdjustSaturation = 1.08f,
        GlowIntensity = 0.25f, GlowHdrThreshold = 1.0f, GlowBloom = 0.0f;
}
public static class FogMath { public static double Factor(double distance, double density); } // 1 - exp(-d*density)。d<=0 は 0
public static class FaceBrightness { public static double Diffuse(Vec3 normal); }             // max(0, n·SunDirection)
```
**Consumes:** `Vec3(float X, float Y, float Z)`（`src/Core/Rendering/MeshData.cs`）。

- [ ] 1. テストを書く。`VisualPaletteTests`: 7 色が仕様どおり（Theory 7 行）、`SunDirection` の長さが 1±1e-6、成分が (0.447, 0.744, 0.496)±0.001、スカラー定数が仕様どおり（1 Fact）= 10 件。`FogMathTests`: 距離 0 で 0、距離 32/64/100/200・密度 0.012 で 0.319/0.536/0.699/0.909（±0.001、Theory 4 行）、単調増加、10000 で 1 に近い（>0.999）、負の距離で 0 = 8 件。`FaceBrightnessTests`: +Y 0.744、+Z 0.496、+X 0.447（±0.001）、−X・−Z・−Y が 0（Theory 6 行）= 6 件。
- [ ] 2. 実行して失敗（コンパイルエラー）を確かめる。
- [ ] 3. 実装する。Core にだけ書く。コメントは日本語で、値の出典（仕様書の章）を書く。
- [ ] 4. `dotnet test tests/Core.Tests` — 期待: **Passed 537**（513 + 24）、失敗 0。
- [ ] 5. コミット: `feat(core): 見た目のパレットと霧・面の明るさの予測式を足す`。push 2 本。

## Task 2: プリセットに GlowEnabled を足す（Core）— 実装: haiku

**Files:** Modify `src/Core/Graphics/GraphicsPreset.cs`, `GraphicsPresets.cs`, `tests/Core.Tests/GraphicsPresetsTests.cs`

**Interfaces:** `GraphicsPreset` の末尾に `bool GlowEnabled` を足す（`..., int MaxGeneratePerFrame, bool GlowEnabled)`）。表: Low false、Medium false、High true。`new GraphicsPreset(` は `GraphicsPresets.cs` に 3 か所、`GraphicsPresetsTests.cs` に 3 か所（grep で確認済み）。検証（`IsValid` 相当）は変えない。

- [ ] 1. `Get_ReturnsTableValues` の 3 か所に末尾の値を足し、新しいテスト `Glow_OnlyOnHigh`（全プリセットを見て High だけ true）を足す（+1 件）。
- [ ] 2. 実行して失敗を確かめる。3. 実装。
- [ ] 4. `dotnet test` — 期待: **Passed 538**。
- [ ] 5. コミット: `feat(core): グラフィックプリセットに Glow の有無を足す`。push 2 本。

## Task 3: PixelBuffer と ImageMetrics（Core）— 実装: haiku

**Files:** Create `src/Core/Rendering/Visual/PixelBuffer.cs`, `ImageMetrics.cs`; Create `tests/Core.Tests/ImageMetricsTests.cs`

**Interfaces — Produces:**
```csharp
namespace SandBox.Core;
public sealed record PixelBuffer(int Width, int Height, byte[] Rgba) {   // Width,Height>0 かつ Rgba.Length==W*H*4 でなければ ArgumentException
    public Rgb8 At(int x, int y);                                         // 範囲外は ArgumentOutOfRangeException
}
public readonly record struct PixelRect(int X, int Y, int Width, int Height);
public readonly record struct RgbMean(double R, double G, double B);
public static class ImageMetrics {
    public static PixelRect Band(PixelBuffer img, double top01, double bottom01);   // 全幅。top<bottom、0..1。行は floor(top*H)..ceil(bottom*H) で最低 1 行
    public static PixelRect WindowAround(PixelBuffer img, int x, int y, int half);  // (2*half+1) 四方を画像内に切り詰める
    public static RgbMean MeanColor(PixelBuffer img, PixelRect r);                  // 範囲外・空は ArgumentOutOfRangeException
    public static double Luminance(double r, double g, double b);                   // 0.2126R + 0.7152G + 0.0722B（0..255 のまま）
    public static double MeanLuminance(PixelBuffer img, PixelRect r);
    public static double Saturation(RgbMean m);                                     // (max-min)/max、max==0 なら 0
}
```
- [ ] 1. テスト（16 件）: ctor の長さ不一致・ゼロ幅で例外（2）、一色画像の平均（1）、左右グラデーションの右半分だけの平均（1）、指定矩形の外の画素が効かない（1）、輝度 白 255・黒 0・緑のみ（Theory 3）、AO を模した暗い帯を含む画像で帯の輝度が周囲より低い（1）、彩度 灰 0・赤 1（2）、`Band` が H=100 で (0,0.1)→行 0..10、(0.4,0.5)→40..50（2）、範囲外の矩形で例外（1）、`WindowAround` が中央で 5x5・隅で 3x3（2）。
- [ ] 2. 失敗を確かめる。3. 実装（`byte` は `double` に足してから平均。Godot 型は使わない）。
- [ ] 4. `dotnet test` — 期待: **Passed 554**。
- [ ] 5. コミット: `feat(core): 画素バッファ上の測定 ImageMetrics を足す`。push 2 本。

## Task 4: 画素の期待値 5 種（台本・読込・評価）（Core）— 実装: sonnet

**Files:** Modify `src/Core/Verification/Scenario.cs`, `ScenarioJson.cs`, `ExpectationEvaluator.cs`; Create `src/Core/Verification/IImageProbe.cs`; Modify `tests/Core.Tests/ScenarioJsonTests.cs`, `ExpectationEvaluatorTests.cs`

**Interfaces — Produces:**
```csharp
public readonly record struct Band(double Top, double Bottom);                 // 画面高さに対する 0..1
public readonly record struct Range(double Min, double Max);
public readonly record struct WorldPoint(double X, double Y, double Z);
public sealed record BandLuminanceDeltaExpect(Band A, Band B, double MinDelta) : Expectation;   // lum(A) - lum(B) >= MinDelta
public sealed record BandBlueRedDeltaExpect(Band A, Band B, double MinDelta) : Expectation;     // (B-R)(A) - (B-R)(B) >= MinDelta
public sealed record ImageMeanColorExpect(Range R, Range G, Range B, Range Saturation) : Expectation; // 全画面の平均。既定 [0,255]・彩度 [0,1]
public sealed record PointLuminanceRatioExpect(WorldPoint A, WorldPoint B, double? Min, double? Max) : Expectation; // 5x5 窓の lum(A)/lum(B)。Min/Max は少なくとも一方
public sealed record PointFogDistanceExpect(WorldPoint Near, WorldPoint Far, double MinGain) : Expectation;  // |near-Fog| - |far-Fog| >= MinGain（RGB のユークリッド距離）
public interface IImageProbe {
    PixelBuffer? Screen();                              // 今撮った画像。無ければ null
    (int X, int Y)? ProjectToScreen(WorldPoint p);      // カメラの後ろ・画面外は null
}
// ExpectationEvaluator に追加
public static bool IsImageExpectation(Expectation e);
public static CheckOutcome EvaluateImage(IImageProbe probe, Expectation e);   // Kind は JSON キー名。例外は外へ出さず Passed=false + Actual に理由
```
JSON キー: `band_luminance_delta` `{ "a":[t,b], "b":[t,b], "min_delta":n }`、`band_blue_red_delta`（同形）、`image_mean_color` `{ "r":[min,max], "g":..., "b":..., "saturation":[min,max] }`（省略可）、`point_luminance_ratio` `{ "a":[x,y,z], "b":[x,y,z], "min":n, "max":n }`、`point_fog_distance` `{ "near":[x,y,z], "far":[x,y,z], "min_gain":n }`。未知のキー・範囲外（band が 0..1 外、top>=bottom）・必須欠落は、既存と同じ場所つきの理由で失敗させる。既存の `Evaluate(IGameProbe, Expectation)` は画像の種類に対して従来どおり例外（呼び出し側は `IsImageExpectation` で振り分ける）。

- [ ] 1. テスト（20 件）。ScenarioJson: 5 種が読める（5）、未知キー（1）、`min_delta` 欠落（1）、band が範囲外（1）、top>=bottom（1）。Evaluator（偽の `IImageProbe` と合成 `PixelBuffer`）: band 輝度差 合格・不合格（2）、青赤差 合格（1）、平均色 合格・不合格（2）、点の輝度比 合格・不合格（2）、霧距離 合格（1）、投影が null で失敗かつ理由に「投影」を含む（1）、`Screen()` が null で失敗（1）、`IsImageExpectation` が画像の種類で true・`selected_block` で false（1）。
- [ ] 2. 失敗を確かめる。3. 実装。4. `dotnet test` — 期待: **Passed 574**。
- [ ] 5. コミット: `feat(core): 台本に画素の期待値 5 種を足す`。push 2 本。

## Task 5: EnvironmentBuilder と SunBuilder（Godot）— 実装: sonnet

Godot 層なので Core のテストは無い。確認はビルド（警告 0・エラー 0）と、Task 6 のヘッドレス起動。見た目は Task 8 で撮影して確認する（それまで NOT RUN）。

**Files:** Create `src/Godot/Visual/EnvironmentBuilder.cs`, `SunBuilder.cs`

**Interfaces — Produces:**
```csharp
namespace SandBox.GodotLayer;
public static class EnvironmentBuilder {
    public static Godot.Environment Build(bool glowEnabled);              // VisualPalette だけから値を取る
    public static void ApplyGlow(Godot.Environment env, bool glowEnabled);
    public static Color ToColor(Rgb8 c);                                  // /255f
}
public static class SunBuilder { public static void Apply(DirectionalLight3D sun); }  // 色・エネルギー・向き（-SunDirection へ進む）
```
**Consumes:** `VisualPalette`（Task 1）。

- [ ] 1. `Build`: `BackgroundMode = Sky`、`Sky` に `ProceduralSkyMaterial`（4 色と `SkyCurve`）、`AmbientLightSource = Color`・色・`AmbientLightEnergy`、`FogEnabled`・`FogLightColor`・`FogDensity`・`FogSkyAffect`（高さ霧なし）、`TonemapMode = Filmic`・`TonemapWhite`・`TonemapExposure`、`AdjustmentEnabled`・Brightness/Contrast/Saturation、Glow は `ApplyGlow`（Intensity・HdrThreshold・Bloom）。
- [ ] 2. `SunBuilder.Apply`: `LightColor`、`LightEnergy`、向きは `Basis.LookingAt(-L)`（位置は変えない）。影は触らない（`GraphicsApplier` の持ち分）。
- [ ] 3. ビルド — 期待: 警告 0・エラー 0。`dotnet test` は **574** のまま。
- [ ] 4. コミット: `feat(godot): 空・霧・光・トーンマップの Environment 組み立てを足す`。push 2 本。

## Task 6: Main への組み込みとプリセットの Glow — 実装: sonnet

Godot 層。Core のテストは無い。確認はビルドとヘッドレス起動（`"$GODOT" --headless --path . --quit-after 120`、`GODOT` は `tools/visual-check/run.sh` と同じパス）。ヘッドレスはダミー描画なので、Environment の効き・見た目は **NOT RUN**。

**Files:** Modify `src/Godot/Main.cs`, `src/Godot/GraphicsApplier.cs`（`scenes/Main.tscn` は変えない）

**Interfaces:** `GraphicsApplier.Apply(GraphicsPreset preset, Viewport viewport, DirectionalLight3D? sun, Godot.Environment? env)`。`env` が null でなければ `EnvironmentBuilder.ApplyGlow(env, preset.GlowEnabled)`。`Main` は `SetupGraphics` の前に `WorldEnvironment`（`Environment = EnvironmentBuilder.Build(false)`）を `AddChild` し、`SunBuilder.Apply(Sun)` を呼び、`ApplyGraphics` から `env` を渡す。

- [ ] 1. 実装。`--visual-check` は Medium 固定なので Glow は切れる（仕様 R2 と一致）。
- [ ] 2. ビルド 警告 0・エラー 0。ヘッドレス起動で、例外・`ERROR` が `godot.log` に無いこと。
- [ ] 3. `dotnet test` — 期待 **574**。
- [ ] 4. コミット: `feat(godot): WorldEnvironment と太陽を Main に組み込み、Glow をプリセットに従わせる`。push 2 本。

## Task 7: ハーネスの画素測定（Godot）— 実装: sonnet

Godot 層。Core のテストは無い（評価は Task 4 でテスト済み）。確認はビルドと Task 8 の実行。

**Files:** Modify `src/Godot/VisualCheckHarness.cs`

**Interfaces:** ハーネス内に `IImageProbe` の実装（private クラス）。`Screen()` は撮影した `Image` を `Format.Rgba8` に変換し `GetData()` を `PixelBuffer` にする。`ProjectToScreen` は `Camera3D.IsPositionBehind` を見て、後ろなら null、`UnprojectPosition` の結果を整数にし、画面外なら null（`Viewport` の大きさは画像の大きさと同じとして扱う。`Scaling3DScale` は 1.0 なので差は出ない）。

- [ ] 1. `StepSnap` は `IsImageExpectation` が false のものだけを毎フレーム評価する（待ちは従来どおり）。画素の期待値は評価しない。
- [ ] 2. `SaveSnapAsync` は画像の保存後に、画素の期待値を 1 回だけ評価し、`outcomes` に足して `passed` を更新する。画像が取れなかったときは `Screen()` が null なので失敗として残る。
- [ ] 3. ビルド 警告 0・エラー 0。`dotnet test` 期待 **574**。
- [ ] 4. コミット: `feat(godot): 撮影した画像を Core の測定へ渡し、画素の期待値を撮影後に評価する`。push 2 本。

## Task 8: 台本・R1 の確認・しきい値の較正 — 実装: sonnet

撮影が主なので Core の新規テストは 1 件だけ（台本の読込）。ほかは実行と画像の確認。Godot または Xvfb が使えないときは、このタスクの実行の部分を **未実施（NOT RUN）** と書き、台帳に残す。

**Files:** Create `tests/visual/scenarios/visual-sky-fog.json`, `visual-light.json`; Modify `tests/Core.Tests/ScenarioJsonTests.cs`

- [ ] 1. 台本 2 つ。`visual-sky-fog.json`: プレイヤー (8.5, 10.5, 8.5)、yaw 0、pitch +8。snap 1 つに `band_luminance_delta`（a: 地平線の少し上 [0.38,0.46]、b: 上端 [0.0,0.08]。地平線側が明るい）、`band_blue_red_delta`（a: 上端、b: 地平線側。上端が青い）、`image_mean_color`（彩度の範囲）、`point_fog_distance`（near (8.5,9,2.5)、far (8.5,9,-100)）。`visual-light.json`: プレイヤー (8.5,12,8.5)、pitch -25、`base:stone` を (10,9,4) に置き、上面 (10.5,10.0,4.5) と −X 面 (10.0,9.5,4.5) で `point_luminance_ratio` の `min` 1.25（A1）。しきい値は仮の値で、手順 4 で較正する。
- [ ] 2. テスト 1 件: 2 つの台本ファイルが `ScenarioJson.Parse` で読める。`dotnet test` 期待 **575**。
- [ ] 3. R1: `tools/visual-check/run.sh tests/visual/scenarios/visual-sky-fog.json` を実行する。`godot.log` の ERROR・WARNING を読み、`ProceduralSkyMaterial`・霧・調整・Filmic が動いたかを記録する。動かない項目は退避（`BackgroundMode = Color` の `SkyHorizon` 単色）を入れ、台本を直す。
- [ ] 4. 出力の PNG を **実際に開いて**、空の勾配、遠景が霧で空へ溶けること、面ごとの明暗を読み、所見を台帳に書く。実測値（`result.json`）から、しきい値を実測の約 6 割に置き直す。Medium 固定・Glow なしの設定での較正であることを台帳に書く。
- [ ] 5. 両台本が合格し、`door.json` も合格すること（`SKIP_BUILD` を使わず 1 回通す）。`dotnet test` **575**。
- [ ] 6. コミット: `test(visual): 空・霧・光の台本を足し、画素のしきい値を較正する`。push 2 本。

---

## 判断（Ruling）

- Ruling: PNG の復号は Godot 側が行い、Core は RGBA の `byte[]`（`PixelBuffer`）だけを受け取る — .NET 8 の標準ライブラリに PNG の復号は無く（`SandBoxGame.csproj`・`Core.Tests.csproj` に画像のパッケージも無いことを確認）、ImageSharp などの追加は依存とライセンスを増やす。撮影時に Godot がすでに `Image` を持つので変換は 1 行で済む。Core のテストは合成した画素で書ける — 外れた場合: 保存済みの PNG をあとから測りたいときは Godot 内の道具が要る。そのとき Core の `ImageMetrics` は変えずに復号器だけ足せる。
- Ruling: 輝度は sRGB の 0..255 のまま Rec.709 の重み（0.2126, 0.7152, 0.0722）で計算し、線形化しない — 画面に出る値の比較が目的で、しきい値も同じ尺度で較正する — 外れた場合: 比の値が変わるだけ。しきい値を較正し直す。
- Ruling: 画素の期待値は撮影後に 1 回だけ評価し、`within_seconds` の待ちには混ぜない — 画像は撮った 1 枚が正で、待つ対象（状態）と別物 — 外れた場合: 画像が安定するまで待ちたくなったら、`wait` 手順で先に待つ。
- Ruling: `ColorGrading` は段階 1 に入れない — 調整の式は Godot に任せており、予測値を使う期待値が段階 1 に無い（LUT も使わない） — 外れた場合: 段階 5 の較正で足す。Core 内の独立した追加。
- Ruling: Glow は High だけ（プリセットに `GlowEnabled` を足す）。空・霧・トーンマップ・調整は全プリセットで同じ — 前者は後処理で重く、後者は安価で見た目の土台。`--visual-check` は Medium 固定なので Glow なしで測れる（R2 と一致） — 外れた場合: 表の値 1 つを変えるだけ。低性能機で霧が重いと分かれば、別の項目で下げる。
- Ruling: 太陽の向きは `SunBuilder` が実行時に設定し、`scenes/Main.tscn` は変えない — 向きの値を `VisualPalette` の 1 か所に保つため — 外れた場合: シーンの古い値は上書きされるだけで無害。エディタで見たとき向きが合わない。
- Ruling: A1（面の明暗）は `visual-light.json` に分ける — 1 つのカメラで地平線と足元の石の上面・側面を同時に収められない — 外れた場合: 台本が 1 つ増えるだけ。
- Ruling: `ProceduralSkyMaterial` が Compatibility で動かないと分かったら、`BackgroundMode = Color` で `SkyHorizon` 単色にする（仕様 4.b の退避） — 仕様どおり。決定は Task 8 の撮影画像で行う — 外れた場合: 空の勾配（B1）の検査が使えず、半球メッシュの案に進むため、段階 1 を延ばす。
- Ruling: 点の輝度は 5x5 の窓（`half = 2`）の平均で測る — 仕様 5.2 のとおり。1 画素だとノイズに弱い — 外れた場合: 窓を変えるだけ。
- Ruling: 期待値のしきい値は仮の値で書き、Task 8 で実測の約 6 割に置き直す — llvmpipe は GPU と少し違い、仕様 5.2 も厳密一致を避けるとしている — 外れた場合: 実機 GPU の見た目とずれるが、検査は llvmpipe の回帰検出が目的。
- Ruling: `SunDirection` は Core の既存 `Vec3` で持つ — 新しい型を増やさず、`FaceBrightness` と Godot 側が同じ値を使える — 外れた場合: 型を変える小さな変更。
- Ruling: トーンマップは仕様どおり Filmic・White 6.0・Exposure 1.0、調整は Contrast 1.06・Saturation 1.08 — 仕様の初期案のまま。見た目の最終の較正は段階 5 — 外れた場合: 値を変えて台本のしきい値を直す。
