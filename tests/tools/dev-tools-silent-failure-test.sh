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

# (d) 偽の dotnet / godot を一時フォルダに置き、PATH は「偽の道具の場所 + /usr/bin:/bin」だけにする（host の dotnet・godot の配置に依らない）。
#     VC_INNER=1 で再実行（ビルド・仮想ディスプレイ）を飛ばす。偽の godot は印を残して即終了する。
D="$T/d"; mkdir -p "$D/bin" "$D/nogodot" "$D/x"
printf '#!/usr/bin/env bash\nexit 0\n' > "$D/bin/dotnet"
cp "$D/bin/dotnet" "$D/nogodot/dotnet"
printf '#!/usr/bin/env bash\n: > "%s"\nexit 0\n' "$D/used" > "$D/bin/godot"
chmod +x "$D/bin/dotnet" "$D/nogodot/dotnet" "$D/bin/godot"
printf '{"steps":[]}' > "$D/s.json"
# (d1) PATH に godot があれば、それを使う（GODOT 未設定）。偽の godot が走った印があり、「見つからない」で止まらない（終了 3）
rm -f "$D/used"
out="$(env -u GODOT -u DOTNET_ROOT VC_INNER=1 PATH="$D/bin:/usr/bin:/bin" timeout 60 bash "$ROOT/tools/visual-check/run.sh" "$D/s.json" "$D/out" 2>&1)"; rc=$?
if [ -e "$D/used" ] && [ "$rc" -eq 3 ]; then ok "(d1) PATH の godot を使う（終了 3: 偽の godot が即終了）"; else ng "(d1) 期待 印あり・終了 3（実際 $rc, 印: $([ -e "$D/used" ] && echo あり || echo なし): $out）"; fi
# (d2) GODOT 未設定・PATH に godot 無し: 2 で止まり、原因を示す
out="$(env -u GODOT -u DOTNET_ROOT VC_INNER=1 PATH="$D/nogodot:/usr/bin:/bin" timeout 60 bash "$ROOT/tools/visual-check/run.sh" "$D/s.json" "$D/out" 2>&1)"; rc=$?
if [ "$rc" -eq 2 ] && echo "$out" | grep -q "Godot が見つからない"; then ok "(d2) Godot 無し: 2 で原因を示す"; else ng "(d2) 期待 2 と原因（実際 $rc: $out）"; fi
# (d3) GODOT が存在しない場所を指す: 2
out="$(env -u DOTNET_ROOT VC_INNER=1 GODOT=/nonexistent/godot PATH="$D/bin:/usr/bin:/bin" timeout 60 bash "$ROOT/tools/visual-check/run.sh" "$D/s.json" "$D/out" 2>&1)"; rc=$?
if [ "$rc" -eq 2 ] && echo "$out" | grep -q "Godot が見つからない"; then ok "(d3) GODOT が存在しない: 2"; else ng "(d3) 期待 2（実際 $rc: $out）"; fi

[ "$fail" -eq 0 ] && echo "dev-tools-silent-failure 試験: すべて合格" || echo "dev-tools-silent-failure 試験: 失敗"
exit "$fail"
