#!/usr/bin/env bash
# 出力した Linux 版を仮想の画面（xvfb）で起動し、mods を読んで新しいワールドを保存できることを確かめる（#532）。
# 使い方: bash tools/export/smoke.sh <出力フォルダ>   終了コード: 0 合格 / 1 不合格
set -euo pipefail
app="$(cd "$1" && pwd)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
# 出力フォルダだけで動くことを見るため、別の場所から起動する。保存先は一時フォルダ
world="$tmp/data/godot/app_userdata/SandBoxGame/world"
# チャンクの保存を早く見るため、定期保存の間隔だけ短くする
mkdir -p "$world"; echo '{"saveIntervalSeconds": 3}' > "$world/autosave.json"
command -v xvfb-run >/dev/null || { echo "xvfb-run が必要です" >&2; exit 2; }
# 画面と実行ファイルをまとめて止められるように、別のプロセスグループで起動する
set -m
(cd "$tmp" && XDG_DATA_HOME="$tmp/data" exec xvfb-run -a "$app/SandBoxGame.x86_64" --rendering-driver opengl3 > "$tmp/log" 2>&1) &
pid=$!
set +m
saved=0
for _ in $(seq 1 180); do
  if [ -f "$world/world.json" ] && compgen -G "$world/chunk_*.sbch" >/dev/null; then saved=1; break; fi
  kill -0 "$pid" 2>/dev/null || break
  sleep 1
done
running=0
kill -- "-$pid" 2>/dev/null && running=1
wait "$pid" 2>/dev/null || true
[ "$saved" = 1 ] && [ "$running" = 1 ] || { tail -30 "$tmp/log"; echo "FAIL: 起動してワールドを保存できない" >&2; exit 1; }
if grep -E 'mods フォルダ|SCRIPT ERROR|Unhandled|Exception' "$tmp/log"; then echo "FAIL: mods の読み込みか実行で失敗" >&2; exit 1; fi
echo "ok: 出力版が起動してワールドを保存した"
