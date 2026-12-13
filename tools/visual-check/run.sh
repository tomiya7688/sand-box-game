#!/usr/bin/env bash
# 仮想ディスプレイ上で Godot を起動し、xdotool で実際のキーとマウスを送り、画面と状態を検査する。
# 使い方: tools/visual-check/run.sh [台本.json] [出力先]
# 終了コード: 0 合格 / 1 検査の失敗 / 2 道具・引数の不足 / 3 タイムアウトまたは Godot の異常終了
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCENARIO="$(realpath "${1:-$ROOT/tests/visual/scenarios/door.json}")"
OUT="$(realpath -m "${2:-$ROOT/tests/visual/out}")"
GODOT="${GODOT:-/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64}"
export DOTNET_ROOT="${DOTNET_ROOT:-/opt/dotnet}"
export PATH="$DOTNET_ROOT:$PATH"

for t in xvfb-run xdotool jq; do
  command -v "$t" >/dev/null || { echo "$t が必要です" >&2; exit 2; }
done
[ -x "$GODOT" ] || { echo "Godot が見つからない: $GODOT（GODOT で指定）" >&2; exit 2; }
[ -f "$SCENARIO" ] || { echo "台本が無い: $SCENARIO" >&2; exit 2; }

# 仮想ディスプレイの中で自分自身を再実行する
if [ -z "${VC_INNER:-}" ]; then
  if [ "${SKIP_BUILD:-0}" != 1 ]; then dotnet build "$ROOT/SandBoxGame.csproj" --nologo -v q; fi
  VC_INNER=1 exec xvfb-run -a -s "-screen 0 1280x720x24" "$0" "$SCENARIO" "$OUT"
fi

rm -rf "$OUT"; mkdir -p "$OUT/cmd" "$OUT/done"
DATA="$(mktemp -d)"
# 検査はエンジン部分（mods/base）だけで動かす。ゲーム内容（mods/demo など）の有無で結果が変わらないようにする
MODS_ONLY_BASE="$(mktemp -d)"; cp -r "$ROOT/mods/base" "$MODS_ONLY_BASE/base"
# 見た目の確認用の mod（tests/visual/fixtures/mods）があれば、一緒に読ませる
[ -d "$ROOT/tests/visual/fixtures/mods" ] && cp -r "$ROOT/tests/visual/fixtures/mods/." "$MODS_ONLY_BASE/"
export SANDBOX_MODS_DIR="$MODS_ONLY_BASE"
trap 'rm -rf "$DATA" "$MODS_ONLY_BASE"; [ -n "${GPID:-}" ] && kill "$GPID" 2>/dev/null || true' EXIT
wait_file() { # ファイル 秒
  local f="$1" n=$(( $2 * 10 ))
  while [ ! -e "$f" ] && [ "$n" -gt 0 ]; do
    kill -0 "$GPID" 2>/dev/null || { echo "Godot が終了した" >&2; return 1; }
    sleep 0.1; n=$((n-1))
  done
  [ -e "$f" ]
}

# user:// を一時フォルダに向け、普段のワールドを読み書きしない
XDG_DATA_HOME="$DATA" "$GODOT" --path "$ROOT" --rendering-method gl_compatibility \
  --resolution 1280x720 --position 0,0 \
  -- --visual-check "$SCENARIO" --out "$OUT" > "$OUT/godot.log" 2>&1 &
GPID=$!

wait_file "$OUT/ready" 90 || { echo "起動がタイムアウトした（godot.log を見る）" >&2; exit 3; }
xdotool mousemove 640 360
WID="$(xdotool search --onlyvisible --class Godot 2>/dev/null | head -1 || true)"
[ -n "$WID" ] && xdotool windowfocus "$WID" 2>/dev/null || true
sleep 0.5

N="$(jq '.steps | length' "$SCENARIO")"
for ((i = 0; i < N; i++)); do
  step="$(jq -c ".steps[$i]" "$SCENARIO")"
  kind="$(jq -r 'if has("key") then "key" elif has("click") then "click" elif has("wait") then "wait" elif has("snap") then "snap" else "?" end' <<<"$step")"
  case "$kind" in
    key)
      k="$(jq -r '.key' <<<"$step")"; hold="$(jq -r '.hold_seconds // 0' <<<"$step")"
      if [ "$hold" = 0 ]; then xdotool key "$k"; else xdotool keydown "$k"; sleep "$hold"; xdotool keyup "$k"; fi ;;
    click)
      b="$(jq -r '.click' <<<"$step")"; xdotool click "$([ "$b" = left ] && echo 1 || echo 3)" ;;
    wait) sleep "$(jq -r '.wait' <<<"$step")" ;;
    snap)
      echo "$i" > "$OUT/cmd/$i"
      wait_file "$OUT/done/$i" 60 || { echo "snap $i がタイムアウトした" >&2; exit 3; } ;;
    *) echo "不明な手順: $step" >&2; exit 2 ;;
  esac
done

import -window root "$OUT/screen-final.png" 2>/dev/null || true
touch "$OUT/cmd/finish"
wait "$GPID" && rc=0 || rc=$?
GPID=
if [ ! -f "$OUT/result.json" ]; then echo "result.json が無い（godot.log を見る）" >&2; exit 3; fi
jq -r '"結果: " + (if .passed then "合格" else "不合格" end) + " (" + .scenario + ")"' "$OUT/result.json"
[ "$rc" -eq 0 ] && exit 0 || exit 1
