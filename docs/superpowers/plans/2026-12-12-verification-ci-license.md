# 実入力での見た目確認・CI・ライセンス Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** (A) エンジンと開発者ツールは自由に使え、ゲーム内容の複製・配布・販売だけを禁じる LICENSE を発行し、パスの分類漏れを機械で止める。(B) 仮想ディスプレイ上の Godot に `xdotool` で実際のキー・マウスを送り、スクリーンショットを撮り、ゲームの状態を検査して JSON に書く仕組みを作る（台本は JSON、実行は `tools/visual-check/run.sh` 1 本）。(C) ビルド、テスト、mod 検証、見た目確認、ライセンス分類の確認を GitHub Actions で回す。

**Architecture:** 台本の型・読込・検査の評価・結果 JSON・コマンドライン引数の解釈は Core（`src/Core/Verification/`）に置き、Godot 無しで xUnit でテストする。Godot 層は `VisualCheckHarness`（子ノード）が、(1) 開始時の `setup`（ブロックの設置と視点）、(2) `<出力先>/cmd/<番号>` ファイルの合図で、検査と `<名前>.png` の保存、(3) `cmd/finish` で `result.json` を書いて終了、を行う。入力はシェルのドライバが `xdotool` で送る。`--visual-check` 引数が無ければ `Main` は何も足さない。CI は 5 ジョブ。

**Tech Stack:** C# (.NET 8)、System.Text.Json、xUnit、Godot 4.3 (.NET)、bash、jq、xvfb、xdotool、ImageMagick（`import`）、GitHub Actions

**Spec:** `docs/superpowers/specs/2026-12-12-verification-ci-license-design.md`

## Global Constraints

- **既存のテスト（`tests/Core.Tests`、計画の開始時点で 396 件）を壊さない。** 件数は減らさない（新しいテストを足すだけ）。各タスクの終わりに全件を実行する。
- **ゲームの挙動は変えない。** 確認用の仕組みは、ユーザー引数 `--visual-check` がある時だけ動く。引数が無いとき `Main` / `PlayerController` の動作は今と同じ（`PlayerController` の変更は、読出しの追加と `EditBlock` から視線の探索を取り出す純粋な整理だけ）。
- `src/Core` は Godot の名前空間を参照しない。`tools/` も Godot に依存しない。`SandBoxGame.csproj` は `tools/**` と `tests/**` を除外したまま。
- 識別子は英語、コメントは日本語。各タスクの終わりでコミットする。
- テストの実行コマンドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`（各ステップに全文を書く）。Godot 層のビルドは `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。
- 作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに `git push origin ccr-59a6814a-w3dcsv` と `git push origin ccr-59a6814a-w3dcsv:refs/heads/main`（CLAUDE.md §4）。強制 push はしない。PR は作らない。push の失敗は、間隔を空けて 4 回まで再試行する。
- 報告では、実行していないものを確認済みと書かない。GitHub Actions 上の実行は NOT RUN。実装者の報告は、コマンドを自分で再実行して確かめてから台帳に写す（CLAUDE.md §5）。
- 台帳は `.superpowers/sdd/verification-ci-license/progress.md`（git 管理外）。判断は `Ruling: <決めたこと> — <理由> — <間違っていた場合の費用>` の形で書く。

## Decisions

- a. **判断:** 境界はパスで切る。エンジン（自由）= `src/`、`tests/`、`tools/`、`scenes/`、`docs/`、`.github/`、`SandBoxGame.csproj`、`project.godot`、`CLAUDE.md`、`LICENSE`、`.gitignore`、`mods/base/`。ゲーム内容（禁止）= `mods/demo/`、`assets/`、今後の `mods/<base 以外>/`。理由: `mods/base/` は地形生成が直接参照する標準ブロックで、無いとエンジンが起動しない。`scenes/` は起動用シーンだけ。間違っていた場合の費用: 今のゲーム内容が `mods/demo/` だけで小さい（設計書の未決事項 1）。
- b. **判断:** LICENSE は独自の文面（MIT 等は使わない）。法務確認の有無は LICENSE には書かず、この計画の「確認できなかったこと」に書く。README は作らない（無い）。LICENSE への参照は `CLAUDE.md` に 1 項目だけ足す。
- c. **判断:** 分類は LICENSE の別表（`[ENGINE] <パス>` / `[GAME] <パス>` の行）に置き、`tools/license-check/check.sh` が `git ls-files` の全パスを最長一致で分類できることを確かめる。理由: 新しいファイルが区分を持たないまま入るのを CI で止める。
- d. **判断:** 実入力は `xdotool`、画面の保存と検査は Godot 側（`Viewport` から保存）、ドライバと Godot の同期はファイル（`cmd/<番号>`、`done/<番号>`、`ready`）。理由: 実入力の経路を通しつつ、検査を同じフレームの値で行える。
- e. **判断:** 台本は `{ "name", "setup", "steps" }`。`steps` の要素は `{"key": "1"}`（任意で `"hold_seconds"`）、`{"click": "left"|"right"}`、`{"wait": 秒}`、`{"snap": "名前", "expect": [...], "within_seconds": 秒}`。検査は `selected_block`、`look_block`、`block_at`、`state_at`。未知のキーは台本ごと失敗（既存の JSON と同じ方針）。
- f. **判断:** `BehaviorEngine.CurrentStateName(WorldPos)` を足す（読出しのみ）。理由: ドアの状態（`closed` / `open`）を状態の検査で見る。
- g. **判断:** スクリーンショットと `result.json` は `tests/visual/out/`（`.gitignore` に追加、git に入れない）。CI ではアーティファクト。
- h. **判断:** 画像のピクセル比較はしない（ドライバや文字の違いで壊れやすい）。取得と状態の検査だけ。将来の拡張の余地: Mesa を固定したコンテナを CI に用意すれば、`snap` の結果に画像の差分の閾値を足せる。
- i. **判断:** `godot-build` ジョブは Godot の実体を取得しない（`Godot.NET.Sdk` は NuGet から入る）。Godot の取得は `visual-check` だけ。取得先は `https://github.com/godotengine/godot/releases/download/4.3-stable/Godot_v4.3-stable_mono_linux_x86_64.zip`（HTTP 200 を確認済み。zip の中身は未確認で、CI の展開手順は Task 7 で `unzip -l` により確かめる）。
- j. **判断:** `run.sh` の終了コード: 0 = すべて合格、1 = 検査の失敗、2 = 道具・引数の不足、3 = タイムアウトまたは Godot の異常終了。CI はこの終了コードで失敗する。
- k. **判断:** 検査は `within_seconds`（既定 0）の間、毎フレーム再試行し、合格するか時間切れで結果を確定する。理由: ドアの開閉は 1 秒ほどかかり、固定の `wait` だけでは不安定。

## Review Focus

1. LICENSE の 2 つの部分（エンジン = 条件なしで、ゲームの販売も含めて許可、ゲーム内容 = 同じゲームの複製・配布・販売を禁止）が文面で矛盾しないこと。別表と `check.sh` の整合。Task 1、2。
2. `--visual-check` が無いとき、ゲームの挙動が 1 つも変わらないこと。Task 5。
3. 検査の評価が Godot 無しの単体テストで固定されていること（合格・不合格・未知のキー・時間切れ）。Task 3、4。
4. 実入力が本物であること（`xdotool` 経由で、Godot の `_UnhandledInput` を通る。`ParseInputEvent` ではない）。Task 6。
5. CI の各コマンドが、ローカルで同じ形で実行されていること。Task 7、8。

### Task 1: LICENSE を発行する

実装モデル: `sonnet`（文面の設計と、条項の整合の判断が要る。下の文面を土台に、矛盾があれば直す）

**Files:**
- Create: `LICENSE`
- Modify: `CLAUDE.md`（末尾に「## 6. ライセンス」を 1 項目だけ足す）

**Interfaces:**
- Produces: LICENSE の別表。形式は 1 行 1 エントリで、`[ENGINE] <パス>` または `[GAME] <パス>`。パスの末尾が `/` ならフォルダ以下すべて、`/` が無ければそのファイルだけ。Task 2 の `check.sh` がこの行を読む。別表は `## 別表` の見出しの後に置き、その行以外で `[ENGINE]` / `[GAME]` を行頭に書かない。

- [ ] **Step 1: `LICENSE` を作る**（日本語が正本。下を土台にする）:

```
SandBoxGame ライセンス

このリポジトリは、(A) エンジン部分と (B) ゲーム内容部分で条件が違う。
どちらに入るかは、末尾の「別表」で決まる。別表に無いファイルは、追加した人がどちらかを決めて別表に足す。

著作権者: このリポジトリの所有者（以下「著作権者」）
Copyright (c) 2026 著作権者

## A. エンジン部分（別表の [ENGINE]）

エンジン部分には、ゲームを作るためのエンジン、開発者ツール、テスト、文書、標準ブロックが入る。
著作権者は、エンジン部分を取得したすべての人に、次のことを無償で、条件なしで許可する。

1. 使うこと、複製すること、改変すること、結合すること、公開すること、配布すること、再許諾すること。
2. エンジン部分を使って作ったゲームやソフトを、有償で販売すること。
3. 上の行為に、著作権表示や本ライセンスの添付は要らない（付けてもよい）。

この許可は、別表で [GAME] とされたファイルには及ばない。エンジン部分と一緒にゲーム内容部分を持っていても、ゲーム内容部分には B の条件が適用される。
ゲーム内容部分を含まずにエンジン部分だけで作ったゲームは、作った人のものであり、その販売にこのライセンスの制限はかからない。

エンジン部分は「現状のまま」提供され、明示でも黙示でも、商品性、特定目的への適合性、権利を侵害しないことを含め、いかなる保証もない。
著作権者は、エンジン部分の使用から生じるいかなる請求、損害、責任についても、契約・不法行為その他の理由を問わず、責任を負わない。

## B. ゲーム内容部分（別表の [GAME]）

ゲーム内容部分は、このゲームの固有の内容（ブロック・アイテム・動き・アニメーションの定義、画像、音、モデル、文章、ワールドの設計）である。
著作権者は、ゲーム内容部分についてすべての権利を持つ。次のことだけを許可する。

1. 読むこと、閲覧すること、学ぶこと、研究すること（ソースコードの公開サイトでの閲覧を含む）。
2. 自分の機器で、ゲームを実行して遊ぶこと。個人的な目的で、自分用に改変して遊ぶこと。バックアップのための複製。
3. 著作権者に改良を提案する目的で、リポジトリのフォークを作り、プルリクエストを出すこと。

次のことは禁止する。著作権者の書面による許可がなければ行えない。

1. ゲーム内容部分の複製物、または同じゲームとみなせるもの（ゲーム内容部分をそのまま、または実質的に同じ内容で含むゲームやソフト）を、公開、配布、再配布、送信すること。
2. 上の物を、有償・無償を問わず販売、貸与、課金サービスへの組込み、広告収入を目的とする提供のために使うこと。
3. ゲーム内容部分を、自分が作ったものとして示すこと。
4. 上の行為を他人に行わせること。

エンジン部分を使って、別の内容のゲームを作り、公開・販売することは、この禁止に当たらない。
同じゲームとみなせるかどうかは、ゲーム内容部分の固有の内容（定義、画像、音、文章、構成）が実質的に同じかどうかで判断する。エンジン部分だけが同じことは、同じゲームとはみなさない。

B の条件に違反した人の、B に基づく許可は、違反の時に終了する。この終了は A の許可には影響しない。

ゲーム内容部分は「現状のまま」提供され、A と同じく、いかなる保証もない。

## 別表

パスの末尾が / のものはフォルダ以下すべて、それ以外はそのファイルだけ。最も長く一致する行が適用される。

[ENGINE] src/
[ENGINE] tests/
[ENGINE] tools/
[ENGINE] scenes/
[ENGINE] docs/
[ENGINE] .github/
[ENGINE] mods/base/
[ENGINE] SandBoxGame.csproj
[ENGINE] project.godot
[ENGINE] CLAUDE.md
[ENGINE] LICENSE
[ENGINE] .gitignore
[GAME] mods/demo/
[GAME] assets/
```

  `[GAME]` を `mods/` 全体にしたい場合は設計書の未決事項 1 のとおり別作業なので、ここでは `mods/base/` を [ENGINE] のままにする。
- [ ] **Step 2: `CLAUDE.md` の末尾に足す**:

```
## 6. ライセンス

- ライセンスはリポジトリ直下の `LICENSE`。ファイルを新しく足したときは、`LICENSE` の別表で [ENGINE] か [GAME] のどちらに入るかを確かめる（`tools/license-check/check.sh` が分類漏れを検出する）。
```
- [ ] **Step 3: 確認**（読み合わせ。コマンド）: `grep -c '^\[ENGINE\]\|^\[GAME\]' LICENSE` → `14`。`git ls-files | head -0`（コマンドが動くこと）。本文の矛盾（A が許す「販売」と B が禁じる「販売」の対象の違い）を、実装者が一度読んで確かめる。
- [ ] **Step 4: コミット**: `git add LICENSE CLAUDE.md && git commit -m "docs: add LICENSE with engine and game-content parts"`（末尾の 2 行は CLAUDE.md §4 と依頼の指定どおり）→ push 2 本。

### Task 2: ライセンス分類の確認スクリプト

実装モデル: `haiku`（コードは下にすべて書く。この計画のコードをそのまま写す）

**Files:**
- Create: `tools/license-check/check.sh`、`tools/license-check/test.sh`

**Interfaces:**
- Consumes: Task 1 の別表。
- Produces: `tools/license-check/check.sh [リポジトリのルート]`。終了コード 0 = `git ls-files` のすべてのパスが別表のどれかに一致する、1 = 一致しないパスがある（そのパスを標準エラーに 1 行ずつ出す）、2 = LICENSE や git が使えない。

- [ ] **Step 1: `check.sh` を書く**:

```bash
#!/usr/bin/env bash
# LICENSE の別表で、git 管理下のすべてのファイルを [ENGINE] か [GAME] に分類できるか確かめる。
set -euo pipefail
ROOT="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
LICENSE_FILE="$ROOT/LICENSE"
[ -f "$LICENSE_FILE" ] || { echo "LICENSE が無い: $LICENSE_FILE" >&2; exit 2; }
command -v git >/dev/null || { echo "git が必要です" >&2; exit 2; }

# 別表の行（[ENGINE] パス / [GAME] パス）だけを取り出す
mapfile -t ENTRIES < <(grep -E '^\[(ENGINE|GAME)\] ' "$LICENSE_FILE" | sed -E 's/^\[(ENGINE|GAME)\] //')
[ "${#ENTRIES[@]}" -gt 0 ] || { echo "別表が空です" >&2; exit 2; }

bad=0
while IFS= read -r path; do
  matched=0
  for e in "${ENTRIES[@]}"; do
    if [[ "$e" == */ ]]; then
      [[ "$path" == "$e"* ]] && { matched=1; break; }
    else
      [[ "$path" == "$e" ]] && { matched=1; break; }
    fi
  done
  if [ "$matched" -eq 0 ]; then echo "未分類: $path" >&2; bad=1; fi
done < <(git -C "$ROOT" ls-files)

if [ "$bad" -ne 0 ]; then exit 1; fi
echo "ライセンスの分類: すべて分類済み（${#ENTRIES[@]} 行）"
```

- [ ] **Step 2: `test.sh` を書く**（一時リポジトリで 3 件を確かめる）:

```bash
#!/usr/bin/env bash
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CHECK="$HERE/check.sh"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
git -C "$T" init -q
cat > "$T/LICENSE" <<'EOF'
## 別表
[ENGINE] src/
[ENGINE] LICENSE
[GAME] mods/demo/
EOF
mkdir -p "$T/src" "$T/mods/demo"
echo a > "$T/src/a.cs"; echo b > "$T/mods/demo/b.json"
git -C "$T" add -A
"$CHECK" "$T" >/dev/null                         || { echo "FAIL: 分類済みで 0 にならない"; exit 1; }
echo c > "$T/extra.txt"; git -C "$T" add -A
set +e; "$CHECK" "$T" >/dev/null 2>"$T/err"; rc=$?; set -e
[ "$rc" -eq 1 ] && grep -q '未分類: extra.txt' "$T/err" || { echo "FAIL: 未分類を検出しない rc=$rc"; exit 1; }
rm "$T/LICENSE"; git -C "$T" add -A
set +e; "$CHECK" "$T" >/dev/null 2>&1; rc=$?; set -e
[ "$rc" -eq 2 ] || { echo "FAIL: LICENSE 無しで 2 にならない rc=$rc"; exit 1; }
echo "OK: license-check のテスト 3 件"
```

- [ ] **Step 3: 実行して確認**: `chmod +x tools/license-check/*.sh && bash tools/license-check/test.sh` → `OK: license-check のテスト 3 件`。`bash tools/license-check/check.sh` → 終了コード 0 と「すべて分類済み」。この時点で未コミットの新ファイル（`tools/license-check/*`）は `git add` してから確かめる（`git ls-files` は追加済みのものだけを見る）。
- [ ] **Step 4: コミット**: `git add tools/license-check && git commit -m "feat(tools): add license classification check"` → push 2 本。

### Task 3: Core の台本の型・読込とコマンドライン引数

実装モデル: `haiku`（型、JSON の規則、テストの値がすべて決まっている。brief にコードを全部書く）

**Files:**
- Create: `src/Core/Verification/Scenario.cs`、`src/Core/Verification/ScenarioJson.cs`、`src/Core/Verification/VisualCheckArgs.cs`
- Test: `tests/Core.Tests/ScenarioJsonTests.cs`、`tests/Core.Tests/VisualCheckArgsTests.cs`

**Interfaces:**
- Consumes: 既存の `WorldPos(int X, int Y, int Z)`、`Facing`、`JsonKeys.TryFindUnknown`、`JsonPath`（3a の Task 1。内部型）、`NamespacedId.TryParse`。
- Produces（名前空間 `SandBox.Core`）:

```csharp
public sealed record Scenario(string Name, ScenarioSetup Setup, IReadOnlyList<ScenarioStep> Steps);
public sealed record ScenarioSetup(double PlayerX, double PlayerY, double PlayerZ, double YawDegrees, double PitchDegrees,
    IReadOnlyList<SetupBlock> Blocks);
public sealed record SetupBlock(string Block, WorldPos Pos, Facing Facing);
public abstract record ScenarioStep;
public sealed record KeyStep(string Key, double HoldSeconds) : ScenarioStep;
public sealed record ClickStep(string Button) : ScenarioStep;          // "left" | "right"
public sealed record WaitStep(double Seconds) : ScenarioStep;
public sealed record SnapStep(string Name, IReadOnlyList<Expectation> Expect, double WithinSeconds) : ScenarioStep;
public abstract record Expectation;
public sealed record SelectedBlockExpect(string Block) : Expectation;
public sealed record LookBlockExpect(string? Block) : Expectation;     // null = 何にも当たらない
public sealed record BlockAtExpect(WorldPos Pos, string Block) : Expectation;
public sealed record StateAtExpect(WorldPos Pos, string State) : Expectation;

public static class ScenarioJson { public static Scenario? Parse(string json, out string error); }  // 成功で error は ""

public sealed record VisualCheckArgs(string ScenarioPath, string OutDir)
{
    // args は OS.GetCmdlineUserArgs() の値。--visual-check が無ければ null（error は ""）。
    // --visual-check の次は台本のパス（必須）。--out の次は出力先（既定 "tests/visual/out"）。足りない・未知の引数は null と error。
    public static VisualCheckArgs? Parse(IReadOnlyList<string> args, out string error);
}
```

- JSON の規則: ルートのキーは `name`（必須、空でない文字列）、`setup`（任意）、`steps`（必須、1 件以上）。`setup`: `player`（`[x,y,z]` の数 3 つ、既定 `[8, 12, 8]`）、`yaw_degrees`（既定 0）、`pitch_degrees`（既定 0、-89〜89）、`blocks`（任意、`{"block": ID, "pos": [x,y,z] 整数, "facing": "north|east|south|west"（既定 north）}`）。steps の要素はキーが 1 種類だけ決まる: `key`（`^[A-Za-z0-9_]+$`、任意で `hold_seconds` 0〜10、既定 0）、`click`（`left` / `right`）、`wait`（0〜60）、`snap`（`^[a-z0-9_-]+$`、任意で `expect`（配列、既定は空）と `within_seconds` 0〜30、既定 0）。`snap` の名前は台本の中で重複しない。`expect` の要素は 1 キーだけ: `selected_block`（ID 文字列）、`look_block`（ID 文字列または `null`）、`block_at`（`{"pos":[x,y,z],"block":ID}`）、`state_at`（`{"pos":[x,y,z],"state":"名前"}`）。未知のキーは、場所つきで失敗（`JsonPath.Error`）。

- [ ] **Step 1: 失敗するテスト**（`ScenarioJsonTests`）:
  - `Parse_Minimal`: `{"name":"n","steps":[{"wait":0.5}]}` → `Setup` の既定値（`PlayerX=8, PlayerY=12, PlayerZ=8, Yaw=0, Pitch=0`、`Blocks` が空）、`Steps` が `[WaitStep(0.5)]`。
  - `Parse_AllStepKinds`: `key`（`hold_seconds` あり・なし）、`click` の `right`、`snap` に `expect` 4 種と `within_seconds: 2` を含む台本 → 各型の値が入る。`look_block: null` は `LookBlockExpect(null)`。
  - `Parse_SetupBlocks`: `{"block":"base:door","pos":[8,9,4],"facing":"south"}` → `SetupBlock("base:door", new WorldPos(8,9,4), Facing.South)`。
  - `Parse_Errors`（Theory。各行 = JSON → `error` に含まれる文字列）: `steps` 無し → `steps`、`steps` が空 → `steps`、`{"name":"n","steps":[{"clik":"left"}]}` → `steps[0]`、`{"click":"middle"}` → `steps[0].click`、`{"wait":61}` → `steps[0].wait`、`{"key":"a b"}` → `steps[0].key`、`{"key":"a","extra":1}` → `steps[0]`（未知のキー）、`snap` が重複 → `steps[1].snap`、`expect` の要素に 2 キー → `steps[0].expect[0]`、`pitch_degrees: 90` → `setup.pitch_degrees`、`block` が ID 形式でない → `setup.blocks[0].block`、壊れた JSON → `error` が空でない。
  - `Parse_NeverThrows`: 配列だけの JSON（`[]`）、`null`、空文字 → 例外を出さず `null` を返す。
  - `VisualCheckArgsTests`: `[]` → `null` かつ `error == ""`（通常起動）。`["--visual-check","s.json"]` → `ScenarioPath="s.json"`、`OutDir="tests/visual/out"`。`["--visual-check","s.json","--out","o"]` → `OutDir="o"`。`["--visual-check"]` → `null` かつ `error` が空でない。`["--visual-check","s.json","--bogus"]` → `null` かつ `error` に `--bogus`。`["--other"]`（`--visual-check` 無し）→ `null` かつ `error == ""`（確認用の引数が無ければ通常起動として扱う）。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter "ScenarioJsonTests|VisualCheckArgsTests"` → FAIL（型が無い）
- [ ] **Step 3: 実装**: 上の型と規則どおり。`System.Text.Json` の `JsonDocument` で読み、`JsonException` と `InvalidOperationException` などを捕まえて `error` にする（例外を外へ出さない）。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（396 件 + 新規。落ちた件数と原因は、実行結果をそのまま報告する）
- [ ] **Step 5: コミット**: `git add src/Core/Verification tests/Core.Tests/ScenarioJsonTests.cs tests/Core.Tests/VisualCheckArgsTests.cs && git commit -m "feat(core): add visual-check scenario model, JSON parser and args"` → push 2 本。

### Task 4: Core の検査の評価、結果 JSON、`CurrentStateName`

実装モデル: `haiku`（型と規則が決まっている小さな追加。brief にコードを全部書く）

**Files:**
- Create: `src/Core/Verification/IGameProbe.cs`、`src/Core/Verification/ExpectationEvaluator.cs`、`src/Core/Verification/VisualCheckResult.cs`
- Modify: `src/Core/Behavior/BehaviorEngine.cs`（`CurrentStateName` を足す。既存の動きは変えない）
- Test: `tests/Core.Tests/ExpectationEvaluatorTests.cs`、`tests/Core.Tests/VisualCheckResultTests.cs`、`tests/Core.Tests/EngineStateNameTests.cs`

**Interfaces:**
- Consumes: Task 3 の型。既存の `BehaviorEngine.TryResolve`、`CurrentOrInitial`（private。同じクラスの中から使う）。
- Produces:

```csharp
// 名前空間 SandBox.Core
public interface IGameProbe
{
    string SelectedBlock();                 // 設置するブロックの名前（"base:stone" など）
    string? LookBlock();                    // 視線の先のブロック名。何にも当たらなければ null
    string? BlockAt(WorldPos pos);          // 未読込・範囲外は null
    string? StateAt(WorldPos pos);          // 動きを持つブロックの状態名。持たない・未読込は null
}
public sealed record CheckOutcome(string Kind, bool Passed, string Expected, string? Actual);
public static class ExpectationEvaluator { public static CheckOutcome Evaluate(IGameProbe probe, Expectation e); }
// BehaviorEngine に追加
public string? CurrentStateName(WorldPos pos);   // 動きを持たない・未読込なら null。保存が無ければ initial
// 結果
public sealed record SnapResult(int Index, string Name, string? Image, bool Passed, IReadOnlyList<CheckOutcome> Checks);
public sealed record VisualCheckResult(string Scenario, bool Passed, IReadOnlyList<SnapResult> Snaps, string? Error)
{
    public string ToJson();   // インデント付き、snake_case のキー、日本語は \u エスケープしない
}
```

- `Kind` は `selected_block` / `look_block` / `block_at` / `state_at`。`Expected` は人が読める文字列（`block_at` は `"(8,9,4)=base:door"`、`state_at` は `"(8,9,4)=open"`、`look_block` が null のときは `"(なし)"`）。`Actual` は null のとき JSON でも `null`。`VisualCheckResult.Passed` は `Error == null` かつ全スナップが合格。
- 結果 JSON の形: `{"scenario":"...","passed":true,"error":null,"snaps":[{"index":3,"name":"...","image":"01-x.png","passed":true,"checks":[{"kind":"...","passed":true,"expected":"...","actual":"..."}]}]}`

- [ ] **Step 1: 失敗するテスト**:
  - `ExpectationEvaluatorTests`（偽の `IGameProbe` を使う）: 4 種それぞれの合格・不合格（`Actual` が正しく入る）。`LookBlockExpect(null)` と probe が null → 合格。`LookBlockExpect("base:door")` と probe が null → 不合格で `Actual == null`。`BlockAt` が null（未読込）で `BlockAtExpect` → 不合格。
  - `VisualCheckResultTests`: 合格の 1 件と不合格の 1 件を持つ結果 → `Passed == false`。`ToJson()` を `JsonDocument` で読み戻し、`scenario`、`passed`、`snaps[0].checks[0].kind`、`snaps[1].checks[0].actual` が期待どおり。`Error` が設定されたら `Passed == false` かつ JSON の `error` に入る。日本語（`Expected` に `"(なし)"`）が `\u` エスケープされずにそのまま入る。
  - `EngineStateNameTests`（既存の `BehaviorEngineTests` と同じ組み立てを借りる）: 扉の定義（`closed` が initial）を置いた直後は `"closed"`。`Interact` と十分な `Tick` の後は `"open"`。動きを持たないブロックの位置、未読込の位置は null。
- [ ] **Step 2: 失敗を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests --filter "ExpectationEvaluatorTests|VisualCheckResultTests|EngineStateNameTests"` → FAIL
- [ ] **Step 3: 実装**: 上のとおり。`CurrentStateName` は `CurrentAnimationId` と同じ作りで `s.CurrentState` を返す。JSON は `JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }`。
- [ ] **Step 4: 通過を確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS（396 件 + 新規）
- [ ] **Step 5: コミット**: `git add src/Core/Verification src/Core/Behavior/BehaviorEngine.cs tests/Core.Tests/ExpectationEvaluatorTests.cs tests/Core.Tests/VisualCheckResultTests.cs tests/Core.Tests/EngineStateNameTests.cs && git commit -m "feat(core): add visual-check expectation evaluator, result JSON and CurrentStateName"` → push 2 本。

### Task 5: Godot 層の確認用ハーネス

実装モデル: `sonnet`（既存の `Main` / `PlayerController` への組み込みと、描画フレームとの同期の判断が要る）

**Files:**
- Create: `src/Godot/VisualCheckHarness.cs`
- Modify: `src/Godot/Main.cs`（`_Ready` の最後に、引数があるときだけハーネスを足す）、`src/Godot/PlayerController.cs`（読出しと視点の設定の追加、`EditBlock` から視線の探索を取り出す）、`.gitignore`（`tests/visual/out/` を足す）

**Interfaces:**
- Consumes: Task 3 の `VisualCheckArgs`、`Scenario`、`ScenarioJson`、Task 4 の `IGameProbe`、`ExpectationEvaluator`、`VisualCheckResult`、既存の `World`、`BlockRegistry`、`BehaviorEngine`、`VoxelRaycast`。
- Produces:
  - `PlayerController` に追加（既存の動作は変えない）: `public string SelectedBlockName { get; }`、`public string? LookBlockName()`（`EditBlock` が使う視線の探索 `VoxelHit? RaycastLook()` を取り出し、`EditBlock` はそれを呼ぶ形に整理。取り出しで挙動は変わらない）、`public void SetLook(double yawDegrees, double pitchDegrees)`（`_yaw`、`_pitch` と `Rotation` を設定。`yawDegrees` は度で、0 = 北向き（-Z）、正で左回り）。
  - `public sealed partial class VisualCheckHarness : Node`（`IGameProbe` を実装する内部クラスを持つ）。`Setup(VisualCheckArgs args, Scenario scenario, World world, BlockRegistry registry, BehaviorEngine engine, PlayerController player)`。
  - 動作: (1) `_Process` で準備を待つ。準備 = 台本の `setup.blocks` と視点の位置のチャンクが読込済みで、読込済みチャンクの `MeshDirty` がすべて偽、かつ 30 フレーム経過。(2) 準備ができたら `setup` を適用（`world.SetBlock(pos, id, facing)`、`player.GlobalPosition`、`player.SetLook`）。さらに 30 フレーム待ってから `<out>/ready` を書く。(3) 以後、毎フレーム `<out>/cmd/` を見て、数字のファイル名を番号順に処理: `steps[番号]` が `SnapStep` なら、`WithinSeconds` の間、毎フレーム `ExpectationEvaluator` を全 `expect` に実行し、すべて合格か時間切れで確定 → `RenderingServer.frame_post_draw` を 1 回待ってから `GetViewport().GetTexture().GetImage().SavePng("<out>/<名前>.png")` → `<out>/done/<番号>` を書く。`SnapStep` 以外の番号なら何もせず `done` を書く。`cmd/finish` で `result.json`（`VisualCheckResult.ToJson()`）を書き、`GetTree().Quit(合格なら 0、そうでなければ 1)`。(4) 台本の読込に失敗したときは、`Main` が `GD.PushError` を出し、`result.json` に `Error` を入れて `Quit(1)`（通常起動の経路には入らない）。
  - 通常起動（`--visual-check` 無し）: `VisualCheckArgs.Parse(OS.GetCmdlineUserArgs())` が null かつ `error == ""` → 何もしない。`error != ""` のときは `GD.PushWarning` を出してそのまま通常起動。

- [ ] **Step 1: 実装**: 上のとおり。`Main._Ready` は最後の 1 か所だけ（`_player.Setup(...)` の後）に、引数があるときだけ `AddChild(new VisualCheckHarness())` と `Setup(...)` を呼ぶ。`PlayerController._UnhandledInput` と `EditBlock` の判定は変えない（`RaycastLook` は同じ引数で同じ `VoxelRaycast.Cast` を呼ぶだけ）。
- [ ] **Step 2: ビルドで確認**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj` → 警告 0、エラー 0。
- [ ] **Step 3: 通常起動が変わらないこと**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --path . --quit-after 300` → 終了コード 0、`ERROR` / `SCRIPT ERROR` の行が無い（ALSA の警告は除く）。引数付きで、台本がファイルにない場合: `... --headless --path . --quit-after 300 -- --visual-check /nonexistent.json` → 異常な終了ではなく、`result.json` に `error` が入って `Quit(1)`（終了コード 1）。
- [ ] **Step 4: Core のテスト**: `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS。
- [ ] **Step 5: コミット**: `git add src/Godot .gitignore && git commit -m "feat(godot): add visual-check harness enabled only by --visual-check"` → push 2 本。見た目・実入力は Task 6 で確かめる（この時点では NOT RUN）。

### Task 6: 台本と実行スクリプト `tools/visual-check/run.sh`、実入力での確認

実装モデル: `sonnet`（仮想ディスプレイ上のフォーカスとタイミングは、実際に動かして調整する判断が要る）

**Files:**
- Create: `tools/visual-check/run.sh`、`tests/visual/scenarios/door.json`
- Modify: `.gitignore`（Task 5 で済んでいなければ `tests/visual/out/`）

**Interfaces:**
- Consumes: Task 5 のハーネスの合図の規約（`<out>/ready`、`<out>/cmd/<番号>`、`<out>/done/<番号>`、`<out>/cmd/finish`、`<out>/result.json`、`<out>/<名前>.png`）。
- Produces: `tools/visual-check/run.sh [台本] [出力先]`。環境変数 `GODOT`（既定は手元の `/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64`）、`DOTNET_ROOT`（既定 `/opt/dotnet`）、`SKIP_BUILD=1`（ビルドを飛ばす）。終了コードは Decisions j のとおり。

- [ ] **Step 1: 台本 `tests/visual/scenarios/door.json`**（ドアの右クリックと数字キー 1 の切替を確かめる）:

```json
{
  "name": "door-and-hotbar",
  "setup": {
    "player": [8.5, 10.0, 8.5],
    "yaw_degrees": 0,
    "pitch_degrees": -10,
    "blocks": [
      { "block": "base:door", "pos": [8, 9, 5], "facing": "north" }
    ]
  },
  "steps": [
    { "snap": "01-start", "expect": [
        { "block_at": { "pos": [8, 9, 5], "block": "base:door" } },
        { "state_at": { "pos": [8, 9, 5], "state": "closed" } },
        { "look_block": "base:door" },
        { "selected_block": "base:stone" } ] },
    { "key": "1" },
    { "wait": 0.3 },
    { "snap": "02-after-key-1", "expect": [ { "selected_block": "FILL_IN" } ] },
    { "click": "right" },
    { "snap": "03-door-opening", "within_seconds": 2, "expect": [ { "state_at": { "pos": [8, 9, 5], "state": "opening" } } ] },
    { "snap": "04-door-open", "within_seconds": 3, "expect": [ { "state_at": { "pos": [8, 9, 5], "state": "open" } } ] },
    { "click": "right" },
    { "snap": "05-door-closing", "within_seconds": 2, "expect": [ { "state_at": { "pos": [8, 9, 5], "state": "closing" } } ] },
    { "snap": "06-door-closed", "within_seconds": 3, "expect": [ { "state_at": { "pos": [8, 9, 5], "state": "closed" } } ] }
  ]
}
```

  実装者は、初回の実行で値を確かめて直す（推測を台本に固定しない）: (1) 地面の高さ: `01-start` の `look_block` が合わなければ、ドアが地面の上に立つ `y` を `block_at` の結果から決める。(2) `FILL_IN` は `02-after-key-1` の失敗メッセージ（`result.json` の `actual`）が示す、1 回目の切替の結果（アイテムの読込順で決まる）に置き換える。値を直した理由を台帳の Ruling に書く。
- [ ] **Step 2: `run.sh` を書く**:

```bash
#!/usr/bin/env bash
# 仮想ディスプレイ上で Godot を起動し、xdotool で実際のキーとマウスを送り、画面と状態を検査する。
# 使い方: tools/visual-check/run.sh [台本.json] [出力先]
# 終了コード: 0 合格 / 1 検査の失敗 / 2 道具・引数の不足 / 3 タイムアウトまたは Godot の異常終了
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCENARIO="$(realpath "${1:-$ROOT/tests/visual/scenarios/door.json}")"
OUT="$(realpath -m "${2:-$ROOT/tests/visual/out}")"
GODOT="${GODOT:-/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64}"
export DOTNET_ROOT="${DOTNET_ROOT:-/opt/dotnet}"
export PATH="$DOTNET_ROOT:$PATH"

for t in xvfb-run xdotool jq; do
  command -v "$t" >/dev/null || { echo "$t が必要です" >&2; exit 2; }
done
[ -x "$GODOT" ] || { echo "Godot が見つからない: $GODOT（GODOT で指定）" >&2; exit 2; }
[ -f "$SCENARIO" ] || { echo "台本が無い: $SCENARIO" >&2; exit 2; }

# 仮想ディスプレイの中で自分自身を再実行する
if [ -z "${VC_INNER:-}" ]; then
  if [ "${SKIP_BUILD:-0}" != 1 ]; then dotnet build "$ROOT/SandBoxGame.csproj" --nologo -v q; fi
  VC_INNER=1 exec xvfb-run -a -s "-screen 0 1280x720x24" "$0" "$SCENARIO" "$OUT"
fi

rm -rf "$OUT"; mkdir -p "$OUT/cmd" "$OUT/done"
DATA="$(mktemp -d)"; trap 'rm -rf "$DATA"; kill "${GPID:-0}" 2>/dev/null || true' EXIT
wait_file() { # ファイル 秒
  local f="$1" n=$(( $2 * 10 ))
  while [ ! -e "$f" ] && [ "$n" -gt 0 ]; do
    kill -0 "$GPID" 2>/dev/null || { echo "Godot が終了した" >&2; return 1; }
    sleep 0.1; n=$((n-1))
  done
  [ -e "$f" ]
}

# user:// を一時フォルダに向け、普段のワールドを読み書きしない
XDG_DATA_HOME="$DATA" "$GODOT" --path "$ROOT" --rendering-method gl_compatibility \
  --resolution 1280x720 --position 0,0 \
  -- --visual-check "$SCENARIO" --out "$OUT" > "$OUT/godot.log" 2>&1 &
GPID=$!

wait_file "$OUT/ready" 90 || { echo "起動がタイムアウトした（godot.log を見る）" >&2; exit 3; }
xdotool mousemove 640 360
WID="$(xdotool search --onlyvisible --class Godot 2>/dev/null | head -1 || true)"
[ -n "$WID" ] && xdotool windowfocus "$WID" 2>/dev/null || true
sleep 0.5

N="$(jq '.steps | length' "$SCENARIO")"
for ((i = 0; i < N; i++)); do
  step="$(jq -c ".steps[$i]" "$SCENARIO")"
  kind="$(jq -r 'if has("key") then "key" elif has("click") then "click" elif has("wait") then "wait" elif has("snap") then "snap" else "?" end' <<<"$step")"
  case "$kind" in
    key)
      k="$(jq -r '.key' <<<"$step")"; hold="$(jq -r '.hold_seconds // 0' <<<"$step")"
      if [ "$hold" = 0 ]; then xdotool key "$k"; else xdotool keydown "$k"; sleep "$hold"; xdotool keyup "$k"; fi ;;
    click)
      b="$(jq -r '.click' <<<"$step")"; xdotool click "$([ "$b" = left ] && echo 1 || echo 3)" ;;
    wait) sleep "$(jq -r '.wait' <<<"$step")" ;;
    snap)
      echo "$i" > "$OUT/cmd/$i"
      wait_file "$OUT/done/$i" 60 || { echo "snap $i がタイムアウトした" >&2; exit 3; } ;;
    *) echo "不明な手順: $step" >&2; exit 2 ;;
  esac
done

import -window root "$OUT/screen-final.png" 2>/dev/null || true
touch "$OUT/cmd/finish"
wait "$GPID" && rc=0 || rc=$?
GPID=0
if [ ! -f "$OUT/result.json" ]; then echo "result.json が無い（godot.log を見る）" >&2; exit 3; fi
jq -r '"結果: " + (if .passed then "合格" else "不合格" end) + " (" + .scenario + ")"' "$OUT/result.json"
[ "$rc" -eq 0 ] && exit 0 || exit 1
```

- [ ] **Step 3: xdotool を入れる**: `apt-get install -y xdotool`（この環境の道具の追加。依存のインストールのみで、プロジェクトのファイルは変えない）。入らない場合は報告して止まる。
- [ ] **Step 4: 実行して調整**: `chmod +x tools/visual-check/run.sh && tools/visual-check/run.sh`。確かめること: (1) 終了コード 0、`tests/visual/out/` に `01-start.png` から `06-door-closed.png`、`result.json`、`screen-final.png`、`godot.log`。(2) `result.json` の `passed == true`。(3) 画像を実際に開いて（Read で画像を読む）、地面とドアが写り、`04-door-open.png` と `01-start.png` で見た目が違うこと。(4) 数字キー 1 と右クリックが `xdotool` 経由で効いたこと（`02` と `03` の検査の合格が証拠）。注意点（実行して確かめる。最初から決め打ちしない）: 窓にフォーカスが渡らずキーが届かない場合は、窓マネージャ無しの Xvfb で `xdotool windowfocus` の対象窓を探し直す（`xdotool search --name`）、`xdotool mousemove` でポインタを窓の上に置く。捕捉中（Captured）のクリックが届かない場合は、`godot.log` と `xdotool` の出力から原因を調べ、直らなければ設計書の案 B（`Input.ParseInputEvent`）へ退避せず、何が届かないかを報告して止まる。
- [ ] **Step 5: 失敗の検出を確かめる**: 台本を一時コピーして `01-start` の `block_at` を `base:stone` に変え、`tools/visual-check/run.sh /tmp/…/bad.json /tmp/…/out` → 終了コード 1、`result.json` の `passed == false`。道具が無い場合（`PATH` から `xdotool` を外した実行）→ 終了コード 2。
- [ ] **Step 6: 追加の確認**: `bash tools/license-check/check.sh`（新ファイルを `git add` した後）→ 0。`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 全件 PASS。
- [ ] **Step 7: コミット**: `git add tools/visual-check tests/visual/scenarios .gitignore && git commit -m "feat(tools): add visual-check runner and door scenario with real xdotool input"` → push 2 本。`tests/visual/out/` は git に入れない。

### Task 7: CI ワークフロー

実装モデル: `haiku`（YAML は下にすべて書く。コマンドはローカルで実行して確かめる）

**Files:**
- Create: `.github/workflows/ci.yml`

**Interfaces:**
- Consumes: `tools/license-check/check.sh`、`tools/ModCheck`、`tools/visual-check/run.sh`（環境変数 `GODOT`、`SKIP_BUILD`）。
- Produces: 5 ジョブ（`license-check`、`core-tests`、`godot-build`、`modcheck`、`visual-check`）。

- [ ] **Step 1: `ci.yml` を書く**:

```yaml
name: CI

on:
  push:
    branches: [main]
  pull_request:

permissions:
  contents: read

env:
  GODOT_VERSION: "4.3-stable"
  GODOT_ZIP: "Godot_v4.3-stable_mono_linux_x86_64.zip"

jobs:
  license-check:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - run: bash tools/license-check/test.sh
      - run: bash tools/license-check/check.sh

  core-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "8.0.x"
      - run: dotnet test tests/Core.Tests

  godot-build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "8.0.x"
      # Godot.NET.Sdk は NuGet から入るため、ビルドに Godot の実体は要らない
      - name: Build (警告 0・エラー 0)
        run: |
          set -o pipefail
          dotnet build SandBoxGame.csproj --nologo 2>&1 | tee build.log
          grep -q ' 0 Warning(s)' build.log
          grep -q ' 0 Error(s)' build.log

  modcheck:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "8.0.x"
      - run: dotnet run --project tools/ModCheck -- mods

  visual-check:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "8.0.x"
      - name: Install display and input tools
        run: sudo apt-get update && sudo apt-get install -y xvfb xdotool jq imagemagick
      - name: Cache Godot
        id: godot-cache
        uses: actions/cache@v4
        with:
          path: ${{ runner.temp }}/godot
          key: godot-${{ env.GODOT_VERSION }}-mono-linux-x86_64
      - name: Download Godot
        if: steps.godot-cache.outputs.cache-hit != 'true'
        run: |
          mkdir -p "$RUNNER_TEMP/godot"
          curl -fsSL -o "$RUNNER_TEMP/godot.zip" \
            "https://github.com/godotengine/godot/releases/download/${GODOT_VERSION}/${GODOT_ZIP}"
          unzip -q "$RUNNER_TEMP/godot.zip" -d "$RUNNER_TEMP/godot"
      - name: Run visual check
        run: |
          export GODOT="$RUNNER_TEMP/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64"
          chmod +x "$GODOT"
          export DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}"
          tools/visual-check/run.sh
      - name: Upload screenshots and result
        if: always()
        uses: actions/upload-artifact@v4
        with:
          name: visual-check
          path: tests/visual/out/
          if-no-files-found: warn
```

- [ ] **Step 2: 構文の確認**: `python3 -c "import yaml,sys; d=yaml.safe_load(open('.github/workflows/ci.yml')); print(sorted(d['jobs']))"` → `['core-tests', 'godot-build', 'license-check', 'modcheck', 'visual-check']`（PyYAML が無ければ `python3 -m pip install pyyaml` か、`ruby -ryaml` など使える手段で。確認できなければ「構文確認は未実施」と書く）。
- [ ] **Step 3: 各ジョブのコマンドをローカルで実行**（CI の NOT RUN の代わり）: `bash tools/license-check/test.sh && bash tools/license-check/check.sh`、`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests`、`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj --nologo 2>&1 | tee /tmp/build.log; grep ' 0 Warning(s)' /tmp/build.log; grep ' 0 Error(s)' /tmp/build.log`（2 つの grep が成功）、`DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- mods; echo $?` → 0。`godot-build` が Godot の実体なしで通ることは、`/opt/godot` が PATH に無いこの形の実行で確かめられる（`dotnet build` は PATH の Godot を使わない）。
- [ ] **Step 4: Godot の取得先の確認**: `curl -sI -L -o /dev/null -w "%{http_code}\n" https://github.com/godotengine/godot/releases/download/4.3-stable/Godot_v4.3-stable_mono_linux_x86_64.zip` → 200（設計の時点で確認済み。再確認）。zip を `mktemp -d` の新しい空フォルダへ取得できれば `unzip -l` で中身の構成が `Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64` であることを確かめる。取得できなかった場合は、構成を「未確認」と報告し、ワークフローの展開パスを `find` で探す形（`GODOT="$(find "$RUNNER_TEMP/godot" -name 'Godot_v4.3-stable_mono_linux.x86_64' | head -1)"`）に変える。
- [ ] **Step 5: コミット**: `git add .github && git commit -m "ci: add build, test, modcheck, license and visual-check workflow"` → push 2 本。**GitHub Actions 上の実行は NOT RUN**。

### Task 8: 全体の検証と台帳

実装モデル: `haiku`（検証コマンドの実行と結果の記録。コードは書かない）。ブランチ全体の最終レビューは `sonnet`（別の dispatch）。

**Files:**
- なし（実行と記録のみ。台帳 `.superpowers/sdd/verification-ci-license/progress.md` は git 管理外）

- [ ] **Step 1: 全コマンドを新しい状態で実行し、結果をそのまま記録**:
  1. `git status --short`（未コミットが無いこと）
  2. `bash tools/license-check/test.sh && bash tools/license-check/check.sh`
  3. `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet test tests/Core.Tests` → 件数（396 以上）と失敗 0
  4. `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet build SandBoxGame.csproj --nologo` → 警告 0、エラー 0
  5. `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH dotnet run --project tools/ModCheck -- mods` → 0
  6. `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 --headless --path . --quit-after 300` → 0
  7. `tools/visual-check/run.sh` → 0、`tests/visual/out/` の画像と `result.json`（実際に画像を開く）
  8. `git ls-files | grep -c 'tests/visual/out'` → 0（スクリーンショットが git に入っていない）
- [ ] **Step 2: 台帳**: `progress.md` に各タスクの完了、コミット範囲、Ruling（Decisions の判断、台本の値を実行で決めた理由）、保留の Minor を書く。計画が終わったら、台帳の判断をすべて最終メッセージにまとめてからワークスペースを削除する（CLAUDE.md §3）。
- [ ] **Step 3: 最終レビュー**: ブランチ全体を `sonnet` でレビューする（Review Focus の 5 点）。指摘は 1 段上のモデルで直す。
- [ ] **Step 4: 報告**: 実行したものだけを「確認済み」と書く。次は NOT RUN と明記する: GitHub Actions 上の実行、Ubuntu ランナーでの `xdotool` / Mesa の挙動、法務確認、Godot エディタ上の操作。

## 確認できなかったこと（計画の時点）

- **CI の実行は未実施（NOT RUN）。** GitHub Actions はこの環境では動かせない。ローカルで同じコマンドを実行して確認する（Task 7、8）。ランナー固有の差（Ubuntu、Mesa、`xdotool`、`actions/*` のバージョン）は初回の CI で初めてわかる。
- **法務確認は未実施。** LICENSE の文面は独自で、弁護士の確認をしていない。著作権者の名義と準拠法も未決（設計書の未決事項 2、3）。
- **Godot ヘッドレス以外の実行は、この計画を書く時点では未実施（NOT RUN）。** ヘッドレス起動と、Xvfb + `gl_compatibility` での描画（地面が写ること）は事前に確かめたが、`xdotool` の実入力が窓に届くか、捕捉中のマウスのクリックが届くかは Task 6 で初めて確かめる。
- Godot の公式 zip の URL は HTTP 200 を確認した。zip の中身の構成は未確認（Task 7 Step 4 で確かめる）。
