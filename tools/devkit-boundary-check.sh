#!/usr/bin/env bash
# 開発用（tools/DevKit）とゲーム本体（src/）の境界を検査する。
# 終了コード: 0 = 違反なし、1 = 違反あり、2 = 実行できない。
set -euo pipefail
ROOT="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)}"
command -v git >/dev/null || { echo "git が必要です" >&2; exit 2; }
git -C "$ROOT" rev-parse --git-dir >/dev/null 2>&1 || { echo "git リポジトリではありません: $ROOT" >&2; exit 2; }

bad=0

# git grep の結果を HITS に入れる。終了 1 は「該当なし」（空）。それ以外の失敗は道具の失敗として exit 2
# （|| true で握りつぶすと、git が壊れていても「違反なし」で合格になる）。
hits_of() {
  local rc=0 path="${*: -1}"
  # 検査対象のパスが無いと git grep は「該当なし」を返し、違反なしで通ってしまう（#494）。
  if [ ! -e "$ROOT/$path" ]; then
    echo "検査対象のパスが無い: $path（$ROOT）。名前が変わったか、場所が違う可能性があります" >&2
    exit 2
  fi
  HITS="$(git -C "$ROOT" grep "$@")" || rc=$?
  if [ "$rc" -eq 1 ]; then HITS=""
  elif [ "$rc" -ne 0 ]; then echo "git grep が失敗した（終了 $rc）" >&2; exit 2
  fi
}

# --untracked: 追跡されていない新規ファイルも検査する（git grep は既定では見ない）。

# 検査 1: src/ に環境変数の読取りを残さない（開発用の設定は DevKit だけが読む）
hits_of --untracked -n -E "GetEnvironmentVariable|OS\.GetEnvironment" -- src/
hits="$HITS"
if [ -n "$hits" ]; then
  echo "違反 1: src/ に GetEnvironmentVariable がある:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 2: src/ に開発用の名前（VisualCheck、WaterParity、SANDBOX_）を出さない
hits_of --untracked -n -E "VisualCheck|WaterParity|SANDBOX_" -- src/
hits="$HITS"
if [ -n "$hits" ]; then
  echo "違反 2: src/ に開発用の名前がある:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 2b: src/ に DevKit の固有の型名を出さない（using 検査は namespace が SandBox.Core のため効かない。Ruling A1）
hits_of --untracked -n -w -E "DevEntry|EmptyWorldGenerator|VisualCheckHarness|VisualCheckArgs|VisualCheckGraphics|VisualCheckResult|WaterParityCheck|ScenarioJson|ScenarioSetup|ScenarioStep|ScenarioFormatException|ScreenProbe|ImageMeanColorExpect|ExpectationEvaluator|IGameProbe|IImageProbe" -- src/
hits="$HITS"
if [ -n "$hits" ]; then
  echo "違反 2b: src/ に DevKit の型名がある:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 2c: src/ でコマンドライン引数を読まない（開発用の起動口は DevKit の DevEntry だけ）
hits_of --untracked -n -E "GetCommandLineArgs|GetCmdlineArgs|GetCmdlineUserArgs" -- src/
hits="$HITS"
if [ -n "$hits" ]; then
  echo "違反 2c: src/ がコマンドライン引数を読んでいる:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 3: src/Core は DevKit を ProjectReference で参照しない（逆方向だけ許す）。
#         src/ は DevKit の namespace（using）を使わない。
#         InternalsVisibleTo は設計上の宣言なので、この検査の対象外。
hits_of --untracked -n -E 'ProjectReference[^>]*DevKit' -- src/Core/
hits="$HITS"
if [ -n "$hits" ]; then
  echo "違反 3: src/Core が DevKit を ProjectReference している:" >&2
  echo "$hits" >&2
  bad=1
fi
hits_of --untracked -n -E '^[[:space:]]*(global[[:space:]]+)?using[[:space:]]+(static[[:space:]]+|[A-Za-z_][A-Za-z0-9_]*[[:space:]]*=[[:space:]]*)?SandBox\.DevKit' -- src/
hits="$HITS"
if [ -n "$hits" ]; then
  echo "違反 3: src/ が DevKit の using を使っている:" >&2
  echo "$hits" >&2
  bad=1
fi

if [ "$bad" -ne 0 ]; then exit 1; fi
echo "境界の検査: 違反なし"
