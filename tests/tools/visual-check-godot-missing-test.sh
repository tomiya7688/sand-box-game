#!/usr/bin/env bash
# tools/visual-check/run.sh が Godot を見つけられないとき、終了コード 2 で止まり、GODOT の指定を言うことを確かめる（#494）。
# 既定の場所（/opt/godot/...）は機械ごとに違うので、GODOT に無い場所を指して、探索の後の失敗を作る。
# 道具（xvfb-run・xdotool）は偽物にして、仮想ディスプレイが無くても試験できるようにする。
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RUN="$HERE/../../tools/visual-check/run.sh"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
fail=0

mkdir -p "$T/bin"
printf '#!/usr/bin/env bash\nexec "$@"\n' > "$T/bin/xvfb-run"
printf '#!/usr/bin/env bash\nexit 0\n' > "$T/bin/xdotool"
chmod +x "$T/bin/xvfb-run" "$T/bin/xdotool"
printf '{"steps":[]}' > "$T/s.json"

out="$(GODOT="$T/no-such-godot" SKIP_BUILD=1 PATH="$T/bin:$PATH" bash "$RUN" "$T/s.json" "$T/out" 2>&1)"; rc=$?
if [ "$rc" -eq 2 ]; then echo "ok: Godot が無いときは 2（実際 $rc）"
else echo "FAIL: Godot が無いときは 2 のはず（実際 $rc）"; echo "$out" | sed 's/^/    /'; fail=1; fi
if grep -q 'Godot が見つからない' <<<"$out" && grep -q 'GODOT' <<<"$out"; then echo "ok: 見つからない理由と GODOT の指定を言う"
else echo "FAIL: 理由と GODOT の指定を言っていない: $out"; fail=1; fi

if [ "$fail" -ne 0 ]; then echo "visual-check の Godot 不在の試験: 失敗"; exit 1; fi
echo "visual-check の Godot 不在の試験: すべて合格"
