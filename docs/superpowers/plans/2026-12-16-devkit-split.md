# DevKit 分離 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: `superpowers:subagent-driven-development`（CLAUDE.md の規則どおり、タスクごとに実装 → レビュー。`model` は各タスクの指定を必ず dispatch で明示する）。

**Goal:** 開発者用の仕組み（台本の解析と検査、撮影ハーネス、水のパリティ検査、環境変数の読み取り）をゲーム本体から `tools/DevKit/` に分ける。挙動は変えない。

**Architecture:**
- `tools/DevKit/DevKit.csproj`（純 C#、Godot 非依存）: `src/Core/Verification/` の 8 ファイルを移す。**名前空間は `SandBox.Core` のまま**（Ruling A1）。
- DevKit の Godot 側（`VisualCheckHarness.cs`、`WaterParityCheck.cs`、新規の起動口）は `tools/DevKit/Godot/` に置き、ルートの `SandBoxGame.csproj` が `Compile Include` で取り込む（Godot.NET.Sdk は 1 アセンブリ・ルート csproj が前提のため。`ScriptPath` は `res://tools/DevKit/Godot/*.cs`）。
- 起動口: `tools/DevKit/Godot/DevEntry.tscn` + `DevEntry.cs`。環境変数と `--visual-check` 引数を読み、`GameConfig` を作って `Main` に渡す（Ruling B）。`Main` は公開の `GameConfig`（値だけ。環境変数・コマンドライン引数を読まない）を受け取る。
- 環境変数を読むのは DevKit だけ（Ruling C）。`ArtSavePanel` は保存先ルートを引数で受け取る（既定は `res://` の実パスのまま）。

**Tech Stack:** Godot 4.3 .NET / C# net8.0 / xUnit / bash（tools/visual-check/run.sh）。

**Spec:** `docs/superpowers/specs/2026-12-16-devkit-split-design.md`

## Rulings（承認済みの選択）
- Ruling A: `src/Core/Verification/` を `tools/DevKit/Verification/` へ移す — 承認済み — 戻す費用は小（git mv）。
- Ruling A1: 名前空間は `SandBox.Core` のまま — 変更すると Main.cs、Harness、テスト 3 本以上の `using` が変わり、差分が膨らむため — 後で改名する費用は機械的な置換のみ。
- Ruling A2: Verification を使うテスト（`ExpectationEvaluatorTests`、`VisualCheckArgsTests`、`VisualCheckGraphicsTests`、ほか Task 1 の grep で見つかるもの）は `tests/Core.Tests` に残し、DevKit を `ProjectReference` する — 件数 1660 を保つ最小の手 — 別プロジェクトへ分けるなら後で移すだけ。
- Ruling B: dev 専用の起動シーン（`DevEntry.tscn`）を DevKit に持つ。`Main` は `GameConfig` を受け取るだけ — 承認済み。
- Ruling C: 環境変数は DevKit だけが読む — 承認済み。

## Global Constraints
- 挙動は変えない（通常起動、`--visual-check`、`--water-parity` のどれも従来と同じ結果）。
- `dotnet test tests/Core.Tests` の件数は変更前と同じ **1660**（各タスクの末尾で確かめる。減らさない、足したテストは別に数える）。
- `tools/license-check/check.sh` が終了コード 0（新規ファイルは `LICENSE` の別表で [ENGINE] に入れる。`tools/DevKit/` は ENGINE）。
- `tools/visual-check/run.sh` の台本（`tests/visual/scenarios/*.json`）が新しい場所からそのまま動く。エンジン上の確認が実行できなければ報告に「未実施（NOT RUN）」と書く。
- `src/Core` は DevKit を参照しない（逆のみ可）。`src/Godot`（Main 等）に `System.Environment.GetEnvironmentVariable` を残さない（Task 6 で grep して確かめる）。
- 各タスクの終わりに commit し、main にも push する（`git push origin ccr-59a6814a-w3dcsv:refs/heads/main`）。commit メッセージの末尾に CLAUDE のとおりの帰属行を付ける。
- 作業前に基準値を記録する: `dotnet test tests/Core.Tests` の合計（1660）と `tools/visual-check/run.sh` の door 台本の結果を `.superpowers/sdd/devkit-split/progress.md` に書く。

---

## Task 1: DevKit プロジェクトを作り Verification を移す（model: haiku）

**Files:**
- Create: `tools/DevKit/DevKit.csproj`
- Move: `src/Core/Verification/*.cs`（8 ファイル）→ `tools/DevKit/Verification/*.cs`
- Modify: `src/Core/Core.csproj`（変更なし。DevKit が Core を参照する）、`tests/Core.Tests/Core.Tests.csproj`、`SandBoxGame.csproj`、`LICENSE`（別表）

**Interfaces:** 公開型は不変（`Scenario`、`ScenarioJson`、`VisualCheckArgs`、`VisualCheckGraphics`、`VisualCheckResult`、`ExpectationEvaluator`、`IGameProbe`、`IImageProbe`）。名前空間 `SandBox.Core`。
`DevKit.csproj`: net8.0、Nullable/ImplicitUsings enable、`RootNamespace` = `SandBox.DevKit`、`ProjectReference ../../src/Core/Core.csproj`。`InternalsVisibleTo Core.Tests`（Core.csproj と同じ書き方）。

- [ ] Step 1: `grep -rn "internal\|InternalsVisibleTo" src/Core/Verification` で internal 利用を確認し、あれば DevKit.csproj に `InternalsVisibleTo Include="Core.Tests"` を足す。結果: 有無を台帳に記録。
- [ ] Step 2: `git mv src/Core/Verification tools/DevKit/Verification`。DevKit.csproj を作る。
- [ ] Step 3: `tests/Core.Tests/Core.Tests.csproj` に `ProjectReference ../../tools/DevKit/DevKit.csproj` を足す。`SandBoxGame.csproj` に同じ `ProjectReference` を足す（`Compile Remove="tools/**"` はそのまま。DevKit の cs は DevKit.csproj が持つ）。
- [ ] Step 4: `LICENSE` の別表に `[ENGINE] tools/DevKit/` を足す（既存の行の書式を踏襲）。
- [ ] Step 5: `dotnet build SandBoxGame.csproj` が成功。`dotnet test tests/Core.Tests` が **1660**。`tools/license-check/check.sh` が 0。結果の数字を台帳に書く。
- [ ] Step 6: commit「DevKit: Verification を tools/DevKit へ移す」→ main へ push。

## Task 2: Godot 側の開発用ファイルを tools/DevKit/Godot へ移す（model: haiku）

**Files:**
- Move: `src/Godot/VisualCheckHarness.cs`、`src/Godot/Visual/WaterParityCheck.cs`（および `src/Godot/Visual/` に Harness だけが使う付属ファイルがあれば。`grep` で確かめる）→ `tools/DevKit/Godot/`
- Modify: `SandBoxGame.csproj`

**Interfaces:** クラス名・名前空間（`SandBox.GodotLayer`）・公開メンバーは変えない。`Main` が使う `WaterParityCheck.IsRequested(string[])`、`VisualCheckHarness.Setup(...)` もそのまま。

- [ ] Step 1: `git mv` で移す。
- [ ] Step 2: `SandBoxGame.csproj` に `<Compile Include="tools/DevKit/Godot/**/*.cs" />` を足す（`Compile Remove="tools/**"` の**後**に書く。Remove が先に評価されるため順序が要る）。
- [ ] Step 3: `dotnet build SandBoxGame.csproj` 成功。`dotnet test tests/Core.Tests` が 1660。`check.sh` が 0。
- [ ] Step 4: `tools/visual-check/run.sh`（door 台本）が従来と同じ結果で終わる。実行できなければ「未実施（NOT RUN）」。
- [ ] Step 5: commit「DevKit: Godot 側の台本・検査を移す」→ push。

## Task 3: Main の設定入力 GameConfig を作る（model: sonnet）

**Files:**
- Create: `src/Godot/GameConfig.cs`
- Modify: `src/Godot/Main.cs`（約 80〜240 行付近）
- Create: `tests/Core.Tests` には足さない（Godot 型なので）。代わりに Task 6 の grep と台本で確かめる。

**Interfaces:**
```csharp
public sealed record GameConfig
{
    public string? ModsDir { get; init; }          // null = res://mods
    public string? ArtRootDir { get; init; }       // null = res:// の実パス（Task 5 で使う）
    public bool Isolated { get; init; }            // true = プレイヤーのテンプレートを読まず、グラフィック設定を読み書きしない（従来の「確認用の起動」）
    public GraphicsPreset IsolatedPreset { get; init; } = GraphicsPreset.Medium; // Isolated のときに当てるプリセット
    public Action<Main>? OnReady { get; init; }    // 台本ハーネスなど開発用の後付けのための 1 つの口
}
```
`Main` に `public GameConfig Config { get; set; } = new();`（`AddChild` の前に設定する。既定は通常起動と同じ）。

- [ ] Step 1: `Main.cs` の `SANDBOX_MODS_DIR` 読み取り（94 行付近）を `Config.ModsDir` に置換。`VisualCheckArgs.Parse(...) is null/not null`（104、223 行付近）を `Config.Isolated` に置換。`VisualCheckGraphics.Resolve(env...)`（226）を `Config.IsolatedPreset` に置換。
- [ ] Step 2: `SetupVisualCheck()`（288 行付近）の中身は `Config.OnReady?.Invoke(this)` に置換し、Harness 生成の本体は Task 4 の DevEntry に移す。`WaterParityCheck.IsRequested` の分岐（80 行付近）も `Main` から外し、Task 4 で DevEntry が担当する。ここでは、**Task 4 が済むまで通常起動と台本が壊れないよう**、Main の旧経路を消すのは Task 4 で行う（このタスクでは `Config` を足して、環境変数の読みだけを `Config` 経由に変え、旧の引数判定は残す）。
- [ ] Step 3: `Main.cs` 内の `GetEnvironmentVariable` が 0 件であることを grep で確かめる（引数 `OS.GetCmdlineUserArgs` の判定は Task 4 まで残る）。
- [ ] Step 4: build 成功、`dotnet test tests/Core.Tests` が 1660、`check.sh` が 0。通常起動の挙動に差がないこと（既定の `GameConfig` が従来と同じ値）をコードで確かめ、報告に書く。エンジン上の確認は NOT RUN（Task 4 の後でまとめて行う）。
- [ ] Step 5: commit「Main: GameConfig を受け取る」→ push。

## Task 4: DevKit の起動口 DevEntry を作る（model: sonnet）

**Files:**
- Create: `tools/DevKit/Godot/DevEntry.cs`、`tools/DevKit/Godot/DevEntry.tscn`
- Modify: `src/Godot/Main.cs`（旧の `--visual-check` / `--water-parity` 判定の削除）、`tools/visual-check/run.sh`
- Modify: `LICENSE`（`.tscn` が `tools/DevKit/` に含まれるので追加は不要。`check.sh` で確かめる）

**Interfaces:** `DevEntry : Node`。`_Ready()` で
1. `--water-parity` なら `WaterParityCheck` を `AddChild` して終了。
2. `VisualCheckArgs.Parse(OS.GetCmdlineUserArgs(), out var err)` を読み、引数エラーなら従来どおり `VisualCheckResult` のエラーを書いて終了（従来の `SetupVisualCheck` の分岐をそのまま移す）。
3. 環境変数 `SANDBOX_MODS_DIR`、`SANDBOX_ART_DIR`、`VisualCheckGraphics.EnvName` を**ここだけ**で読み、`GameConfig` を作る（`Isolated = true`）。`OnReady = main => { Harness を Setup して AddChild }`（従来の `SetupVisualCheck` の 326 行付近以降を移す）。
4. `res://scenes/Main.tscn` を `Instantiate<Main>()` し、`Config` を設定してから `AddChild`。
`DevEntry.tscn`: ルートが `DevEntry` のみ。

- [ ] Step 1: 上記を実装。従来の `SetupVisualCheck` のエラー出力の文言・終了コードは変えない。
- [ ] Step 2: `Main.cs` から `VisualCheckArgs` / `VisualCheckHarness` / `WaterParityCheck` / `VisualCheckResult` への参照をすべて除く。`grep -n "VisualCheck\|WaterParity" src/Godot/Main.cs` が 0 件。
- [ ] Step 3: `tools/visual-check/run.sh` の Godot 起動行に、シーン引数 `res://tools/DevKit/Godot/DevEntry.tscn` を足す（`--path "$ROOT"` の直後）。水のパリティ検査を呼ぶスクリプト（`grep -rn "water-parity" tools tests`）も同じ変更をする。
- [ ] Step 4: `dotnet build` 成功、`dotnet test tests/Core.Tests` が 1660、`check.sh` が 0。
- [ ] Step 5: `tools/visual-check/run.sh` を既存の台本すべて（`tests/visual/scenarios/*.json`）で実行し、Task 0 の基準値と同じ合否を確かめる。水のパリティ検査も実行。出力画像を開いて確かめる（CLAUDE.md §8）。実行できない項目は「未実施（NOT RUN）」。
- [ ] Step 6: commit「DevKit: 起動口 DevEntry を追加し、Main から開発用の分岐を外す」→ push。

## Task 5: ArtSavePanel の保存先を引数にする（model: haiku）

仕様が完全に決まっているため haiku。

**Files:**
- Modify: `src/Godot/Art/ArtSavePanel.cs`（13 行の `RootEnvironmentVariable`、181〜190 行の `ResolveRoot`）、`src/Godot/Art/ArtEditorScreen.cs`（または `ArtSavePanel` を作る箇所。`grep -n "new ArtSavePanel" src`）、`src/Godot/Main.cs`（`Config.ArtRootDir` を渡す）

**Interfaces:** `ArtSavePanel` は保存先ルートを `string? rootOverride` として受け取る（コンストラクタ引数または `Setup` の引数。既存の形に合わせる）。`ResolveRoot` は `rootOverride` が空でなければそれ、無ければ `ProjectSettings.GlobalizePath("res://")`（既定は不変）。`RootEnvironmentVariable` と `GetEnvironmentVariable` は削除。

- [ ] Step 1: 上記を実装し、`Main` が `Config.ArtRootDir` をアートエディタの画面経由で渡す。コメントの `SANDBOX_ART_DIR` の言及も「DevKit が `GameConfig.ArtRootDir` で渡す」に直す。
- [ ] Step 2: `grep -rn "GetEnvironmentVariable" src` が 0 件。
- [ ] Step 3: build 成功、`dotnet test tests/Core.Tests` が 1660、`check.sh` が 0。アートの保存を使う台本（`ExpectFiles` を持つもの。`grep -ln expect_files tests/visual/scenarios/*.json`）を `run.sh` で実行して合格。
- [ ] Step 4: commit「ArtSavePanel: 保存先を引数で受け取る」→ push。

## Task 6: 境界の検査を足す（model: haiku）

**Files:**
- Create: `tools/devkit-boundary-check.sh`（`tools/license-check/check.sh` と同じ書式。LICENSE の別表で [ENGINE] に入れる）

**Interfaces:** 終了コード 0 / 1。次の 3 つを検査して、違反を表示する。
1. `src/` 以下に `GetEnvironmentVariable` が無い。
2. `src/` 以下に `VisualCheck`、`WaterParity`、`SANDBOX_` の文字列が無い。
3. `src/Core/Core.csproj` と `SandBoxGame.csproj` 以外が DevKit を参照していない（`src/Core` から `DevKit` への参照が無い）。

- [ ] Step 1: スクリプトを書き、現状で 0 になることを確かめる。違反を 1 つ足して 1 になることも確かめて戻す（その実行結果を台帳に書く）。
- [ ] Step 2: `check.sh` が 0（新規ファイルの分類）。
- [ ] Step 3: commit「境界の検査スクリプトを追加」→ push。

## Task 7: 全体の確認と文書の更新（model: haiku。最終レビューのみ sonnet、ブランチ全体）

**Files:**
- Modify: `tools/visual-check/run.sh` の冒頭コメント（環境変数の説明は DevKit が読む旨に直す）、`CLAUDE.md` は触らない（ユーザーの指示がある場合のみ）、`docs/superpowers/specs/2026-12-16-devkit-split-design.md` の「判断が要る点」に A / B / C の承認と Ruling A1 / A2 を追記。

- [ ] Step 1: `dotnet build SandBoxGame.csproj`、`dotnet test tests/Core.Tests`（**1660**）、`tools/license-check/check.sh`（0）、`tools/devkit-boundary-check.sh`（0）を実際に実行し、数字を記録する。
- [ ] Step 2: `tools/visual-check/run.sh` を `tests/visual/scenarios/*.json` のすべてで実行して基準値と同じ合否か確かめる。画像を開いて確認する。水のパリティ検査も実行。通常起動（DevEntry を通さない `res://scenes/Main.tscn`）がヘッドレスで起動してエラーなく終わることを確かめる。実行できなかったものは「未実施（NOT RUN）」と書く。
- [ ] Step 3: 台帳の Ruling をすべて最終メッセージにまとめる。見つかった不具合は CLAUDE.md §7 に従う。
- [ ] Step 4: ブランチ全体の最終レビューを `sonnet` で 1 回行う。指摘の修正は 1 段上のモデルで行う。
- [ ] Step 5: commit「DevKit 分離: 文書の更新」→ main へ push。ワークスペース `.superpowers/sdd/devkit-split/` を削除する。

---

## モデルの配分（まとめ）
| Task | 内容 | model |
|---|---|---|
| 1 | Verification の移動と csproj | haiku |
| 2 | Godot 側ファイルの移動と Compile Include | haiku |
| 3 | Main の GameConfig 化 | **sonnet** |
| 4 | DevEntry 起動口と Main からの分岐の除去 | **sonnet** |
| 5 | ArtSavePanel の引数化 | haiku |
| 6 | 境界の検査スクリプト | haiku |
| 7 | 全体確認、文書、最終レビュー | haiku（最終レビューのみ sonnet） |
各タスクのレビューは haiku（Task 3・4 は差分が判断を含むため sonnet）。
