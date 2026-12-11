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
# 4. git 管理外（LICENSE だけある）では 2 になる
N="$(mktemp -d)"; trap 'rm -rf "$T" "$N"' EXIT
printf '[ENGINE] LICENSE\n' > "$N/LICENSE"
set +e; GIT_CEILING_DIRECTORIES="$(dirname "$N")" "$CHECK" "$N" >/dev/null 2>&1; rc=$?; set -e
[ "$rc" -eq 2 ] || { echo "FAIL: git 管理外で 2 にならない rc=$rc"; exit 1; }
# 5. 非 ASCII 名のファイルを分類できる（-z で扱う）
git -C "$T" checkout -q -- . 2>/dev/null || true
printf '[ENGINE] LICENSE\n[ENGINE] src/\n[GAME] mods/demo/\n' > "$T/LICENSE"
mkdir -p "$T/mods/demo"; echo d > "$T/mods/demo/日本語.json"; rm -f "$T/extra.txt" "$T/err"
git -C "$T" add -A
"$CHECK" "$T" >/dev/null 2>&1 || { echo "FAIL: 非 ASCII 名を分類できない"; exit 1; }
echo "OK: license-check のテスト 5 件"
