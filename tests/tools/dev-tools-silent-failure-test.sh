#!/usr/bin/env bash
# #494 の残り: 開発者ツールが、欠けた入力で黙って通らず、原因を示して止まることを確かめる。
#   (a) agent-budget/gate.py: 台帳が無いときは空として数え、標準エラーに注意を出す（失敗にしない）
#   (b) feature-checklist/check.py: 先頭に空白のある表の行を、名指しして止める
#   (c) parallel-gate/check.py: worktree の中で CLAUDE_PROJECT_DIR 無しに動いても、本体の backlog を読む
#   (d) visual-check/run.sh: GODOT も PATH の godot も無ければ、原因を示して 2 で止まる
# 終了コード: 0 = 合格、1 = 失敗
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
fail=0

ok()   { echo "ok: $1"; }
ng()   { echo "FAIL: $1"; fail=1; }

# (a) 台帳が無い: 0 で通り、標準エラーに注意が出る
mkdir -p "$T/a"
err="$(echo '{"tool_input":{"model":"sonnet","description":"x"}}' | CLAUDE_PROJECT_DIR="$T/a" python3 "$ROOT/tools/agent-budget/gate.py" 2>&1 >/dev/null)"; rc=$?
if [ "$rc" -eq 0 ] && echo "$err" | grep -q "台帳が無い"; then ok "(a) 台帳が無い: 0 で通り、注意を出す"; else ng "(a) 台帳が無い: 期待 0 と注意（実際 $rc: $err）"; fi

# (b) 先頭に空白のある行: 2 で止まり、行を名指しする。正常な表は 0
mkdir -p "$T/b/tools/feature-checklist" "$T/b/docs/superpowers/features"
cp "$ROOT/tools/feature-checklist/check.py" "$T/b/tools/feature-checklist/"
printf '# t\n\n| 機能 | 状態 |\n|---|---|\n| 水 | 実装済 |\n  | 溶岩 | 未調査 |\n' > "$T/b/docs/superpowers/features/sandbox-common-features.md"
out="$(python3 "$T/b/tools/feature-checklist/check.py" </dev/null 2>&1)"; rc=$?
if [ "$rc" -eq 2 ] && echo "$out" | grep -q "溶岩"; then ok "(b) 先頭に空白のある行: 2 で止まり、行を名指し"; else ng "(b) 期待 2 と行名（実際 $rc: $out）"; fi
printf '# t\n\n| 機能 | 状態 |\n|---|---|\n| 水 | 実装済 |\n' > "$T/b/docs/superpowers/features/sandbox-common-features.md"
python3 "$T/b/tools/feature-checklist/check.py" </dev/null >/dev/null 2>&1; rc=$?
if [ "$rc" -eq 0 ]; then ok "(b) 正常な表: 0"; else ng "(b) 正常な表: 期待 0（実際 $rc）"; fi

# (c) worktree の中、CLAUDE_PROJECT_DIR 無し: 本体の backlog の候補が出る（候補が無い、にならない）
G="$T/c/main"; mkdir -p "$G/.superpowers"
git -C "$G" init -q
git -C "$G" -c user.email=t@example.invalid -c user.name=t commit -q --allow-empty -m init
git -C "$G" worktree add -q --detach "$G/.claude/worktrees/w" HEAD
echo '- [ ] 候補テスト（#494）' > "$G/.superpowers/backlog.md"
out="$(cd "$G/.claude/worktrees/w" && echo '{"stop_hook_active": true}' | env -u CLAUDE_PROJECT_DIR python3 "$ROOT/tools/parallel-gate/check.py" 2>&1)"; rc=$?
if [ "$rc" -eq 0 ] && echo "$out" | grep -q "候補テスト"; then ok "(c) worktree から本体の backlog を読む"; else ng "(c) 期待 0 と候補名（実際 $rc: $out）"; fi

# (d) Godot が無い（GODOT 未設定・PATH に godot 無し）: 2 で止まり、原因を示す。GODOT が存在しない場所なら 2
out="$(env -u GODOT -u DOTNET_ROOT PATH=/usr/bin:/bin bash "$ROOT/tools/visual-check/run.sh" 2>&1)"; rc=$?
if [ "$rc" -eq 2 ] && echo "$out" | grep -q "Godot が見つからない"; then ok "(d) Godot 無し: 2 で原因を示す"; else ng "(d) 期待 2 と原因（実際 $rc: $out）"; fi
out="$(GODOT=/nonexistent/godot bash "$ROOT/tools/visual-check/run.sh" 2>&1)"; rc=$?
if [ "$rc" -eq 2 ] && echo "$out" | grep -q "Godot が見つからない"; then ok "(d) GODOT が存在しない: 2"; else ng "(d) 期待 2（実際 $rc: $out）"; fi

[ "$fail" -eq 0 ] && echo "dev-tools-silent-failure 試験: すべて合格" || echo "dev-tools-silent-failure 試験: 失敗"
exit "$fail"
