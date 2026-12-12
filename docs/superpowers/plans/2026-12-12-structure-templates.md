# 構造物テンプレート（フェーズ4 / B）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** プレイヤーが範囲を選んで構造物テンプレートとして保存し、別の場所へ Y 軸まわり 0 / 90 / 180 / 270 度で回して 1 回の操作で置けるようにする。mod も `mods/<名前>/structures/*.json` で読み取り専用のテンプレートを配れる。置く操作は「全部置くか、何も置かない」。壊れたファイルではゲームが止まらない。

**Architecture:** Core に純粋な部品を足す。`StructureTemplate`（検証済みの不変データ。ブロックは名前で持ち、数値 ID を持たない）、`StructureRotator`（置くときに計算で回す。元を書き換えない）、`StructurePlacer`（全セルを検証してから `World.SetBlock` だけで書く）、`StructureCapture`（範囲から作る）、`StructureTemplateJson`（案A: パレット + セル一覧）、`StructureStore`（一時ファイル経由の原子的な保存と、壊れたファイルの退避）、`StructureLibrary`（プレイヤーと mod の一覧）、`StructureSelection`（モード、選択、回転、角の状態。Godot 非依存）。`ModLoader` はブロックとアイテムの後に `structures/` を読む。Godot 層は薄く、キー入力と表示と `user://structures` の場所を渡すだけにする。チャンクの保存形式（SBCH v3）、`world.json`、既存の mod JSON は変えない。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)

**Spec:** `docs/superpowers/specs/2026-12-12-structure-templates-design.md`（形式 §5.2、回転 §5.3、上限 §5.4、置く規則 §5.5、操作 §5.6、保存 §5.7、mod §5.8、互換 §6、テスト §7）。前提のフェーズ2（向きと形）、フェーズ3（行動、ピストン）は実装済み。

## Global Constraints

設計書から、そのまま写したもの（ゴール、非ゴール、互換）。

**ゴール（§2）**

- 手で読める小さな JSON で、ブロックの並びを保存・読込できる。ブロックは名前空間付きの名前で書き、数値 ID は使わない。
- 置く操作は「全部置く」か「何も置かない」のどちらか。途中まで置いた状態を残さない。
- 向きを持つブロック（`HasFacing` の形）は、テンプレートを回すと向きも一緒に回る。
- 壊れたテンプレートのファイルでゲームが止まらない。ワールドの `world.json` と同じ扱い（退避して警告、読み飛ばし）にする。
- テンプレートの形式、置く規則、回転は Core にあり、Godot なしでテストできる。
- mod のテンプレートは ModCheck で検査でき、既存の終了コード（0 / 1 / 2）の意味を変えない。

**非ゴール（§3）**

- 置く前のプレビュー（半透明の影など）。この段階では出さない。置く場所と回転は、キー操作と画面のログ文字で確かめる。
- 元に戻す（Undo）。置いたものは、普通のブロック編集で壊す。
- テンプレートの編集画面、名前変更の画面、削除の画面。ファイルを直接直す前提。
- ネットワーク（他のプレイヤーへの共有、同期）。
- ワールド生成（worldgen）がテンプレートを自動で配置すること（村、遺跡など）。形式は将来それに使えるように作るが、この段階では配線しない。
- 鏡像（左右反転）、傾き（X 軸、Z 軸まわりの回転）。回転は Y 軸まわりの 4 通りだけ。
- 行動の状態（レバーが入、ピストンが伸びた、など）を持ち越すこと。
- チャンクの保存形式（SBCH v3）の変更。

**互換（§6）**

- チャンクの保存形式（SBCH v3）は変えない。テンプレートの置き方は `World.SetBlock` だけを使い、向きは既存の規則（`HasFacing` の形だけ保存）どおりに保存される。
- `world.json`（`WorldInfoStore`）は変えない。テンプレートの保存先は、ワールドのフォルダ `user://world` とは別の `user://structures/`。
- mod の JSON（ブロック、アイテム、行動、アニメーション）は変えない。`structures/` フォルダは新しい任意のフォルダで、無い mod は今までどおり読める。
- `ModLoader` の読込順は、既存の順の最後に「構造物テンプレート」を足すだけ。既存の mod に影響しない。
- `ModCheck` の終了コード（0 / 1 / 2）の意味は変えない。
- 新しいファイルは、`LICENSE` の別表で分類を確かめる。`src/`、`tests/`、`docs/`、`tools/` は [ENGINE]、`mods/base/` は [ENGINE]、`mods/demo/` は [GAME]。見本のテンプレートを `mods/demo/structures/` に置くときは [GAME]、`mods/base/structures/` に置くときは [ENGINE]。分類の漏れは `tools/license-check/check.sh` が検出するので、実装の最後に実行する。

**大きさの上限（§5.4 の Decision）**

Decision: 箱の大きさの上限は `x <= 32`、`y <= 16`、`z <= 32`、かつ書かれたセル数（空気を除く）は 4096 以下。 — 32 は 2 チャンク分で、置くときに触るチャンクは回転の向きによらず最大 3x3（9 チャンク）に収まる（`Chunk.SizeXZ = 16`）。再メッシュの対象が小さい範囲に収まり、1 回の操作で処理が重くならない。4096 は、1 回のセル検証と書込みがメインスレッドで一瞬で終わる数として決めた。Y が 16 なのは、建物の高さとして足りる量で、箱の体積（最大 16384）の無駄な検証を抑える。 — 大きすぎる建物は分けて置くしかない。上限が厳しすぎれば、定数を上げるだけで済む（形式は変わらない）。

**この計画の作業規則**

- `src/Core` は Godot の名前空間を参照しない。`tools/ModCheck` も Godot に依存しない。
- `src/Core/Storage/ChunkSerializer.cs` は変更しない（各タスクの最後に `git diff --stat HEAD~1 -- src/Core/Storage/ChunkSerializer.cs` が空であることを確かめる）。
- 識別子は英語、コメントは日本語。各タスクの終わりでコミットする。
- コミットの共通手順: `git add <列挙したファイル>` → `git commit -m "<メッセージ>"`（末尾の帰属行は、実行するセッションの指示どおりに付ける）→ `git push origin ccr-59a6814a-w3dcsv && git push origin HEAD:refs/heads/main`（早送りだけ。強制しない）→ `git ls-remote --heads origin` で作業ブランチと main の先頭が同じコミットであることを確かめる。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`（各ステップに全文を書く）。Godot 層の確認は `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj`（警告 0・エラー 0）と `/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300`。エンジン上の見た目と操作は未実施（NOT RUN）と書く。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も同じコミットへ進める（CLAUDE.md §4）。新しいファイルを足したら `bash tools/license-check/check.sh` が通ること（`src/`、`tests/`、`tools/`、`mods/base/` は [ENGINE] で分類済み）。
- Core テストの数: 基準は 838 件（コミット cf17d6c）。この計画が足すのは各タスクに `[T]` で列挙したテストだけで、合計 173 件。最終の期待値は 838 + 173 = **1011**。Theory は行ごとに 1 件と数える。
- 方向の規則: 北 = -Z、東 = +X。`Facing` は North=0, East=1, South=2, West=3（時計回り）。ブロック名は `^[a-z0-9_]+:[a-z0-9_]+$`。テンプレート名は `[a-z0-9_-]{1,32}`。

## Decisions

- a. **判断:** テンプレートは数値 ID でなくブロック名のまま持つ（`StructureCell.Block` は `string`）。理由: レジストリの登録順に依存せず、mod が外れても読み込みと保存の形が変わらない。間違っていた場合の費用: 置くたびに名前から ID を引く（最大 4096 回の辞書引き。無視できる）。
- b. **判断:** `StructureCell.Facing` は `HasFacing` の形のブロックでは必ず値を持ち、それ以外では必ず null。この不変条件は `StructureNormalizer`（Task 1）が作り、`StructureTemplate.TryCreate` は検査しない（レジストリを知らないため）。理由: 回転は `Facing != null` のセルだけを回せばよく、レジストリを要らなくできる。間違っていた場合の費用: 手で組んだテンプレートが不変条件を破ると、非 `HasFacing` のブロックに向きが残る（`World.SetBlock` が消すので壊れはしない）。
- c. **判断:** 読込結果は 3 種類（`Ok` / `Corrupt` / `Unresolved`）。構造の誤り（JSON の構文、必須項目、型、範囲、上限、重複、`base:air`、`format` の型）は `Corrupt`＝ファイルを `.corrupt-<日時>` へ退避。`format` が 1 以外、未知のブロック名、未知の最上位キーは `Unresolved`＝ファイルを触らず警告して外す。理由: 設計書 §5.7 の分け方どおり。未知のキーを `Unresolved` にしたのは、人が直している最中のファイルを移さないため。間違っていた場合の費用: 誤字のキー（`replacable`）は警告で気付くだけで、置き換え許可が効かない。
- d. **判断:** `StructureTemplate.TryCreate` は 1 セル以上を要求する（空気だけの範囲は保存しない、§5.7）。理由: 検証を 1 か所にする。間違っていた場合の費用: 空のテンプレートを作る手段が無い（欲しくなる場面は想定しない）。
- e. **判断:** 置く規則の検証は、設計書の順（高さ → 未読込 → 置き換え不可 → 未知のブロック名。先頭に大きさ）を「全セルを項目ごとに走査して、最初に失敗した項目の理由を返す」で実装する。`Blocked` の `FailedCount` はその項目で失敗したセルの数。理由: 設計書は「この順に調べ、最初の失敗の理由を返す」とだけ書き、セル順か項目順かを決めていない。項目順にすると理由が回転やセルの並びに依らず決定的になる。間違っていた場合の費用: 理由の優先順位を変えたくなったら 1 か所の入れ替えで済む。
- f. **判断:** テンプレートモードの右クリックは、見ているブロックが行動を持つブロックでも常に「置く」にする（レバーの操作はブロックモードで行う）。理由: 設計書は「テンプレートモードのときだけ右クリックの意味が変わる」とだけ書き、迷う余地を消す。間違っていた場合の費用: モードを切り替える手間（キー `2`）。
- g. **判断:** `--visual-check` の起動では、Main は `user://structures` を読まず・書かず、プレイヤーのテンプレートを空にする（グラフィック設定と同じ扱い）。理由: 台本の `Tab` が最初に選ぶのは常に mod の先頭のテンプレートになり、実行する人のファイルで結果が変わらない。間違っていた場合の費用: 確認用の起動ではプレイヤーのテンプレートを試せない。
- h. **判断:** `StructureLibrary` の識別名の衝突は、先に加えたものを残し、後のものを `false` で返して警告にする。プレイヤー側（`user:`）と mod 側は接頭辞が違うので衝突しない。理由: 設計書は「重複の扱い」を Tests に挙げるだけで内容を決めていない。読込順は固定（mod は名前順）なので結果は毎回同じ。間違っていた場合の費用: 後のものが黙って使えない（警告が出る）。

## Review Focus

プレイヤーが遭う失敗を 5 つ。それぞれ、下のテストが持ち主。実装者の報告ではなく、実行したテストの結果で確かめる。

1. **拒否されたのに途中まで置かれる。** 1 セルでも失敗したら 1 セルも書かず、`SaveDirty` と `MeshDirty` も立たない。Task 3: `Place_RefusesWhenCellBlocked_WritesNothing`、`Place_RefusesUnloadedChunk_WritesNothing`、`Place_RefusalOrder_HeightBeforeChunkBeforeBlocked`。
2. **向きを持たない形に向きが付く／回る。** `HasFacing` でないブロックは向きを持たず、回転しても変わらない。Task 1: `NormalizeCell_DropsFacingOfBlockWithoutFacingShape`。Task 2: `Rotate_LeavesNullFacingNull`。Task 3: `Place_NonFacingBlock_StoresNoFacing`。
3. **チャンク境界で再メッシュ・保存が漏れる。** 2 つ以上のチャンクにまたがる置き方と、境界の隣のチャンクの再メッシュ。Task 3: `Place_StraddlesChunkBoundary_MarksAllChunksDirty`、`Place_AtBoundary_MarksNeighbourChunkMeshDirty`、`Place_FacingSurvivesChunkSerializerRoundTrip`。
4. **壊れたテンプレートのファイルでゲームが止まる／毎回警告する／元のファイルを失う。** プレイヤーのファイルは退避して外す。mod のファイルは触らず外す。ブロック名が未知なだけのファイルは移さない。Task 4: `Parse_StructureInvalid_IsCorrupt`（20 行）。Task 5: `LoadAll_CorruptFile_MovedToCorruptAndSkipped`、`LoadAll_UnknownBlock_FileKeptAndSkippedWithWarning`。Task 6: `LoadMods_BrokenJson_WarnsAndDoesNotMoveFile`。
5. **大きすぎる範囲を取り込む／保存する。** 33 以上の幅、4096 を超えるセル、未読込のチャンクを含む範囲は、保存の前に拒否する。Task 3: `Capture_TooLarge_Refused`、`Capture_MoreThan4096Cells_Refused`、`Capture_UnloadedChunk_Refused`。Task 1: `TryCreate_RejectsMoreThan4096Cells`、`TryCreate_RejectsOversizeBox`（3 行）。

## 共通の道具（テストの土台。Task 3 で作り、以後のタスクが使う）

`tests/Core.Tests/StructureTestKit.cs`（Task 3 で作る。Task 1、2 のテストは自前の最小のレジストリを使う）:

```csharp
internal static class StructureTestKit
{
    // リポジトリ直下の実 mods/ を読んだレジストリ（stone、stairs、glass_pane、lever、grass などが入る）
    public static (BlockRegistry Blocks, BehaviorRegistry Behaviors, string ModsRoot) LoadRealMods();
    // 指定のチャンクだけを空気で足した World（動きの束縛つき。ActiveBehaviorSet も返す）
    public static (World World, ActiveBehaviorSet Active) NewWorld(BlockRegistry blocks, BehaviorRegistry behaviors, params (int cx, int cz)[] chunks);
    // 1 セルだけのテンプレートなど、短く作る補助
    public static StructureTemplate Box(int sx, int sy, int sz, params StructureCell[] cells);
    public static string NewTempDir(); // Path.GetTempPath() の下の一意なフォルダ
}
```

Task 1、2 のテストは `new BlockRegistry()` に `BlockDefinition` を直接登録する（`stone`: 不透明、`stairs`: `Shape` に `HasFacing: true` の `BlockShape`。`FacingStorageTests` の作り方を写す）。

---

### Task 1: テンプレートの型と検証

実装モデル: `haiku`（型、定数、テストの値はすべて下に書いてある。判断は要らない）

**Files:**
- Create: `src/Core/Structures/StructureLimits.cs`
- Create: `src/Core/Structures/StructureTemplate.cs`
- Create: `src/Core/Structures/StructureNames.cs`
- Create: `src/Core/Structures/StructureNormalizer.cs`
- Create: `tests/Core.Tests/StructureTemplateTests.cs`
- Create: `tests/Core.Tests/StructureNamesTests.cs`
- Create: `tests/Core.Tests/StructureNormalizerTests.cs`

**Interfaces:**
- Consumes: `BlockRegistry.TryIdOf(string, out ushort)`、`BlockRegistry.Get(ushort)`、`BlockDefinition.Shape?.HasFacing`、`Facing`。
- Produces（以後のタスクが使う）:

```csharp
namespace SandBox.Core;

public static class StructureLimits
{
    public const int MaxX = 32, MaxY = 16, MaxZ = 32, MaxCells = 4096;
}

/// <summary>セルの座標は箱の最小の角が (0,0,0)。Facing は HasFacing の形のブロックだけ非 null。</summary>
public readonly record struct StructureCell(int X, int Y, int Z, string Block, Facing? Facing);

public readonly record struct StructureSize(int X, int Y, int Z);

public sealed class StructureTemplate
{
    public string? Name { get; }
    public StructureSize Size { get; }
    /// <summary>(Y, Z, X) の昇順に並ぶ。空気は含まない。1 件以上。</summary>
    public IReadOnlyList<StructureCell> Cells { get; }
    /// <summary>置き換えてよいブロック名（既定は空）。</summary>
    public IReadOnlySet<string> Replaceable { get; }

    public static bool TryCreate(string? name, StructureSize size, IEnumerable<StructureCell> cells,
        IEnumerable<string>? replaceable, out StructureTemplate? template, out string error);
}

public static class StructureNames
{
    public static bool IsValidName(string? name);          // ^[a-z0-9_-]{1,32}$
    public static string UserId(string name);              // "user:" + name
    public static string AutoName(DateTime now);           // "structure-yyyyMMdd-HHmmss"
}

public static class StructureNormalizer
{
    /// <summary>
    /// HasFacing でない形の Facing を捨て（warning を返す）、HasFacing の形で Facing が null なら North にする。
    /// ブロック名がレジストリに無いときは null を返し、warning に理由を入れる。
    /// </summary>
    public static StructureCell? NormalizeCell(StructureCell cell, BlockRegistry registry, out string? warning);
}
```

`TryCreate` の失敗（`error` は日本語の 1 行）: 大きさの各要素が 1 未満、`MaxX/MaxY/MaxZ` 超過、セルが 0 件、`MaxCells` 超過、セルが箱の外、同じ座標の重複、ブロック名が `base:air` のセル、`Block` が空文字。

- [ ] **Step 1: テストを書く**（`Passed` 件数の期待値は下の表）。テストの値: 箱 `(3,2,3)`、セルは `new StructureCell(0,0,0,"base:stone",null)` など。4097 セルのテストは箱 `(32,16,32)` に `x = i % 32, z = i / 32 % 32, y = i / 1024` で 4097 個並べる。名前の長い行は `new string('a', 32)` と `new string('a', 33)`。
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `Limits_MatchSpec`: `MaxX=32`、`MaxY=16`、`MaxZ=32`、`MaxCells=4096`。
  - [T] `TryCreate_SortsCellsByYThenZThenX`: 順不同で渡した 3 セルが (Y, Z, X) の昇順になる。
  - [T] `TryCreate_RejectsNonPositiveSize`（3 行）: `(0,1,1)`、`(1,0,1)`、`(1,1,0)` は false。
  - [T] `TryCreate_RejectsOversizeBox`（3 行）: `(33,1,1)`、`(1,17,1)`、`(1,1,33)` は false。
  - [T] `TryCreate_RejectsMoreThan4096Cells`: 4097 セルは false、`error` に「4096」を含む。
  - [T] `TryCreate_RejectsCellOutsideBox`: 箱 `(3,2,3)` にセル `(3,0,0)` は false。
  - [T] `TryCreate_RejectsDuplicateCoordinate`: 同じ座標の 2 セルは false。
  - [T] `TryCreate_RejectsAirBlock`: `base:air` のセルは false。
  - [T] `TryCreate_RejectsZeroCells`: セル 0 件は false（Decision d）。
  - [T] `TryCreate_AcceptsMaximumBox`: 箱 `(32,16,32)` に 1 セルは true。
  - [T] `TryCreate_KeepsNameAndReplaceable`: `name` と `replaceable` が読み取れる。
  - [T] `IsValidName_Accepts`（3 行）: `hut`、`a-b_c1`、32 文字の `a`。
  - [T] `IsValidName_Rejects`（6 行）: 空文字、`A`、`a/b`、`..`、`a.b`、33 文字。
  - [T] `UserId_AddsPrefix`: `UserId("hut") == "user:hut"`。
  - [T] `AutoName_UsesTimestamp`: `new DateTime(2026,12,12,9,30,5)` で `structure-20261212-093005`。
  - [T] `NormalizeCell_DropsFacingOfBlockWithoutFacingShape`: `base:stone` に `Facing.East` を付けると `Facing == null`、`warning` が非 null。
  - [T] `NormalizeCell_DefaultsFacingToNorthForFacingShape`: `base:stairs` で `Facing == null` を渡すと `North`。
  - [T] `NormalizeCell_KeepsGivenFacingForFacingShape`: `base:stairs` に `South` はそのまま、`warning == null`。
  - [T] `NormalizeCell_ReportsUnknownBlockName`: 未登録の名前は null を返し、`warning` に名前を含む。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 型が無いためコンパイルエラー（Failed または Build FAILED）。
- [ ] **Step 3: 実装する。** 上の署名どおり。`AutoName` は `now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)` の前に `structure-` を付ける。`Cells` は `OrderBy(Y).ThenBy(Z).ThenBy(X)` で並べ、配列で持つ。`Replaceable` は `HashSet<string>` を読み取り専用にして持つ。
- [ ] **Step 4: 全件を実行する。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 期待: `Passed! - Failed: 0, Passed: 868`（838 + 30）。
- [ ] **Step 5: 検査とコミット。** `bash tools/license-check/check.sh` が通る。`git diff --stat HEAD -- src/Core/Storage/ChunkSerializer.cs` が空。

- コミット（共通手順）: `git add src/Core/Structures tests/Core.Tests/StructureTemplateTests.cs tests/Core.Tests/StructureNamesTests.cs tests/Core.Tests/StructureNormalizerTests.cs`、メッセージ「feat(core): 構造物テンプレートの型と検証を追加」。

---

### Task 2: 回転

実装モデル: `haiku`（式と期待値は設計書 §5.3 と下の表に全部ある）

**Files:**
- Create: `src/Core/Structures/StructureRotator.cs`
- Create: `tests/Core.Tests/StructureRotatorTests.cs`

**Interfaces:**
- Consumes: Task 1 の `StructureTemplate`、`StructureCell`、`StructureSize`、`TryCreate`。
- Produces:

```csharp
public static class StructureRotator
{
    /// <summary>
    /// 上から見て時計回りに 90 度ずつ quarterTurns 回す（負や 4 以上は mod 4 に直す）。元は書き換えず、新しいテンプレートを返す。
    /// 90 度: (x,y,z) -> (sz-1-z, y, x)、大きさ (sz, sy, sx)。
    /// 180 度: (x,y,z) -> (sx-1-x, y, sz-1-z)。
    /// 270 度: (x,y,z) -> (z, y, sx-1-x)、大きさ (sz, sy, sx)。
    /// Facing が非 null のセルは 1 回につき +1（mod 4）。null は null のまま。
    /// </summary>
    public static StructureTemplate Rotate(StructureTemplate template, int quarterTurns);
}
```

実装の指針: 4 回分の式を 1 回分ずつ繰り返す（90 度を `turns % 4` 回適用）ほうが、180 度と 270 度の式の写し間違いが無い。ただし 3 つの式の結果が上の式と一致することをテストで確かめる。`Name` と `Replaceable` は引き継ぐ。`TryCreate` が失敗したら `InvalidOperationException`（起きない前提）。

- [ ] **Step 1: テストを書く。** 共通の箱は大きさ `(4,2,3)`。角のセルは `(3,1,0)`。期待値の表: 0 回 `(3,1,0)`、1 回 `(2,1,3)`、2 回 `(0,1,2)`、3 回 `(0,1,0)`。大きさの期待値は 0 回 `(4,2,3)`、1 回 `(3,2,4)`、2 回 `(4,2,3)`、3 回 `(3,2,4)`。北向きの検算は大きさ `(3,1,3)`、中心 `(1,0,1)` の北隣 `(1,0,0)` が 1 回で `(2,0,1)`（東隣）になること。
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `Rotate_MapsCornerCell`（4 行）: 0〜3 回で `(3,1,0)` が表の座標になる。
  - [T] `Rotate_SwapsSizeForOddTurns`（4 行）: 0〜3 回の大きさが表のとおり。
  - [T] `Rotate_NorthNeighbourBecomesEast`: 検算の箱で 1 回後 `(2,0,1)`。
  - [T] `Rotate_FourTurnsReturnsOriginalCells`: 4 回（1 回を 4 度適用、と `Rotate(t, 4)` の両方）で元のセルと大きさに戻る。
  - [T] `Rotate_NegativeAndLargeTurnsWrap`: `-1` は 3 回と同じ、`5` は 1 回と同じ。
  - [T] `Rotate_FacingAdvancesByTurns`（4 行）: `(North,1)→East`、`(East,1)→South`、`(West,1)→North`、`(South,3)→East`。
  - [T] `Rotate_LeavesNullFacingNull`: 石（`Facing == null`）は何回回しても null。
  - [T] `Rotate_DoesNotMutateOriginal`: 回した後も元の `Size` と `Cells` が同じ。
  - [T] `Rotate_KeepsAllCellsInsideNewBox`: 0〜3 回のすべてで、全セルが新しい箱の内側。
  - [T] `Rotate_KeepsNameAndReplaceable`: `Name` と `Replaceable` が引き継がれる。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → `StructureRotator` が無いためコンパイルエラー。
- [ ] **Step 3: 実装する。**
- [ ] **Step 4: 全件を実行する。** 同じコマンド → 期待: `Passed: 887`（868 + 19）。
- [ ] **Step 5: 検査とコミット。** license-check が通る。

- コミット（共通手順）: `git add src/Core/Structures/StructureRotator.cs tests/Core.Tests/StructureRotatorTests.cs`、メッセージ「feat(core): 構造物テンプレートの Y 軸回転を追加」。

---

### Task 3: 全部置くか何も置かない（置く規則と範囲の取り込み）

実装モデル: `sonnet`（World との統合。検証の順序、ダーティフラグ、既存の `SetBlock` の規則を読んで判断する。brief には設計書 §5.5 と下の署名を渡す）

**Files:**
- Create: `src/Core/Structures/PlaceResult.cs`
- Create: `src/Core/Structures/StructurePlacer.cs`
- Create: `src/Core/Structures/StructureCapture.cs`
- Create: `tests/Core.Tests/StructureTestKit.cs`
- Create: `tests/Core.Tests/StructurePlacerTests.cs`
- Create: `tests/Core.Tests/StructureCaptureTests.cs`

**Interfaces:**
- Consumes: `World.GetBlock`、`World.GetChunk`、`World.GetFacing`、`World.SetBlock(WorldPos, ushort, Facing)`、`Chunk.Height`、`Chunk.MeshDirty`、`Chunk.SaveDirty`、`BlockRegistry`、Task 1 の型、Task 2 の `StructureRotator`。**境界の再メッシュは `SetBlock` の中の既存の処理に任せる。新しい一括書込みの経路や、ダーティフラグの直接操作は書かない。**
- Produces:

```csharp
public enum PlaceReason { Ok, TooLarge, UnknownBlock, OutOfHeight, ChunkNotLoaded, Blocked }

/// <summary>Ok のとき PlacedCount が置いた数。拒否のとき FirstPos と BlockName が最初に失敗したセル、FailedCount がその項目で失敗した総数。</summary>
public sealed record PlaceResult(PlaceReason Reason, int PlacedCount, WorldPos? FirstPos, string? BlockName, int FailedCount)
{
    public bool IsOk => Reason == PlaceReason.Ok;
    /// <summary>HUD とログ用の日本語 1 行。例: 「置けません: (10, 9, 11) に base:stone があります」</summary>
    public string Describe();
}

public static class StructurePlacer
{
    /// <summary>template を quarterTurns 回して、回転後の最小の角を origin に合わせて置く。</summary>
    public static PlaceResult Place(World world, StructureTemplate template, int quarterTurns, WorldPos origin);
}

public enum CaptureReason { Ok, Empty, TooLarge, OutOfHeight, ChunkNotLoaded }
public sealed record CaptureResult(CaptureReason Reason, StructureTemplate? Template, string Message);

public static class StructureCapture
{
    /// <summary>2 つの角（順不同）を含む箱を取り込む。原点は箱の最小の角。空気は含めない。Facing は HasFacing の形だけ。</summary>
    public static CaptureResult Capture(World world, WorldPos cornerA, WorldPos cornerB, string? name);
}
```

`Place` の手順（§5.5、Decision e）: (0) 回転後の大きさが上限内か（`TooLarge`。通常は `TryCreate` で防がれているので、防御）。(1) 各セルの位置 = `origin` + 回転後の座標。(2) 全セルを項目ごとに走査し、この順で最初に失敗した項目の理由を返す: `OutOfHeight`（`Y < 0 || Y >= Chunk.Height`）→ `ChunkNotLoaded`（`world.GetChunk(pos.Chunk) is null`）→ `Blocked`（元のブロックが空気でなく、そのブロック名も `Replaceable` に無い）→ `UnknownBlock`（パレットの名前がレジストリに無い）。(3) すべて通ったときだけ、セル順に `SetBlock(pos, id, cell.Facing ?? Facing.North)` で書く。拒否の経路では `SetBlock` を 1 回も呼ばない。`Capture` は、箱の各軸の幅が `MaxX/MaxY/MaxZ` 以下か（超えたらセルを読む前に `TooLarge`）、Y が範囲内か（`OutOfHeight`）、箱の全チャンクが読込済みか（`ChunkNotLoaded`）を先に調べ、読んだセル数が 0 なら `Empty`、4096 超なら `TooLarge`。

- [ ] **Step 1: `StructureTestKit.cs` を書く**（上の署名。`LoadRealMods` は `ModLoaderRealDataTests.RealModsRoot` と同じ探し方。`NewWorld` はチャンクを `AddChunk` し、動きを持つブロックの束縛は `Main` と同じく `behaviorByBlock` を作って `world.BindBehaviors` する）。チャンクの `MeshDirty` と `SaveDirty` は、`NewWorld` の最後に全チャンクで `false` に落として、テストが「置いた結果で立ったフラグ」だけを見られるようにする。
- [ ] **Step 2: テストを書く。** 共通の部品: 箱 `(3,2,3)`、石 8 セル + 階段 1 セル（`base:stairs`、Facing = North）。原点は `new WorldPos(4, 10, 4)`（チャンク (0,0) の内側）、境界用の原点は `new WorldPos(14, 10, 4)`（x 14〜16 で、チャンク (0,0) と (1,0) にまたがる）。隣接の確認用の原点は `new WorldPos(0, 10, 4)`（チャンク (-1,0) も読み込んでおく）。
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `Place_WritesAllCellsAtOrigin`: 原点 `(4,10,4)` に置くと全セルのブロック名がレジストリの名前と一致。
  - [T] `Place_ReturnsPlacedCount`: `PlacedCount == 9`。
  - [T] `Place_RefusesWhenCellBlocked_WritesNothing`: 中央のセルの位置に石があると `Blocked`。ほかの 8 セルの位置はすべて空気のまま、チャンクの `SaveDirty` と `MeshDirty` も false のまま。
  - [T] `Place_BlockedDetail_ReportsFirstCellAndCount`: 2 か所に石があるとき `FailedCount == 2`、`FirstPos` は (Y, Z, X) 昇順で先のセルの位置、`BlockName == "base:stone"`。
  - [T] `Place_ReplaceableStoneAllowsPlacement`: `Replaceable = {"base:stone"}` なら同じ配置が `Ok`、石が上書きされる。
  - [T] `Place_ReplaceableDoesNotAllowOtherBlocks`: `Replaceable = {"base:stone"}` でも `base:grass` があると `Blocked`。
  - [T] `Place_RefusesBelowYZero`: 原点 Y = -1 で `OutOfHeight`、何も書かれない。
  - [T] `Place_RefusesAboveTop`: 高さ 2 の箱を Y = `Chunk.Height - 1` に置くと `OutOfHeight`。
  - [T] `Place_RefusesUnloadedChunk_WritesNothing`: 原点 `(14,10,4)` で、チャンク (1,0) だけ未読込にすると `ChunkNotLoaded`。読み込み済みのチャンク (0,0) にも 1 セルも書かれず、`SaveDirty` も false。
  - [T] `Place_RefusesUnknownBlockName`: テンプレートが `base:nope` を持つと `UnknownBlock`。何も書かれない。
  - [T] `Place_RefusalOrder_HeightBeforeChunkBeforeBlocked`: 高さ範囲外のセルと石に当たるセルが同居するとき理由は `OutOfHeight`。未読込のセルと石に当たるセルが同居するとき理由は `ChunkNotLoaded`（Decision e）。
  - [T] `Place_StraddlesChunkBoundary_MarksAllChunksDirty`: 原点 `(14,10,4)`。チャンク (0,0) と (1,0) の `SaveDirty` と `MeshDirty` が true。
  - [T] `Place_AtBoundary_MarksNeighbourChunkMeshDirty`: 原点 `(0,10,4)`。読込済みのチャンク (-1,0) の `MeshDirty` が true（`SaveDirty` は false のまま）。
  - [T] `Place_Rotated_WritesRotatedCellsAndFacing`: 90 度。`Facing.North` の階段が `GetFacing == East`。石の座標が `StructureRotator.Rotate` の結果と一致。
  - [T] `Place_FacingSurvivesChunkSerializerRoundTrip`: 90 度で置いたチャンクを `ChunkSerializer` で書いて読み直し、階段の向きが `East` のまま（既存の保存と読込の呼び方は `FacingStorageTests` を見る）。
  - [T] `Place_NonFacingBlock_StoresNoFacing`: 石の位置で `GetFacing == null`。回転しても null。
  - [T] `Place_BehaviorBlock_RegistersInitialState`: `base:lever` を含むテンプレートを置くと、その位置が `ActiveBehaviorSet` に入り、状態が行動定義の初期状態。
  - [T] `PlaceResult_Describe_BlockedMentionsPositionAndBlock`: 文字列に座標とブロック名を含む。
  - [T] `Capture_ReadsBoxBetweenTwoCorners_AnyOrder`: 角 A、B を入れ替えても同じ `Cells` と `Size`。
  - [T] `Capture_SkipsAirAndUsesMinCornerAsOrigin`: 空気は含まず、最小の角のブロックが `(0,0,0)`。
  - [T] `Capture_StoresFacingOnlyForFacingShapes`: 階段は `Facing` を持ち（`world.GetFacing` の値）、石は null。
  - [T] `Capture_EmptyBox_Refused`: 空気だけの範囲は `Empty`、`Template == null`。
  - [T] `Capture_TooLarge_Refused`（3 行）: X 方向 33、Y 方向 17、Z 方向 33 の範囲は `TooLarge`。
  - [T] `Capture_MoreThan4096Cells_Refused`: 箱 `(17,16,16)` を石で埋めた範囲（4352 セル）は `TooLarge`。
  - [T] `Capture_UnloadedChunk_Refused`: 範囲が未読込チャンクを含むと `ChunkNotLoaded`（読込済みの部分だけを黙って保存しない）。
  - [T] `Capture_OutOfHeight_Refused`: Y = -1 を含む範囲は `OutOfHeight`。
  - [T] `Capture_ThenPlace_RoundTripsContent`: 範囲を取り込み、別の場所へ 0 回転で置くと、元の範囲と全セルが一致する。
- [ ] **Step 3: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → コンパイルエラー。
- [ ] **Step 4: 実装する。**
- [ ] **Step 5: 全件を実行する。** 同じコマンド → 期待: `Passed: 916`（887 + 29）。
- [ ] **Step 6: 検査とコミット。** license-check が通る。`git diff --stat HEAD -- src/Core/World/World.cs src/Core/Storage/ChunkSerializer.cs` が空（`World` は変えない）。

- コミット（共通手順）: `git add src/Core/Structures tests/Core.Tests/StructureTestKit.cs tests/Core.Tests/StructurePlacerTests.cs tests/Core.Tests/StructureCaptureTests.cs`、メッセージ「feat(core): 構造物テンプレートの全部置くか何も置かない置き方と範囲の取り込みを追加」。

---

### Task 4: JSON の読込と書出し

実装モデル: `haiku`（形式、エラーの種類、20 行の表はすべて下にある）

**Files:**
- Create: `src/Core/Structures/StructureTemplateJson.cs`
- Create: `tests/Core.Tests/StructureTemplateJsonTests.cs`

**Interfaces:**
- Consumes: Task 1 の型と `StructureNormalizer`、`JsonPath`（`Prop`、`Index`、`Error`）、`JsonKeys.TryFindUnknown`、`BlockRegistry`。読み方の手本は `src/Core/Mods/ItemJson.cs`（`JsonDocument`、`ValueKind` の検査、`GetString` の例外を捕まえる）。
- Produces:

```csharp
public enum StructureParseKind { Ok, Corrupt, Unresolved }

/// <summary>Ok のとき Template が非 null。Warnings は、向きを捨てたなどの警告（失敗ではない）。Error は Ok 以外の理由（場所つき）。</summary>
public sealed record StructureParseResult(StructureParseKind Kind, StructureTemplate? Template, string Error, IReadOnlyList<string> Warnings);

public static class StructureTemplateJson
{
    public static StructureParseResult Parse(string json, BlockRegistry registry);
    /// <summary>決定的な出力: cells は (Y, Z, X) の昇順、palette は初出の順、f は Facing が非 null のセルだけ。format は 1。インデント 2。</summary>
    public static string Serialize(StructureTemplate template);
}
```

`Parse` の判定順（Decision c）: (1) JSON として読めない、ルートがオブジェクトでない → `Corrupt`。(2) `format` が無い／整数でない → `Corrupt`。整数だが 1 以外 → `Unresolved`。(3) 許可キー `format`、`name`、`size`、`palette`、`cells`、`replaceable` 以外 → `Unresolved`（セルの中の許可キーは `p`、`b`、`f`。セルの中の未知キーも `Unresolved`）。(4) `size`（整数 3 つ、各 1 以上、上限以内）、`palette`（文字列の配列、重複なし、`base:air` なし）、`cells`（1 件以上、4096 以下、`p` は整数 3 つで箱の内側、`b` は範囲内の整数、`f` は north / east / south / west、座標の重複なし）、`name`（文字列）、`replaceable`（文字列の配列）の誤り → `Corrupt`（`Error` は `JsonPath.Error` で `cells[1].p: ...` の形）。(5) パレットのブロック名がレジストリに無い → `Unresolved`（`Error` に「不明なブロック `<名前>`」）。(6) 各セルを `StructureNormalizer.NormalizeCell` に通し、`warning` を `Warnings` に集める。

- [ ] **Step 1: テストを書く。** 基準の JSON `V`（1 行。テストは `V.Replace(old, new)` で壊す）:
  `{"format":1,"name":"hut","size":[3,2,3],"palette":["base:stone","base:stairs","base:glass_pane"],"cells":[{"p":[0,0,0],"b":0},{"p":[1,1,0],"b":1,"f":"south"},{"p":[0,1,1],"b":2}]}`
  レジストリは `base:stone`、`base:stairs`（`HasFacing`）、`base:glass_pane`（`HasFacing` でない）を持つ。`Parse_StructureInvalid_IsCorrupt` の 20 行（`old` → `new`。`V` 全体を置き換える行は「全体」と書く）:

| 行 | old → new | 理由 |
|---|---|---|
| 1 | 全体 → `not json` | 構文 |
| 2 | 全体 → `[]` | ルートが配列 |
| 3 | `"format":1,` → 空 | format 無し |
| 4 | `"format":1` → `"format":"1"` | format が文字列 |
| 5 | `"size":[3,2,3],` → 空 | size 無し |
| 6 | `[3,2,3]` → `[3,2]` | size の長さ |
| 7 | `[3,2,3]` → `[3,"2",3]` | size の型 |
| 8 | `[3,2,3]` → `[3,0,3]` | size が 0 |
| 9 | `[3,2,3]` → `[33,2,3]` | size が上限超過 |
| 10 | `"base:stone","base:stairs"` → `"base:stone","base:stone"` | palette 重複 |
| 11 | `"base:glass_pane"` → `"base:air"` | palette に空気 |
| 12 | `"base:glass_pane"` → `7` | palette の要素が文字列でない |
| 13 | `"p":[1,1,0]` → `"p":[1,2,0]` | 箱の外 |
| 14 | `"p":[1,1,0]` → `"p":[0,0,0]` | 座標の重複 |
| 15 | `"b":2` → `"b":3` | b が範囲外 |
| 16 | `"b":2` → `"b":"2"` | b が文字列 |
| 17 | `"f":"south"` → `"f":"up"` | f の値 |
| 18 | `"f":"south"` → `"f":1` | f の型 |
| 19 | `{"p":[0,1,1],"b":2}` → `{"b":2}` | p 無し |
| 20 | `"cells":[...]` 全体 → `"cells":[]` | セル 0 件 |
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `Parse_ValidTemplate_ReadsAllFields`: `V` が `Ok`、`Name == "hut"`、`Size == (3,2,3)`、3 セル、階段のセルが `South`。
  - [T] `Parse_NameIsOptional`: `"name":"hut",` を消しても `Ok`、`Name == null`。
  - [T] `Parse_FacingOmittedOnFacingShape_DefaultsNorth`: `,"f":"south"` を消すと階段のセルが `North`。
  - [T] `Parse_FacingOnNonFacingBlock_IsDroppedWithWarning`: `{"p":[0,0,0],"b":0}` を `{"p":[0,0,0],"b":0,"f":"east"}` にすると `Ok`、石のセルの `Facing == null`、`Warnings` が 1 件。
  - [T] `Parse_ReplaceableList_IsRead`: `"replaceable":["base:stone"]` を足すと `Replaceable` に入る。
  - [T] `Parse_ReplaceableNotStringArray_IsCorrupt`: `"replaceable":[1]` は `Corrupt`。
  - [T] `Parse_StructureInvalid_IsCorrupt`（20 行）: 上の表の 20 行すべてで `Kind == Corrupt`、`Template == null`、`Error` が空でない。
  - [T] `Parse_UnknownFormat_IsUnresolved`: `"format":2` は `Unresolved`。
  - [T] `Parse_UnknownBlockName_IsUnresolved`: `base:glass_pane` を `base:nope` にすると `Unresolved`、`Error` に `base:nope`。
  - [T] `Parse_UnknownTopLevelKey_IsUnresolved`: `"replacable":[]` を足すと `Unresolved`、`Error` にそのキー名。
  - [T] `Parse_UnknownCellKey_IsUnresolved`: セルに `"x":1` を足すと `Unresolved`。
  - [T] `Parse_TooManyCells_IsCorrupt`: 箱 `[32,16,32]` に 4097 セルを並べた JSON は `Corrupt`。
  - [T] `Parse_ErrorMessageHasJsonPath`: 表の 13 行目の `Error` が `cells[1].p` で始まる。
  - [T] `Serialize_WritesFormat1AndName`: 出力を `JsonDocument` で読むと `format == 1`、`name`、`size`。
  - [T] `Serialize_PaletteInFirstUseOrder`: セルの並びの初出の順にパレットが並び、`base:air` を含まない。
  - [T] `Serialize_WritesFacingOnlyForFacingCells`: 石のセルに `f` が無く、階段のセルに `"f":"south"` がある。
  - [T] `Serialize_IsDeterministic`: 同じテンプレートを 2 回書いた文字列が等しい。
  - [T] `Serialize_RoundTripsToSameTemplate`: `Parse(Serialize(t))` が `Ok` で、`Size`、`Cells`、`Replaceable`、`Name` が等しい。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → コンパイルエラー。
- [ ] **Step 3: 実装する。**
- [ ] **Step 4: 全件を実行する。** 同じコマンド → 期待: `Passed: 953`（916 + 37）。
- [ ] **Step 5: 検査とコミット。**

- コミット（共通手順）: `git add src/Core/Structures/StructureTemplateJson.cs tests/Core.Tests/StructureTemplateJsonTests.cs`、メッセージ「feat(core): 構造物テンプレートの JSON 読込と書出しを追加」。

---

### Task 5: 原子的な保存と壊れたファイルの扱い

実装モデル: `haiku`（`WorldInfoStore` の写し。手順とテストの値は下にある）

**Files:**
- Create: `src/Core/Structures/StructureEntry.cs`
- Create: `src/Core/Structures/StructureStore.cs`
- Create: `tests/Core.Tests/StructureStoreTests.cs`

**Interfaces:**
- Consumes: Task 4 の `StructureTemplateJson`、Task 1 の `StructureNames`、`CorruptFileBackup.TryMove`（internal）、`LoadReport`、`WorldInfoStore.Save` の書き方（`.tmp` に書いて `File.Move(..., overwrite: true)`、失敗なら `.tmp` を消して再スロー）。
- Produces:

```csharp
/// <summary>一覧の 1 件。Id は "user:名前" か "<mod フォルダ名>:名前"。</summary>
public sealed record StructureEntry(string Id, string DisplayName, StructureTemplate Template, bool IsReadOnly);

public sealed class StructureStore
{
    public StructureStore(string directory);
    public string Directory { get; }
    /// <summary>名前が不正なら ArgumentException。一時ファイル経由。失敗時は既存のファイルに触れず例外を投げる。フォルダが無ければ作る。</summary>
    public string Save(string name, StructureTemplate template);   // 書いたファイルのパスを返す
    /// <summary>*.json だけを名前（ファイル名の幹）の ordinal 順に読む。.tmp と .corrupt-* は対象外。</summary>
    public IReadOnlyList<StructureEntry> LoadAll(BlockRegistry registry, LoadReport report, DateTime? now = null);
}
```

`LoadAll` の規則: フォルダが無ければ空。幹が `StructureNames.IsValidName` でないファイルは、警告して外す（移さない）。`Corrupt` → `CorruptFileBackup.TryMove(path, now ?? DateTime.Now)` で移し、警告（移し先、または移せなかった旨、`Error`）を出して外す。`Unresolved` → 移さず、警告して外す。`Ok` → `Warnings` を `report` に転送し、`StructureEntry($"user:{stem}", template.Name ?? $"user:{stem}", template, IsReadOnly: false)`。ファイルを読めない例外（`IOException`、`UnauthorizedAccessException`）は `Corrupt` と同じ扱い。

- [ ] **Step 1: テストを書く。** 各テストは `StructureTestKit.NewTempDir()` の一時フォルダを使い、最後に消す。保存の失敗の再現: 既存の `hut.json` を書いた後、`hut.json.tmp` という**フォルダ**を作ってから `Save("hut", ...)` を呼ぶと `File.WriteAllText` が例外になる（既存の `hut.json` の中身が変わらないことを見る）。壊れたファイルは `hut.json` に `not json` を書く。未知のブロック名のファイルは `StructureTemplateJson.Serialize` の出力の `base:stone` を `base:nope` に置換して作る。
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `Save_WritesJsonFileUnderName`: `Save("hut", t)` が `<dir>/hut.json` を作り、中身が `Serialize(t)` と等しい。
  - [T] `Save_CreatesDirectoryIfMissing`: 存在しない `<tmp>/a/b` を渡しても保存できる。
  - [T] `Save_OverwritesExistingFile`: 2 回目の保存で中身が新しくなる。
  - [T] `Save_LeavesNoTmpFile`: 保存後に `*.tmp` が無い。
  - [T] `Save_FailureKeepsExistingFile`: 上の方法で失敗させると例外が出て、既存の `hut.json` の中身が変わらない。
  - [T] `Save_RejectsInvalidName`（4 行）: `../x`、`A`、空文字、33 文字は `ArgumentException`、ファイルは作られない。
  - [T] `LoadAll_ReadsSavedTemplatesSortedByName`: `b`、`a` の順に保存しても、`user:a`、`user:b` の順で返る。
  - [T] `LoadAll_MissingDirectory_ReturnsEmpty`: 空の一覧、警告なし。
  - [T] `LoadAll_CorruptFile_MovedToCorruptAndSkipped`: `hut.json` が `hut.json.corrupt-<日時>` に移り、一覧に出ず、警告が 1 件。`now` を固定して名前を確かめる。
  - [T] `LoadAll_CorruptFile_NotReportedOnSecondLoad`: 2 回目の `LoadAll` は警告が増えない。
  - [T] `LoadAll_UnknownBlock_FileKeptAndSkippedWithWarning`: ファイルは元の場所に残り、一覧に出ず、警告に `base:nope`。
  - [T] `LoadAll_IgnoresTmpAndCorruptFiles`: `x.json.tmp` と `x.json.corrupt-20261212000000` があっても読まれず、警告も出ない。
  - [T] `LoadAll_InvalidFileName_SkippedWithWarningAndKept`: `Bad Name.json` は読み飛ばされ、ファイルは残り、警告が 1 件。
  - [T] `LoadAll_EntryIdIsUserPrefixedStem`: `Id == "user:hut"`、`IsReadOnly == false`。
  - [T] `LoadAll_ForwardsParseWarnings`: 石に `f` が書かれたファイルの警告が `report` に入る。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → コンパイルエラー。
- [ ] **Step 3: 実装する。**
- [ ] **Step 4: 全件を実行する。** 同じコマンド → 期待: `Passed: 971`（953 + 18）。
- [ ] **Step 5: 検査とコミット。**

- コミット（共通手順）: `git add src/Core/Structures/StructureEntry.cs src/Core/Structures/StructureStore.cs tests/Core.Tests/StructureStoreTests.cs`、メッセージ「feat(core): 構造物テンプレートの原子的な保存と壊れたファイルの退避を追加」。

---

### Task 6: mod の読込と ModCheck

実装モデル: `sonnet`（`ModLoader` の読込順への統合と、複数の警告の分類。既存の 3 つのコンストラクタを壊さない判断が要る）

**Files:**
- Create: `src/Core/Structures/StructureLibrary.cs`
- Modify: `src/Core/Mods/ModLoader.cs`（`structures` の読込を最後に足す。コンストラクタは 1 つ足す）
- Create: `tests/Core.Tests/StructureLibraryTests.cs`
- Create: `tests/Core.Tests/ModLoaderStructureTests.cs`
- Create: `tests/Core.Tests/TestData/mods_structures/sample/blocks/stone.json`、`.../structures/hut.json`（警告なしの見本。`mods_gimmicks/sample` の blocks を手本にする）
- Create: `tests/Core.Tests/TestData/mods_bad_structure/sample/blocks/stone.json`、`.../structures/broken.json`（`not json`）、`.../structures/nope.json`（未知のブロック名）
- Modify: `tests/Core.Tests/ModCheckTests.cs`（2 件を足す）

**Interfaces:**
- Consumes: Task 4 の `StructureTemplateJson.Parse`、Task 5 の `StructureEntry`、`StructureNames`、`ModLoader` の `JsonFiles`、`ReadFile`、`_report`（既存の private 補助）。
- Produces:

```csharp
public sealed class StructureLibrary
{
    /// <summary>プレイヤーのテンプレート（名前順）、続いて mod（mod 名、名前の順）。呼び出しごとに同じ順。</summary>
    public IReadOnlyList<StructureEntry> Entries { get; }
    /// <summary>識別名が既にあれば false（Decision h）。</summary>
    public bool AddMod(StructureEntry entry);
    /// <summary>プレイヤー側の全件を置き換える（Task 7 が使う）。</summary>
    public void SetPlayer(IEnumerable<StructureEntry> entries);
    public bool TryGet(string id, out StructureEntry entry);
}

// ModLoader に足すもの
public StructureLibrary Structures { get; }
public ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report, BehaviorRegistry behaviors, AnimationRegistry animations, StructureLibrary structures);
// 既存の 3 つのコンストラクタは、内部で new StructureLibrary() を使い、今までどおり動く。
```

`LoadMods` の読込順は、既存の最後（アイテムの後）に `foreach (var mod in mods) LoadStructures(mod, Path.Combine(mod, "structures"))` を足す。識別名は `<mod フォルダ名>:<ファイル名の幹>`。幹が `StructureNames.IsValidName` でなければ警告して読み飛ばす。`Corrupt` と `Unresolved` はどちらも「`<ファイル>: <Error>`（ブロック名が未知のときは `不明なブロック <名前>: テンプレート <識別名> を読み飛ばします`）」を警告にして読み飛ばす。**mod のファイルは移さない。** `AddMod` が `false` なら「識別名が重複しています」を警告にする。`IsReadOnly = true`。

- [ ] **Step 1: テストを書く。** `ModLoaderStructureTests` は一時の mods フォルダを作り、`blocks/stone.json`（`{"id":"base:stone","opaque":true,"color":[128,128,128]}` の形。実在の `mods/base/blocks/stone.json` の写しでよい）と `structures/*.json` を置く。
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `Entries_OrdersPlayerByNameThenModsByModThenName`: `user:b`、`user:a`、`zmod:x`、`amod:y`、`amod:a` を適当な順に加え、`user:a`、`user:b`、`amod:a`、`amod:y`、`zmod:x`。
  - [T] `AddMod_DuplicateId_ReturnsFalse`: 同じ識別名の 2 回目は false で、一覧に 1 件だけ。
  - [T] `TryGet_FindsById`: 加えた識別名を引ける。無い名前は false。
  - [T] `SetPlayer_ReplacesPreviousPlayerEntries`: 2 回呼ぶと 2 回目の内容だけが残り、mod の分は残る。
  - [T] `LoadMods_ModWithoutStructuresFolder_LoadsAsBefore`: `structures/` が無い mod は警告なしで、`Structures.Entries` が空。
  - [T] `LoadMods_ValidTemplate_AddsEntryWithModPrefixedId`: mod フォルダ `sample` の `hut.json` が `sample:hut`。
  - [T] `LoadMods_UnknownBlock_WarnsAndSkips`: 警告に「不明なブロック」と `sample:nope_house`、一覧に出ない。
  - [T] `LoadMods_BrokenJson_WarnsAndDoesNotMoveFile`: 警告が 1 件、ファイルは元の場所のまま（`.corrupt-` が増えない）。
  - [T] `LoadMods_BaseAirInPalette_Warns`: パレットに `base:air` があるファイルは警告して読み飛ばす。
  - [T] `LoadMods_TooLarge_Warns`: `size` が `[33,1,1]` のファイルは警告して読み飛ばす。
  - [T] `LoadMods_InvalidFileName_Warns`: `Bad Name.json` は警告して読み飛ばす。
  - [T] `LoadMods_TemplateMayUseBlockFromLaterMod`: 名前順で先の mod `a` のテンプレートが、後の mod `b` のブロックを使っていても読める（ブロックの登録の後に読むため）。
  - [T] `LoadMods_OldConstructors_ExposeEmptyStructures`: 3 引数のコンストラクタでも `Structures` は非 null で空。
  - [T] `LoadMods_ModEntriesAreReadOnly`: mod のエントリの `IsReadOnly == true`。
  - [T] `Run_BrokenStructure_ReturnsOneAndPrintsBoth`（ModCheckTests）: `mods_bad_structure` で終了コード 1、`broken.json` と `nope.json` の警告行、最終行が `警告 2 件`。
  - [T] `Run_CleanStructure_ReturnsZero`（ModCheckTests）: `mods_structures` で終了コード 0、`問題はありません`。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → コンパイルエラー。
- [ ] **Step 3: 実装する。** `ModCheck`（`tools/ModCheck/ModCheckRunner.cs`）は変更しない。`ModLoader` が `LoadReport` に警告を足すだけで、終了コード 0 / 1 / 2 の意味はそのまま。
- [ ] **Step 4: 全件を実行する。** 同じコマンド → 期待: `Passed: 987`（971 + 16）。既存の `ModLoader*` と `ModCheck*` のテストが全部通ること。
- [ ] **Step 5: ModCheck を手で走らせる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- tests/Core.Tests/TestData/mods_bad_structure; echo "exit=$?"` → 警告 2 件と `exit=1`。`... -- tests/Core.Tests/TestData/mods_structures; echo "exit=$?"` → `問題はありません` と `exit=0`。
- [ ] **Step 6: 検査とコミット。** license-check が通る。

- コミット（共通手順）: `git add src/Core/Structures/StructureLibrary.cs src/Core/Mods/ModLoader.cs tests/Core.Tests`、メッセージ「feat(core): mod の構造物テンプレートの読込と ModCheck への統合を追加」。

---

### Task 7: プレイヤーのテンプレートの一覧

実装モデル: `haiku`（`StructureStore` と `StructureLibrary` をつなぐだけ。署名とテストの値は下にある）

**Files:**
- Modify: `src/Core/Structures/StructureLibrary.cs`（`RefreshPlayer` を足す）
- Create: `tests/Core.Tests/StructureLibraryPlayerTests.cs`

**Interfaces:**
- Consumes: Task 5 の `StructureStore.LoadAll`、Task 6 の `StructureLibrary.SetPlayer`。保存先の場所は Godot 層が `ProjectSettings.GlobalizePath("user://structures")` で解決して `StructureStore` のコンストラクタに渡す。Core は渡された**フォルダの文字列**しか知らない（`Godot` を参照しない）。
- Produces:

```csharp
// StructureLibrary に足す
/// <summary>store を読み直し、プレイヤー側の一覧を置き換える。mod 側は変えない。警告は report へ。</summary>
public void RefreshPlayer(StructureStore store, BlockRegistry registry, LoadReport report, DateTime? now = null);
```

- [ ] **Step 1: テストを書く。** 一時フォルダに `StructureStore` を作り、`store.Save` で保存してから `RefreshPlayer` を呼ぶ。mod 側は `AddMod` で 1 件（`base:hut`）を足しておく。
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `RefreshPlayer_ListsSavedTemplates`: `store.Save` した 2 件が `user:` の識別名で `Entries` に入る。
  - [T] `RefreshPlayer_SeesNewlySavedFileAfterRefresh`: 最初の `RefreshPlayer` の後に保存し、もう一度呼ぶと増える。
  - [T] `RefreshPlayer_MissingDirectory_LeavesOnlyModEntries`: フォルダが無くても例外なし、mod の 1 件だけ。
  - [T] `RefreshPlayer_KeepsModEntries`: 何度呼んでも mod のエントリが消えない。並びはプレイヤー、mod の順。
  - [T] `RefreshPlayer_CorruptFile_WarnsAndAddsNothing`: 壊れたファイルは警告 1 件、一覧に出ない。
  - [T] `Entries_SameStemFromPlayerAndMod_BothListed`: `user:hut` と `base:hut` が両方ある。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → コンパイルエラー。
- [ ] **Step 3: 実装する。**
- [ ] **Step 4: 全件を実行する。** 同じコマンド → 期待: `Passed: 993`（987 + 6）。
- [ ] **Step 5: 検査とコミット。**

- コミット（共通手順）: `git add src/Core/Structures/StructureLibrary.cs tests/Core.Tests/StructureLibraryPlayerTests.cs`、メッセージ「feat(core): プレイヤーの構造物テンプレートを一覧へ読み込む処理を追加」。

---

### Task 8: Godot 層（キー 2 / Tab / R / 右クリック / キー 3）

実装モデル: `sonnet`（`Main` と `PlayerController` の両方に触り、既存の入力の型と置く位置の計算を共有する。判断が要る）

**Files:**
- Create: `src/Core/Structures/StructureSelection.cs`
- Create: `tests/Core.Tests/StructureSelectionTests.cs`
- Modify: `src/Godot/PlayerController.cs`
- Modify: `src/Godot/Main.cs`

**Interfaces:**
- Consumes: Task 3 の `StructurePlacer.Place`、`StructureCapture.Capture`、Task 5 の `StructureStore.Save`、Task 6、7 の `StructureLibrary`（`Entries`、`RefreshPlayer`）、`StructureNames.AutoName`、既存の `GraphicsHud.ShowMessage`、`RaycastLook`、`EditBlock` の置く位置の計算。
- Produces（Core。Godot 非依存で、状態の遷移をテストする）:

```csharp
public sealed class StructureSelection
{
    public bool Active { get; }                 // テンプレートモードか
    public int Index { get; }                   // 一覧の中の位置。一覧が空なら -1
    public int QuarterTurns { get; }            // 0〜3
    public WorldPos? CornerA { get; }
    public void ToggleMode();                   // 切り替えで CornerA を捨てる
    public void Cycle(int entryCount);          // Tab。entryCount が 0 なら Index = -1。それ以外は (Index + 1) % entryCount
    public void Rotate();                       // R。0 → 1 → 2 → 3 → 0
    /// <summary>キー 3。1 回目は角 A を覚えて null を返す。2 回目は (A, B) を返して CornerA を捨てる。3 回目以降は 1 回目に戻る。</summary>
    public (WorldPos A, WorldPos B)? PushCorner(WorldPos p);
    public StructureEntry? Selected(IReadOnlyList<StructureEntry> entries);   // Index が範囲外なら null
    /// <summary>HUD の 1 行。例: 「構造物: base:cottage（90度）」。一覧が空なら「構造物: なし」。</summary>
    public string Describe(IReadOnlyList<StructureEntry> entries);
}
```

Godot 層の変更（薄く保つ。置く規則と回転の計算は書かない）:

1. `PlayerController`: `SetupStructures(StructureLibrary library, StructureStore? store, BlockRegistry registry, Action<string> showMessage)` を足す。`_UnhandledInput` に `Key2`（`StructureSelection.ToggleMode`、HUD に「構造物モード: オン/オフ」）、`Tab`（モード中だけ `Cycle` と `Describe`）、`R`（モード中だけ `Rotate` と `Describe`）、`Key3`（モード中だけ。`RaycastLook()` の `Block` を `PushCorner`。2 回目で `StructureCapture.Capture` → 成功なら `store.Save(StructureNames.AutoName(DateTime.Now), template)` → `library.RefreshPlayer(...)`、結果は `showMessage`。例外は `try/catch` で捕まえて HUD とログに出す）を足す。
2. 右クリック: モード中は `EditBlock(place: true)` の代わりに `PlaceStructure()`（Decision f）。置く位置は `EditBlock` と同じ `h.Adjacent`（同じガード: `h.Adjacent == h.Block` なら置かない）。この計算は `PlaceTarget()` という private 関数へ**抜き出して共有する**。`StructurePlacer.Place(_world, entry.Template, selection.QuarterTurns, target)` を呼び、`result.IsOk` でなければ `result.Describe()` を HUD とログへ。`SetBlock` の例外は呼び出し側で捕まえてログに出す（設計書 §5.5）。左クリック（壊す）は変えない。
3. `Main`: 一覧を作り、`ModLoader` のコンストラクタ（Task 6）に渡して `Structures` を得る。`new StructureStore(ProjectSettings.GlobalizePath("user://structures"))` を作り、`library.RefreshPlayer(store, _registry, report)`。警告は既存の `report.Warnings` の `GD.PushWarning` ループに乗せる（`RefreshPlayer` は `LoadMods` の後に呼び、警告の転送ループはその後に置く）。`--visual-check` の起動では store を null にし、`RefreshPlayer` を呼ばない（Decision g）。HUD への出力は既存の `_hud.ShowMessage` を `Action<string>` として渡す（`_hud` は `SetupGraphics` の後に作られるので、その後に `SetupStructures` を呼ぶ）。

- [ ] **Step 1: `StructureSelectionTests` を書く。**
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `Toggle_FlipsActive`: 初期は false。2 回呼ぶと元に戻る。
  - [T] `Cycle_WrapsThroughEntries`: 件数 3 で 0 → 1 → 2 → 0。初回の `Cycle` は `Index == 0`。
  - [T] `Cycle_WithNoEntries_IndexIsMinusOne`: 件数 0 で `Index == -1`。
  - [T] `Rotate_CyclesZeroToThreeAndBack`: 0 → 1 → 2 → 3 → 0。
  - [T] `Selected_ReturnsNullWhenIndexOutOfRange`: 一覧が縮んで `Index` が範囲外のとき null。範囲内ならそのエントリ。
  - [T] `PushCorner_FirstSetsAAndSecondReturnsBox`: 1 回目は null で `CornerA` が入る。2 回目は `(A, B)` を返し、`CornerA` は null。
  - [T] `PushCorner_ThirdStartsOver`: 3 回目は null で、`CornerA` が 3 回目の位置。
  - [T] `ToggleMode_ClearsPendingCorner`: 角 A の後にモードを 2 回切り替えると `CornerA == null`。
  - [T] `Describe_ShowsNameAndDegrees`: 回転 1 回で `構造物: base:cottage（90度）`。一覧が空なら `構造物: なし`。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → コンパイルエラー。
- [ ] **Step 3: `StructureSelection` を実装し、全件を実行する。** 同じコマンド → 期待: `Passed: 1002`（993 + 9）。
- [ ] **Step 4: Godot 層を実装する。**
- [ ] **Step 5: ビルドとヘッドレス起動。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 警告 0・エラー 0。`/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --quit-after 300` → 例外なしで終了。ここまでで確かめたのは**ビルドと起動だけ**。キー操作、置いたときの見た目は未実施（NOT RUN）と報告に書く。
- [ ] **Step 6: 検査とコミット。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` が `Passed: 1002`。license-check が通る。

- コミット（共通手順）: `git add src/Core/Structures/StructureSelection.cs tests/Core.Tests/StructureSelectionTests.cs src/Godot/PlayerController.cs src/Godot/Main.cs`、メッセージ「feat(godot): 構造物テンプレートのモード切替、選択、回転、置く、保存の操作を追加」。

---

### Task 9: 実データのテストと visual-check の台本

実装モデル: `haiku`（見本の JSON、台本の JSON、期待する座標はすべて下にある。座標は設計書の式で手計算済み）

**Files:**
- Create: `mods/base/structures/cottage.json`（[ENGINE]）
- Create: `tests/visual/scenarios/structure.json`
- Create: `tests/visual/scenarios/structure-refused.json`
- Create: `tests/Core.Tests/StructureRealDataTests.cs`

**Interfaces:**
- Consumes: Task 3 の `StructureTestKit`、Task 6 の `ModLoader.Structures`、`ScenarioJson.Parse`、`ModCheckRunner.Run`。
- Produces: 実 mod の見本 `base:cottage`、台本 2 本。

`mods/base/structures/cottage.json`（箱 `(4,2,3)`、8 セル）:

```json
{
  "format": 1,
  "name": "小さな小屋",
  "size": [4, 2, 3],
  "palette": ["base:stone", "base:stairs", "base:glass_pane"],
  "cells": [
    { "p": [0, 0, 0], "b": 0 }, { "p": [1, 0, 0], "b": 0 },
    { "p": [2, 0, 0], "b": 0 }, { "p": [3, 0, 0], "b": 0 },
    { "p": [0, 0, 2], "b": 0 }, { "p": [3, 0, 2], "b": 0 },
    { "p": [3, 1, 0], "b": 1, "f": "south" },
    { "p": [0, 1, 1], "b": 2 }
  ]
}
```

90 度（`sz = 3`、`(x,y,z) -> (2 - z, y, x)`）で原点 `(8, 9, 9)` に置くと、期待するワールド座標は次の 8 つ。石: `(10,9,9)`、`(10,9,10)`、`(10,9,11)`、`(10,9,12)`、`(8,9,9)`、`(8,9,12)`。階段（Facing = East）: `(10,10,12)`。ガラス板: `(9,10,9)`。

台本 `structure.json`（地面は `y = 8` まで。`Main.SurfaceY = 8`）: 目印の石を `[8,9,8]` に置き、プレイヤーを `[8.5, 10.5, 16.5]`、`yaw 0`、`pitch -5` にして北向きに見る。右クリックの当たりは目印の石の南面で、置く基準は `Adjacent = (8,9,9)`。手順: `{"key":"2"}`、`{"key":"Tab"}`、`{"key":"r"}`、`{"click":"right"}`、スナップ `01-placed`（`within_seconds` 3）で上の 8 座標を `block_at` で確かめる（`base:stone` が 6、`base:stairs` が 1、`base:glass_pane` が 1）。先頭のスナップ `00-start` で `look_block` が `base:stone` であること、`block_at (8,9,9)` が `base:air` であることを確かめる。キー名は `tools/visual-check/run.sh` が `xdotool key` に渡す（`2`、`Tab`、`r`）。`Tab` が最初に選ぶのは mod の先頭のテンプレートで、`--visual-check` ではプレイヤー側が空（Decision g）なので `base:cottage` になる。ほかの mod が `structures/` を足したら、台本の `Tab` の回数を合わせる。

台本 `structure-refused.json`: 同じ設定に、ブロッカーの石を `[10,9,11]` に足す（回転 90 度の小屋のセルと重なる）。手順は同じ。スナップ `01-refused` で、`block_at (10,9,11)` が `base:stone` のまま、`(8,9,9)` と `(10,10,12)` と `(9,10,9)` が `base:air` であること（何も置かれていない）。

- [ ] **Step 1: テストを書く。** 実 mod は `StructureTestKit.LoadRealMods`（`ModLoader` の `Structures` を返すよう、このタスクで `LoadRealMods` から `StructureLibrary` も取れるようにしてよい。既存のテストの署名は変えない）。
  テスト（`[T]` の行が 1 件ずつ。Theory は行数）:

  - [T] `RealMods_StructuresLoadWithoutWarnings`: 実 `mods/` を `ModLoader` で読んで `report.Warnings` が空。
  - [T] `RealMods_CottageEntryIsBaseCottage`: `Structures.TryGet("base:cottage")` が true、8 セル、大きさ `(4,2,3)`、`IsReadOnly`。
  - [T] `RealMods_CottagePlacesAtOriginUnrotated`: 原点 `(4,9,4)` に 0 回転で置くと、`(4,9,4)` から `(7,9,4)` が石、`(7,10,4)` が階段（South）、`(4,10,5)` がガラス板、`PlacedCount == 8`。
  - [T] `RealMods_CottageRotated90_SnapsMinCornerToOrigin`: 原点 `(8,9,9)`、90 度で、上の 8 座標のブロック名が一致。回転後の最小の角 `(8,9,9)` に石がある。
  - [T] `RealMods_CottageRotated90_StairFacesEast`: `(10,10,12)` の `GetFacing == East`。
  - [T] `RealMods_CottageBlockedByStone_RefusesWithoutChange`: `(10,9,11)` に石を置いてから 90 度で置くと `Blocked`、8 座標のうち石の位置以外はすべて空気のまま。
  - [T] `Scenario_Structure_Parses`（2 行）: `structure.json`、`structure-refused.json` が `ScenarioJson.Parse` で `error` なしに読める。
  - [T] `ModCheck_RealMods_ReturnsZero`: 実 `mods/` で `ModCheckRunner.Run` が 0。
- [ ] **Step 2: 失敗を確かめる。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 見本のファイルと台本がまだ無いので `StructureRealDataTests` が失敗する。
- [ ] **Step 3: 見本と台本を足す。**
- [ ] **Step 4: 全件を実行する。** 同じコマンド → 期待: `Passed: 1011`（1002 + 9）。
- [ ] **Step 5: ModCheck と license-check。** `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- mods; echo "exit=$?"` → `問題はありません` と `exit=0`。`bash tools/license-check/check.sh` が通る。`git diff --stat HEAD~9 -- src/Core/Storage/ChunkSerializer.cs` が空。
- [ ] **Step 6: エンジン上の確認の記録。** `tests/visual/scenarios/structure.json` と `structure-refused.json` は、画面が要るので実行しない場合は**未実施（NOT RUN）**と最終報告に書く。実行できた場合は、保存された画像を実際に開いて、(a) 建物が地面に接している、(b) 階段の向きが東、(c) 拒否の台本で何も置かれていない、を確かめてから「確認した」と書く（CLAUDE.md §5、§8）。
- [ ] **Step 7: コミット。**

- コミット（共通手順）: `git add mods/base/structures tests/visual/scenarios/structure.json tests/visual/scenarios/structure-refused.json tests/Core.Tests/StructureRealDataTests.cs tests/Core.Tests/StructureTestKit.cs`、メッセージ「feat(mods): 見本の構造物テンプレートと visual-check の台本を追加」。

---

## 計画の完了後（最終報告に書くこと）

- 台帳（`.superpowers/sdd/2026-12-12-structure-templates/progress.md`）の判断（Ruling）をすべて最終メッセージにまとめてから、ワークスペースを削除する（CLAUDE.md §3）。
- 最終の Core テスト数は **1011** 件のはず。実際に実行した数を書く。
- 未実施（NOT RUN）: Godot エディタでの操作（キー 2 / Tab / R / 右クリック / キー 3）、visual-check の台本 2 本、見た目の確認。
- 設計書 §9 の「回転の式の検算」は、Task 2 の `Rotate_NorthNeighbourBecomesEast` と 4 回の表で、コードの上でも確かめられた（実行後に更新する）。
