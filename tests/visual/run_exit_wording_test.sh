#!/usr/bin/env bash
# tools/visual-check/run.sh の表示と終了コードが食い違わないことを確かめる。
# Godot が起動の途中で終了した（タイムアウトではない）ときは、表示も「タイムアウト」と言ってはいけない。
# 終了コードは台本どおり 3（タイムアウトまたは Godot の異常終了）。
# 時間切れを短くする環境変数は無いので、GODOT に「すぐ終了する偽の Godot」を渡して、起動が完了しない状況を作る。
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

FAKE="$WORK/fake-godot"
printf '#!/usr/bin/env bash\nexit 7\n' > "$FAKE"
chmod +x "$FAKE"

set +e
out="$(GODOT="$FAKE" SKIP_BUILD=1 "$ROOT/tools/visual-check/run.sh" \
  "$ROOT/tests/visual/scenarios/visual-view.json" "$WORK/out" 2>&1)"
rc=$?
set -e

echo "$out"
echo "終了コード: $rc"

fail=0
if [ "$rc" -ne 3 ]; then
  echo "FAIL: 終了コードは 3 のはず（実際 $rc）" >&2
  fail=1
fi
if printf '%s' "$out" | grep -q "Godot が終了した" && printf '%s' "$out" | grep -q "タイムアウト"; then
  echo "FAIL: Godot が終了したのに、表示が「タイムアウト」と言っている" >&2
  fail=1
fi
[ "$fail" -eq 0 ] && echo "PASS: 表示と終了コードが一致している"
exit "$fail"
