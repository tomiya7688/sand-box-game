#!/usr/bin/env bash
# 開発用（tools/DevKit）とゲーム本体（src/）の境界を検査する。
# 終了コード: 0 = 違反なし、1 = 違反あり、2 = 実行できない。
set -euo pipefail
ROOT="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)}"
command -v git >/dev/null || { echo "git が必要です" >&2; exit 2; }
git -C "$ROOT" rev-parse --git-dir >/dev/null 2>&1 || { echo "git リポジトリではありません: $ROOT" >&2; exit 2; }

bad=0

# --untracked: 追跡されていない新規ファイルも検査する（git grep は既定では見ない）。

# 検査 1: src/ に環境変数の読取りを残さない（開発用の設定は DevKit だけが読む）
hits="$(git -C "$ROOT" grep --untracked -n -E "GetEnvironmentVariable|OS\.GetEnvironment" -- src/ || true)"
if [ -n "$hits" ]; then
  echo "違反 1: src/ に GetEnvironmentVariable がある:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 2: src/ に開発用の名前（VisualCheck、WaterParity、SANDBOX_）を出さない
hits="$(git -C "$ROOT" grep --untracked -n -E "VisualCheck|WaterParity|SANDBOX_" -- src/ || true)"
if [ -n "$hits" ]; then
  echo "違反 2: src/ に開発用の名前がある:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 2b: src/ に DevKit の固有の型名を出さない（using 検査は namespace が SandBox.Core のため効かない。Ruling A1）
hits="$(git -C "$ROOT" grep --untracked -n -w -E "DevEntry|EmptyWorldGenerator|VisualCheckHarness|VisualCheckArgs|VisualCheckGraphics|VisualCheckResult|WaterParityCheck|ScenarioJson|ScenarioSetup|ScenarioStep|ScenarioFormatException|ScreenProbe|ImageMeanColorExpect|ExpectationEvaluator|IGameProbe|IImageProbe" -- src/ || true)"
if [ -n "$hits" ]; then
  echo "違反 2b: src/ に DevKit の型名がある:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 2c: src/ でコマンドライン引数を読まない（開発用の起動口は DevKit の DevEntry だけ）
hits="$(git -C "$ROOT" grep --untracked -n -E "GetCommandLineArgs|GetCmdlineArgs|GetCmdlineUserArgs" -- src/ || true)"
if [ -n "$hits" ]; then
  echo "違反 2c: src/ がコマンドライン引数を読んでいる:" >&2
  echo "$hits" >&2
  bad=1
fi

# 検査 3: src/Core は DevKit を ProjectReference で参照しない（逆方向だけ許す）。
#         src/ は DevKit の namespace（using）を使わない。
#         InternalsVisibleTo は設計上の宣言なので、この検査の対象外。
hits="$(git -C "$ROOT" grep --untracked -n -E 'ProjectReference[^>]*DevKit' -- src/Core/ || true)"
if [ -n "$hits" ]; then
  echo "違反 3: src/Core が DevKit を ProjectReference している:" >&2
  echo "$hits" >&2
  bad=1
fi
hits="$(git -C "$ROOT" grep --untracked -n -E '^[[:space:]]*(global[[:space:]]+)?using[[:space:]]+(static[[:space:]]+|[A-Za-z_][A-Za-z0-9_]*[[:space:]]*=[[:space:]]*)?SandBox\.DevKit' -- src/ || true)"
if [ -n "$hits" ]; then
  echo "違反 3: src/ が DevKit の using を使っている:" >&2
  echo "$hits" >&2
  bad=1
fi

if [ "$bad" -ne 0 ]; then exit 1; fi
echo "境界の検査: 違反なし"
