#!/usr/bin/env bash
# 波の式の比較（R4）。仮想ディスプレイ上で Godot の water_parity.gdshader を描き、画素を読み戻して
# Core の WaterWave.Height と比べる。結果は <出力先>/water-parity.json に書く。
# 使い方: tools/visual-check/water-parity.sh [出力先]（既定: tests/visual/out/water-parity）
# 終了コード: 0 一致 / 1 不一致 / 2 道具の不足 / 3 タイムアウトまたは Godot の異常終了
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT="$(realpath -m "${1:-$ROOT/tests/visual/out/water-parity}")"
GODOT="${GODOT:-/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64}"
export DOTNET_ROOT="${DOTNET_ROOT:-/opt/dotnet}"
export PATH="$DOTNET_ROOT:$PATH"

for t in xvfb-run jq; do
  command -v "$t" >/dev/null || { echo "$t が必要です" >&2; exit 2; }
done
[ -x "$GODOT" ] || { echo "Godot が見つからない: $GODOT（GODOT で指定）" >&2; exit 2; }

# 仮想ディスプレイの中で自分自身を再実行する
if [ -z "${WP_INNER:-}" ]; then
  if [ "${SKIP_BUILD:-0}" != 1 ]; then dotnet build "$ROOT/SandBoxGame.csproj" --nologo -v q; fi
  WP_INNER=1 exec xvfb-run -a -s "-screen 0 1280x720x24" "$0" "$OUT"
fi

rm -rf "$OUT"; mkdir -p "$OUT"
DATA="$(mktemp -d)"
trap 'rm -rf "$DATA"' EXIT

# user:// を一時フォルダに向け、普段のワールドを読み書きしない。比較はモッドを読まないので SANDBOX_MODS_DIR は要らない
rc=0
XDG_DATA_HOME="$DATA" timeout 240 "$GODOT" --path "$ROOT" res://tools/DevKit/Godot/DevEntry.tscn --rendering-method gl_compatibility \
  --resolution 1280x720 --position 0,0 \
  -- --water-parity --out "$OUT" > "$OUT/godot.log" 2>&1 || rc=$?

if [ ! -f "$OUT/water-parity.json" ]; then
  echo "water-parity.json が無い（godot.log を見る。終了コード $rc）" >&2
  exit 3
fi
jq -r '"結果: " + (if .passed then "一致" else "不一致" end) + " (許容 " + (.tolerance|tostring) + ", 最大の差 " + (.max_abs_diff|tostring) + ")"' "$OUT/water-parity.json"
jq -r '.times[] | "t=\(.t) 一致=\(.passed) 最大の差=\(.max_abs_diff)"' "$OUT/water-parity.json"
case "$rc" in
  0) exit 0 ;;
  1) exit 1 ;;
  *) echo "Godot が異常終了した（終了コード $rc、godot.log を見る）" >&2; exit 3 ;;
esac
