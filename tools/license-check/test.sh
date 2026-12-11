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
