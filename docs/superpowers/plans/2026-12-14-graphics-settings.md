# グラフィック設定（プリセット）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Low / Medium / High の 3 つのグラフィックプリセットを用意し、実行中のバックエンドの中で描画の重さ（描画距離、影、MSAA、FXAA、3D 倍率、メッシュ予算）を変える。選択は `user://graphics.json` に保存し、F2 で切り替え、画面に名前を出す。バックエンドの選択は起動時の設定（`project.godot` と `--rendering-method`）で、実行時機能にしない。

**Architecture:** プリセット表・検証・JSON の読み書き・壊れたファイルの退避は Core（`src/Core/Graphics/`、Godot 参照なし）に置き、xUnit でテストする。`ChunkManager` の読込半径は実行中に変えられるようにする。Godot 層は `GraphicsApplier`（Viewport・DirectionalLight3D・RenderingServer へ当てる）と `GraphicsHud`（`CanvasLayer` + `Label`）を持ち、`Main` が起動時の読込、F2 の処理、保存を行う。`--visual-check` のときは設定ファイルに触れず Medium を固定にする。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)

**Spec:** `docs/superpowers/specs/2026-12-14-graphics-settings-design.md`

## Global Constraints

- 既存のテスト（`tests/Core.Tests`）を壊さない。件数は減らさない。各タスクの終わりに全件を実行する。実行コマンド: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`。Godot 層のビルド: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。
- `src/Core` は Godot を参照しない。名前空間は `SandBox.Core`、テストは `tests/Core.Tests`（名前空間 `Core.Tests`）。識別子は英語、コメントは日本語。
- 設定の不正な値でクラッシュしない。警告・エラーの文にはキー名を入れる。
- 新しいファイルを足したら、`LICENSE` の別表で [ENGINE] に入ることを確かめる（`tools/license-check/check.sh`）。`src/` `tests/` `docs/` は [ENGINE]。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに `git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`（CLAUDE.md §4）。PR は作らない。
- Godot の動作・見た目・速度は NOT RUN と書く。確認していないことを確認済みと書かない。実装者の報告は自分で再実行して確かめてから台帳に写す。
- 台帳は `.superpowers/sdd/graphics-settings/progress.md`（git 管理外）。判断は `Ruling: <決めたこと> — <理由> — <間違っていた場合の費用>`。
- 各タスクは 実装サブエージェント → タスクレビュー の順（モデルは各タスクに記す。修正ラウンドは 1 段上）。

## Review Focus

1. プリセット表の値が仕様書の第 4 章と一致し、検証範囲（描画距離 2..16、MSAA 0/2/4、倍率 0.5..1.0、予算 1..16、影 1024/2048/4096）を全プリセットが満たすこと。Task 1。
2. 設定ファイルの 3 経路: 無い（既定、書かない）、壊れた JSON（退避 + 警告 + 既定）、不正な値（警告にキー名 + 既定、退避しない）。Task 2。
3. `WorldInfoStore` の退避の取り出しで既存の挙動が変わらないこと（`WorldInfoTests` が通る）。Task 2。
4. `--visual-check` のとき設定ファイルを読み書きせず、ラベルも出さないこと。Task 5。
5. NOT RUN の明記: 影・MSAA・倍率・FXAA の Compatibility での効き、ラベルの見た目、フレーム時間。Task 6。

---

## Task 1: プリセット表と検証（Core）— 実装: haiku

**Files:**
- Create: `src/Core/Graphics/GraphicsPreset.cs`
- Create: `src/Core/Graphics/GraphicsPresets.cs`
- Create: `tests/Core.Tests/GraphicsPresetsTests.cs`

**Interfaces:**
- Consumes: なし
- Produces:
```csharp
namespace SandBox.Core;
public enum GraphicsPresetId { Low, Medium, High }
public sealed record GraphicsPreset(
    GraphicsPresetId Id, int ViewDistanceChunks, bool ShadowsEnabled, int ShadowAtlasSize,
    float ShadowMaxDistance, int Msaa, bool Fxaa, float RenderScale,
    int MaxRebuildPerFrame, int MaxGeneratePerFrame);
public static class GraphicsPresets
{
    public static IReadOnlyList<GraphicsPreset> All { get; }          // Low, Medium, High の順
    public static GraphicsPresetId Default { get; }                    // Medium
    public static GraphicsPreset Get(GraphicsPresetId id);
    public static GraphicsPresetId Next(GraphicsPresetId id);          // Low→Medium→High→Low
    public static bool TryParse(string? text, out GraphicsPresetId id); // 大文字小文字を区別しない
    public static IReadOnlyList<string> Validate(GraphicsPreset p);    // 範囲外の項目名を含む文の一覧。空なら正常
}
```
値は仕様書 第 4 章の表どおり。引数の順は (Id, ViewDistanceChunks, ShadowsEnabled, ShadowAtlasSize, ShadowMaxDistance, Msaa, Fxaa, RenderScale, MaxRebuild, MaxGenerate): Low = (4, false, 2048, 64, 0, false, 0.75, 2, 2)、Medium = (8, false, 2048, 64, 2, false, 1.0, 4, 4)、High = (12, true, 2048, 64, 4, true, 1.0, 6, 6)。影が無効なプリセットの影の値は使われない。

- [ ] 1. 失敗するテストを書く（`GraphicsPresetsTests`）: `All_HasThreeInOrder`、`Default_IsMedium`、`Get_ReturnsTableValues`（上の 3 行を assert）、`Next_Cycles`、`TryParse_IsCaseInsensitive_AndRejectsUnknownNullEmpty`、`AllBuiltInPresets_PassValidate`、`Validate_NamesTheBadKey`（`ViewDistanceChunks: 1` と `Msaa: 3` を含む preset で、結果の文にそれぞれ `ViewDistanceChunks`、`Msaa` が含まれる）。
- [ ] 2. 実行して失敗（コンパイルエラー）を確認: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter GraphicsPresetsTests`
- [ ] 3. 実装する（表は `static readonly`、検証範囲は仕様書 第 4 章末尾の値を `private const` に）。
- [ ] 4. 同じコマンドで通ることを確認し、全件を実行する。
- [ ] 5. コミット: `feat(core): グラフィックのプリセット表と検証`（末尾に帰属行）。push は Global Constraints のとおり。

## Task 2: 設定の JSON 読み書きと退避（Core）— 実装: sonnet（既存コードの取り出しを含む）

**Files:**
- Create: `src/Core/Graphics/GraphicsSettingsStore.cs`
- Create: `src/Core/Storage/CorruptFileBackup.cs`
- Modify: `src/Core/Storage/WorldInfoStore.cs`（`TryBackup` を `CorruptFileBackup.TryMove` へ取り出す。挙動は同じ）
- Create: `tests/Core.Tests/GraphicsSettingsStoreTests.cs`

**Interfaces:**
- Consumes: `GraphicsPresetId`、`GraphicsPresets.TryParse`、`GraphicsPresets.Default`（Task 1）
- Produces:
```csharp
namespace SandBox.Core;
internal static class CorruptFileBackup
{
    /// path を path.corrupt-yyyyMMddHHmmss（重複時は -n）へ移す。失敗したら null。
    public static string? TryMove(string path, DateTime now);
}
public enum GraphicsSettingsLoadStatus { Missing, Ok, ValueRejected, Unreadable }
public sealed record GraphicsSettingsLoadResult(
    GraphicsSettingsLoadStatus Status, GraphicsPresetId Preset,
    IReadOnlyList<string> Warnings, string? BackupPath = null);
public static class GraphicsSettingsStore
{
    public static void Save(string path, GraphicsPresetId preset);   // {"version":1,"preset":"Medium"}、一時ファイル経由
    public static GraphicsSettingsLoadResult Load(string path, DateTime? now = null);
}
```
動作: ファイル無し → `Missing`・既定。JSON が読めない／ルートが object でない／null → `Unreadable`・既定・`.corrupt-` へ退避（`BackupPath`、失敗なら null）。`preset` が無い・文字列でない・未知の名前 → `ValueRejected`・既定・退避しない・Warnings に `preset` というキー名と値を含める。`version` が整数でない／1 以外 → Warnings に `version` を含め、`preset` は読めれば使う。未知のキーは無視。例外は外へ投げない（Save を除く）。

- [ ] 1. 失敗するテストを書く: `Save_Load_RoundTrip_AllPresets`、`Load_Missing_ReturnsDefault_AndDoesNotCreateFile`、`Load_BrokenJson_KeepsContentInCorruptFile_AndReturnsDefault`（退避ファイルの中身が元と一致）、`Load_NonObjectRoot_IsUnreadable`、`Load_UnknownPreset_WarnsWithKeyName_AndKeepsFile`（Warnings に `preset`、元のファイルが残る）、`Load_PresetIsNumber_WarnsWithKeyName`、`Load_PresetIsCaseInsensitive`、`Load_BadVersion_WarnsWithKeyName_ButUsesPreset`、`Load_UnknownKeysIgnored`、`Save_DoesNotLeaveTmpFile`。
- [ ] 2. 実行して失敗を確認: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter GraphicsSettingsStoreTests`
- [ ] 3. `CorruptFileBackup` を作り、`WorldInfoStore` をそれへ置き換える。`GraphicsSettingsStore` を実装する（`System.Text.Json` の `JsonDocument` で 1 キーずつ検証）。
- [ ] 4. `GraphicsSettingsStoreTests` と `WorldInfoTests` と全件を実行して通ることを確認する。
- [ ] 5. コミット: `feat(core): グラフィック設定の JSON 保存と壊れたファイルの退避`。

## Task 3: ChunkManager の読込半径を実行中に変える（Core）— 実装: haiku

**Files:**
- Modify: `src/Core/World/ChunkManager.cs`
- Modify: `tests/Core.Tests/ChunkManagerTests.cs`

**Interfaces:**
- Consumes: 既存の `ChunkManager(World, IWorldGenerator, long, int loadRadius = 8, ...)`、`Update(ChunkPos, int)`
- Produces:
```csharp
public int LoadRadius { get; set; }  // 負の値は ArgumentOutOfRangeException（コンストラクタと同じ）。_loadRadius を置き換える
```

- [ ] 1. 失敗するテストを書く（既存の `ChunkManagerTests` の流儀に合わせる）: `LoadRadius_Shrink_UnloadsFarChunksOnNextUpdate`（半径 3 で `Update`、2 に下げて `Update`、距離 3 のチャンクが `World` から無い）、`LoadRadius_Grow_LoadsMoreOnNextUpdate`、`LoadRadius_Negative_Throws`、`LoadRadius_DefaultIsEight`。
- [ ] 2. 実行して失敗を確認: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter ChunkManagerTests`
- [ ] 3. `_loadRadius` を `LoadRadius` プロパティへ置き換える。
- [ ] 4. 通ることと全件を確認する。
- [ ] 5. コミット: `feat(core): ChunkManager の読込半径を実行中に変えられるようにする`。

## Task 4: Godot 層の適用部と表示部 — 実装: sonnet（Godot の API を複数ファイルで扱う）

**Files:**
- Create: `src/Godot/GraphicsApplier.cs`
- Create: `src/Godot/GraphicsHud.cs`
- Modify: `project.godot`（`[rendering]` に `renderer/rendering_method="gl_compatibility"` を足す）

**Interfaces:**
- Consumes: `GraphicsPreset`（Task 1）、Godot の `Viewport`、`DirectionalLight3D`、`RenderingServer`
- Produces:
```csharp
namespace SandBox.GodotLayer;
public static class GraphicsApplier
{
    /// プリセットを Viewport と太陽へ当てる。Viewport の項目: Msaa3D（0/2/4 → Viewport.Msaa.Disabled/Msaa2X/Msaa4X）、
    /// ScreenSpaceAA（Fxaa → Fxaa/Disabled）、Scaling3DScale。太陽: ShadowEnabled、DirectionalShadowMaxDistance。
    /// 影の解像度は RenderingServer.DirectionalShadowAtlasSetSize(size, false)。sun が null なら影は触らない。
    public static void Apply(GraphicsPreset preset, Viewport viewport, DirectionalLight3D? sun);
}
public partial class GraphicsHud : CanvasLayer
{
    public void Show(string text, double seconds = 3.0);  // 左上の Label に出し、seconds 後に隠す。GD.Print も呼ぶ
}
```
将来の拡張（空・霧・AO・水の品質）は、`Apply` に Environment を足す形で別計画。

- [ ] 1. 失敗するテストは Godot 層に書けない（Core.Tests は Godot を参照しない）。代わりに、MSAA の整数 → 列挙の対応は `GraphicsApplier` の `internal static Viewport.Msaa MsaaFor(int)` に切り出し、不正値は `Disabled` を返す。この対応は Task 6 の手動確認で見る（NOT RUN）。
- [ ] 2. 実装する。`project.godot` の変更は `[rendering]` セクションを新規に足す。
- [ ] 3. ビルドする: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。全テストも実行する。
- [ ] 4. `tools/license-check/check.sh` を実行して通ることを確認する。
- [ ] 5. コミット: `feat(godot): グラフィックプリセットの適用と表示、既定のバックエンドを Compatibility にする`。

## Task 5: Main への組み込みと F2 — 実装: sonnet（起動順序と visual-check の分岐の判断）

**Files:**
- Modify: `src/Godot/Main.cs`

**Interfaces:**
- Consumes: `GraphicsSettingsStore.Load/Save`（Task 2）、`GraphicsPresets`（Task 1）、`ChunkManager.LoadRadius`（Task 3）、`GraphicsApplier.Apply`、`GraphicsHud.Show`（Task 4）、既存の `VisualCheckArgs.Parse`
- Produces（Main の private メンバー）:
```csharp
private GraphicsPresetId _graphics;
private string _graphicsPath = "";
private bool _graphicsWritable = true;
private GraphicsHud? _hud;
private void ApplyGraphics(GraphicsPresetId id, bool announce);
public override void _UnhandledInput(InputEvent @event);   // Key.F2 の押下（Echo なし）で Next → ApplyGraphics → Save
```

動作:
- `_Ready` の `_manager` 作成後に設定を読む。`--visual-check` 引数があるとき（`VisualCheckArgs.Parse(OS.GetCmdlineUserArgs(), ...)` が非 null）は、読まず・書かず（`_graphicsWritable = false`）、`Medium` を当て、`_hud` を作らない。
- それ以外: `Load` の結果に応じて警告を `GD.PushWarning`（`Unreadable` で `BackupPath` が null のときは `_graphicsWritable = false`）。`Ok`/`Missing`/`ValueRejected` の preset を当てて起動時にも 3 秒出す。`Missing` のときは書かない。
- `ApplyGraphics`: `GraphicsPresets.Get` → `_manager.LoadRadius`、`MaxRebuildPerFrame`、`MaxGeneratePerFrame` を上書き → `GraphicsApplier.Apply(preset, GetViewport(), GetNodeOrNull<DirectionalLight3D>("Sun"))` → `announce` なら `_hud?.Show($"グラフィック: {id}")`。
- F2: 保存の失敗（`IOException`、`UnauthorizedAccessException`）は警告のみで続行。

- [ ] 1. 失敗するテストは Godot 層に書けない。分岐の判断は Core に出ているもの（Task 1・2）で網羅済みであることを確認し、台帳に書く。
- [ ] 2. 実装する。`PlayerController` は変更しない。`[Export]` の既定値（4/4）はプリセットが上書きすることをコメントに書く。
- [ ] 3. ビルド（警告 0・エラー 0）と全テストを実行する。
- [ ] 4. コミット: `feat(godot): グラフィック設定の読込・F2 での切替・保存を Main に組み込む`。

## Task 6: 通しの確認と記録 — 実装: haiku（コマンドを実行して結果を書き写すだけ。判断が要るときは sonnet に上げる）

**Files:**
- 変更なし（台帳 `.superpowers/sdd/graphics-settings/progress.md` に記録）

**Interfaces:** なし

- [ ] 1. 全テスト: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`。件数を記録する。
- [ ] 2. ビルド: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj`。警告 0・エラー 0 を確認。
- [ ] 3. ライセンス分類: `tools/license-check/check.sh`。
- [ ] 4. 既存の確認が壊れていないこと: `tools/visual-check/run.sh`（`door.json`）。終了コード 0 と、ログに `グラフィック` の警告が出ていないこと。Godot と xvfb がこの環境に無いときは「道具が無いため NOT RUN」と書く。
- [ ] 5. 台帳に NOT RUN を明記する: Compatibility での影・MSAA・3D 倍率・FXAA の効き、F2 とラベルの見た目（保存画像を見ていない）、プリセットごとのフレーム時間、`--rendering-method forward_plus` での起動。実行していないものを確認済みと書かない。
- [ ] 6. 最終報告に、台帳の Ruling をすべてまとめてからワークスペースを削除する。
