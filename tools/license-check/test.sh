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
# 6. 複数の行に当たるときは、最も長く一致する行の分類を使う（LICENSE の定め）。
#    ENGINE の mods/base/ の下に GAME の 1 ファイルを置いたとき、分類は GAME になる（#106）
T6="$(mktemp -d)"
git -C "$T6" init -q
printf '[ENGINE] LICENSE\n[ENGINE] mods/base/\n[GAME] mods/base/skin.json\n' > "$T6/LICENSE"
mkdir -p "$T6/mods/base"; echo a > "$T6/mods/base/a.json"; echo s > "$T6/mods/base/skin.json"
git -C "$T6" add -A
out="$("$CHECK" --list "$T6" 2>/dev/null)" || { echo "FAIL: 最長一致の分類で失敗"; rm -rf "$T6"; exit 1; }
printf '%s\n' "$out" | grep -qxF $'GAME\tmods/base/skin.json' || { echo "FAIL: 最長一致の行（GAME）が効かない: $out"; rm -rf "$T6"; exit 1; }
printf '%s\n' "$out" | grep -qxF $'ENGINE\tmods/base/a.json' || { echo "FAIL: 短い行（ENGINE）の分類が変わった: $out"; rm -rf "$T6"; exit 1; }
rm -rf "$T6"

# 7. 同じパスに [ENGINE] と [GAME] の両方がある（同じ長さで矛盾する）ときは、別表の衝突として 1（#187）
T7="$(mktemp -d)"
git -C "$T7" init -q
printf '[ENGINE] LICENSE\n[ENGINE] tools/DevKit/\n[GAME] tools/DevKit/\n' > "$T7/LICENSE"
mkdir -p "$T7/tools/DevKit"; echo x > "$T7/tools/DevKit/x.cs"
git -C "$T7" add -A
set +e; "$CHECK" "$T7" >/dev/null 2>"$T7.err"; rc=$?; set -e
[ "$rc" -eq 1 ] && grep -q '別表の衝突' "$T7.err" || { echo "FAIL: 同じパスの矛盾を検出しない rc=$rc"; cat "$T7.err"; rm -rf "$T7" "$T7.err"; exit 1; }
rm -rf "$T7" "$T7.err"

echo "OK: license-check のテスト 7 件"
