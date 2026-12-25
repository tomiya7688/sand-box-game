#!/usr/bin/env bash
# tools/devkit-boundary-check.sh は git grep が失敗したとき（該当なしではなく道具の失敗）、
# 違反なし（0）として合格にせず、実行できない（2）で終わること を確かめる。
# 終了コード: 0 = 合格、1 = 失敗
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CHECK="$HERE/../../tools/devkit-boundary-check.sh"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT

# 偽の git: grep だけ 128（致命的な失敗）で落とす。それ以外は本物の git へ渡す
REAL_GIT="$(command -v git)"
mkdir -p "$T/bin" "$T/repo/src/Core"
cat > "$T/bin/git" <<EOS
#!/usr/bin/env bash
[ "\${3:-}" = grep ] && { echo "fatal: 偽の失敗" >&2; exit 128; }
exec "$REAL_GIT" "\$@"
EOS
chmod +x "$T/bin/git"
"$REAL_GIT" -C "$T/repo" init -q
echo 'namespace SandBox.Core { class A { } }' > "$T/repo/src/Core/A.cs"
"$REAL_GIT" -C "$T/repo" add -A

out="$(PATH="$T/bin:$PATH" bash "$CHECK" "$T/repo" 2>&1)"; rc=$?
if [ "$rc" -eq 2 ]; then
  echo "ok: git grep の失敗は 2（実際 $rc）"
  echo "devkit-boundary-check の git 失敗の試験: すべて合格"
else
  echo "FAIL: git grep の失敗は 2 のはず（実際 $rc）"
  echo "$out" | sed 's/^/    /'
  echo "devkit-boundary-check の git 失敗の試験: 失敗"
  exit 1
fi
