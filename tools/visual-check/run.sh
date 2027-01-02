#!/usr/bin/env bash
# 仮想ディスプレイ上で Godot を起動し、xdotool で実際のキーとマウスを送り、画面と状態を検査する。
# 使い方: tools/visual-check/run.sh [台本.json] [出力先]
# 終了コード: 0 合格 / 1 検査の失敗 / 2 道具・引数・台本の不足や誤り（xdotool の失敗、台本の JSON の誤りを含む）/ 3 タイムアウトまたは Godot の異常終了
# 環境変数 SANDBOX_GRAPHICS=low|medium|high で撮影のグラフィック設定を選ぶ（既定は medium。CI の合否はこの既定で測る）。
# 環境変数は DevKit の起動口（tools/DevKit/Godot/DevEntry.cs）だけが読む。ゲーム本体（src/）は読まない。
# 読めない値は medium で撮り、Godot の警告に理由を出す。
# VC_READY_TIMEOUT=<秒> で起動の待ち時間を延ばせる（既定 90。並列作業で負荷が高いとき用）。
# VC_WINDOW=<幅>x<高さ> で Godot の窓の大きさを変える（既定 1280x720。例: 800x600。HUD の確認用）。
# 手順 {"close": "stay"} は閉じる要求（×ボタンと同じ処理）を出し、Godot が残ることを確かめる。
# {"close": "exit"} は閉じる要求を出して Godot が終了すること（終了コード 0）を確かめる。exit の後は手順を続けられず、
# result.json は書かれない（終了前の snap の画像で確かめる）。
set -euo pipefail
[[ "${VC_WINDOW:-1280x720}" =~ ^[0-9]+x[0-9]+$ ]] || { echo "VC_WINDOW の形が違う（例: 800x600）: ${VC_WINDOW}" >&2; exit 2; }
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCENARIO="$(realpath "${1:-$ROOT/tests/visual/scenarios/door.json}")"
OUT="$(realpath -m "${2:-$ROOT/tests/visual/out}")"
# 既定の場所を順に探す（#494）。見つからなければ下の確認で、指定の方法を示して 2 で止まる。
if [ -z "${GODOT:-}" ]; then
  for c in /opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64 "$(command -v godot 2>/dev/null || true)"; do
    if [ -n "$c" ] && [ -x "$c" ]; then GODOT="$c"; break; fi
  done
fi
GODOT="${GODOT:-/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64}"
if [ -z "${DOTNET_ROOT:-}" ]; then
  if [ -d /opt/dotnet ]; then DOTNET_ROOT=/opt/dotnet
  elif [ -n "$(command -v dotnet 2>/dev/null || true)" ]; then DOTNET_ROOT="$(dirname "$(readlink -f "$(command -v dotnet)")")"
  else DOTNET_ROOT="$HOME/.dotnet"; fi
fi
export DOTNET_ROOT
export PATH="$DOTNET_ROOT:$PATH"
# 開発用の取り込み（DevKit の Godot 側）を有効にする。出荷ビルドには入らない（#261）
export SANDBOX_DEVKIT=1

# 消してよいフォルダかを、rm -rf の前に確かめる（#185）。
# リポジトリ自身・その親・/・ホーム、追跡ファイルのあるフォルダ（src/ など）は拒否する。
check_dir_safe() { # 名前 パス
  local name="$1" d="$2" rel
  case "$d" in
    /|"$HOME") echo "$name が危険な場所です（$d）。別のフォルダを指定してください" >&2; exit 2 ;;
  esac
  if [[ "$ROOT/" == "$d/"* ]]; then
    echo "$name がリポジトリ自身かその親です（$d）。消せないので別のフォルダを指定してください" >&2; exit 2
  fi
  if [[ "$d" == "$ROOT/"* ]]; then
    rel="${d#"$ROOT"/}"
    if [ -n "$(git -C "$ROOT" ls-files -- "$rel" 2>/dev/null | head -1)" ]; then
      echo "$name に追跡されているファイルがあります（$rel）。消せないので別のフォルダを指定してください" >&2; exit 2
    fi
  fi
}
check_dir_safe "出力先" "$OUT"
if [ -n "${SANDBOX_ART_KEEP:-}" ]; then check_dir_safe "SANDBOX_ART_KEEP" "$(realpath -m "$SANDBOX_ART_KEEP")"; fi

for t in xvfb-run xdotool jq; do
  command -v "$t" >/dev/null || { echo "$t が必要です" >&2; exit 2; }
done
[ -x "$GODOT" ] || { echo "Godot が見つからない: $GODOT（GODOT で指定）" >&2; exit 2; }
[ -f "$SCENARIO" ] || { echo "台本が無い: $SCENARIO" >&2; exit 2; }
jq empty "$SCENARIO" 2>/dev/null || { echo "台本が JSON として読めない: $SCENARIO" >&2; exit 2; }
# steps は手順（オブジェクト）の配列であること。外れると後の jq が終了 5 などで落ち、台本の誤りが別の終了コードになる
jq -e '(.steps // []) | type == "array" and all(.[]; type == "object")' "$SCENARIO" >/dev/null 2>&1 || { echo "台本の steps が手順の配列でない（台本の誤り）: $SCENARIO" >&2; exit 2; }

# xdotool の失敗は道具（または台本のキー名）の失敗。検査の失敗（1）と区別して 2 で終わる
xd() { xdotool "$@" || { echo "xdotool が失敗した（終了 2）: $*" >&2; exit 2; }; }

# 仮想ディスプレイの中で自分自身を再実行する
if [ -z "${VC_INNER:-}" ]; then
  # ビルドの子プロセス（MSBuild のノード・コンパイラ）は flock の fd を引き継ぎ、残ると後の実行のロックを握り続ける。
  # そのため、このビルドでは常駐させない（-nodeReuse:false・UseSharedCompilation=false）
  if [ "${SKIP_BUILD:-0}" != 1 ]; then dotnet build "$ROOT/SandBoxGame.csproj" --nologo -v q -nodeReuse:false -p:UseSharedCompilation=false; fi
  VC_INNER=1 exec xvfb-run -a -s "-screen 0 1280x720x24" "$0" "$SCENARIO" "$OUT"
fi

rm -rf "$OUT"; mkdir -p "$OUT/cmd" "$OUT/done"
DATA="$(mktemp -d)"
# 検査はエンジン部分（mods/base）だけで動かす。ゲーム内容（mods/demo など）の有無で結果が変わらないようにする
MODS_ONLY_BASE="$(mktemp -d)"; cp -r "$ROOT/mods/base" "$MODS_ONLY_BASE/base"
# 見た目の確認用の mod（tests/visual/fixtures/mods）があれば、一緒に読ませる
[ -d "$ROOT/tests/visual/fixtures/mods" ] && cp -r "$ROOT/tests/visual/fixtures/mods/." "$MODS_ONLY_BASE/"
# 台本が "fixture_mods": ["名前", ...] と書いたものだけ、tests/visual/fixtures/extra/<名前>/ の mod を足す（他の台本には影響しない。#207）。
# 各フォルダの中は mod の名前空間のフォルダ（例: extra/longids/longids/blocks）
while IFS= read -r fm; do
  [ -z "$fm" ] && continue
  [ -d "$ROOT/tests/visual/fixtures/extra/$fm" ] || { echo "fixture_mods の $fm が tests/visual/fixtures/extra に無い（台本の誤り）" >&2; exit 2; }
  cp -r "$ROOT/tests/visual/fixtures/extra/$fm/." "$MODS_ONLY_BASE/"
done < <(jq -r '(.fixture_mods // [])[] | strings' "$SCENARIO" 2>/dev/null || true)
export SANDBOX_MODS_DIR="$MODS_ONLY_BASE"
# アートエディタの保存先。既定は一時フォルダ（repo の mods/ を汚さない）。
# SANDBOX_ART_KEEP=<フォルダ> を指定すると、そこに保存して実行の後も残す（保存された PNG を確かめるため）。
if [ -n "${SANDBOX_ART_KEEP:-}" ]; then
  ART_DIR="$(realpath -m "$SANDBOX_ART_KEEP")"; rm -rf "$ART_DIR"; mkdir -p "$ART_DIR"
  KEEP_ART=1
else
  ART_DIR="$(mktemp -d)"
  KEEP_ART=
fi
export SANDBOX_ART_DIR="$ART_DIR"
trap 'rm -rf "$DATA" "$MODS_ONLY_BASE"; [ -z "${KEEP_ART:-}" ] && rm -rf "$ART_DIR"; [ -n "${GPID:-}" ] && kill "$GPID" 2>/dev/null || true; [ -n "${FOCUS_PID:-}" ] && kill "$FOCUS_PID" 2>/dev/null || true' EXIT
# Godot が生きているか。終了した後でも wait するまでは zombie として残り、kill -0 は成功するので状態で見る
alive() { local st; st="$(ps -o stat= -p "$GPID" 2>/dev/null | tr -d ' ')"; [ -n "$st" ] && [ "${st:0:1}" != Z ]; }
wait_file() { # ファイル 秒 作業名
  # 表示は実際の原因に合わせる（Godot が途中で終了した場合は、時間切れとは言わない）。終了コードは呼び出し側が 3 にする
  local f="$1" n=$(( $2 * 10 ))
  while [ ! -e "$f" ] && [ "$n" -gt 0 ]; do
    kill -0 "$GPID" 2>/dev/null || { echo "$3 の途中で Godot が終了した（godot.log を見る）" >&2; return 1; }
    sleep 0.1; n=$((n-1))
  done
  [ -e "$f" ] || { echo "$3 が時間内に終わらなかった（タイムアウト。godot.log を見る）" >&2; return 1; }
}

# user:// を一時フォルダに向け、普段のワールドを読み書きしない
XDG_DATA_HOME="$DATA" "$GODOT" --path "$ROOT" res://tools/DevKit/Godot/DevEntry.tscn --rendering-method gl_compatibility \
  --resolution "${VC_WINDOW:-1280x720}" --position 0,0 \
  -- --visual-check "$SCENARIO" --out "$OUT" > "$OUT/godot.log" 2>&1 &
GPID=$!

wait_file "$OUT/ready" "${VC_READY_TIMEOUT:-90}" "起動" || exit 3
xd mousemove 640 360
WID="$(xdotool search --onlyvisible --class Godot 2>/dev/null | head -1 || true)"
[ -n "$WID" ] && xdotool windowfocus "$WID" 2>/dev/null || true
sleep 0.5

N="$(jq '.steps | length' "$SCENARIO")"
for ((i = 0; i < N; i++)); do
  step="$(jq -c ".steps[$i]" "$SCENARIO")"
  kind="$(jq -r 'if has("key") then "key" elif has("keydown") then "keydown" elif has("keyup") then "keyup" elif has("focus") then "focus" elif has("click") then "click" elif has("wait") then "wait" elif has("snap") then "snap" elif has("move") then "move" elif has("drag") then "drag" elif has("type") then "type" elif has("view") then "view" elif has("close") then "close" else "?" end' <<<"$step")"
  case "$kind" in
    key)
      k="$(jq -r '.key' <<<"$step")"; hold="$(jq -r '.hold_seconds // 0' <<<"$step")"
      if [ "$hold" = 0 ]; then xd key "$k"; else xd keydown "$k"; sleep "$hold"; xd keyup "$k"; fi ;;
    keydown) xd keydown "$(jq -r '.keydown' <<<"$step")" ;;
    keyup) xd keyup "$(jq -r '.keyup' <<<"$step")" ;;
    focus)
      # フォーカスを別の窓（xterm。無ければ作る）へ移す（away）か、Godot の窓へ戻す（back）。#136・#166 の確認用。
      # 窓は、出したプロセス（xterm は FOCUS_PID、Godot は GPID）の pid で探す（クラス名では見つからないことがあった）
      case "$(jq -r '.focus' <<<"$step")" in
        away)
          if [ -z "${FOCUS_WID:-}" ]; then
            xterm -geometry 40x6+0+0 -e sleep 600 >/dev/null 2>&1 & FOCUS_PID=$!
            for _ in $(seq 1 100); do FOCUS_WID="$(xdotool search --onlyvisible --pid "$FOCUS_PID" 2>/dev/null | head -1 || true)"; [ -n "$FOCUS_WID" ] && break; sleep 0.1; done
            [ -n "${FOCUS_WID:-}" ] || { echo "フォーカスを移す窓（xterm）が出なかった（xterm が必要）" >&2; exit 2; }
            sleep 0.5
          fi
          xd windowfocus "$FOCUS_WID"; sleep 0.5 ;;
        back)
          G="$(xdotool search --onlyvisible --pid "$GPID" 2>/dev/null | head -1 || true)"
          [ -n "$G" ] || G="$(xdotool search --onlyvisible --class Godot 2>/dev/null | head -1 || true)"
          [ -n "$G" ] || { echo "Godot の窓が見つからない（フォーカスを戻せない）。pid=$GPID" >&2; xdotool search --name . 2>/dev/null | head -20 | while read -r w; do echo "  窓 $w: $(xdotool getwindowname "$w" 2>/dev/null)" >&2; done; exit 2; }
          xd windowfocus "$G"; sleep 0.5 ;;
        *) echo "focus の値が不明。away か back にしてください（台本の誤り）" >&2; exit 2 ;;
      esac ;;
    click)
      # 値は left / middle / right だけ。知らない値を右クリックに化けさせず、台本の誤りとして止める（#185）
      b="$(jq -r '.click' <<<"$step")"
      case "$b" in
        left) btn=1 ;; middle) btn=2 ;; right) btn=3 ;;
        *) echo "click の値が不明（$b）。left / middle / right のいずれかにしてください（台本の誤り）" >&2; exit 2 ;;
      esac
      xd click "$btn" ;;
    wait) sleep "$(jq -r '.wait' <<<"$step")" ;;
    move)
      mx="$(jq -r '.move[0]' <<<"$step")"; my="$(jq -r '.move[1]' <<<"$step")"
      # マウス取り込み中のカメラは絶対座標の移動では回らないので、先に画面中央（640,360）との差を相対移動で送る。
      # 表示中（アートエディタ）は、続く絶対移動でカーソルが指定の座標に行く。
      xd mousemove_relative -- $((mx - 640)) $((my - 360)); sleep 0.1
      xd mousemove "$mx" "$my" ;;
    drag)
      # from → to を直線で動かす。"via" があれば順に経由する（範囲外へ出て戻る操作など）
      from="$(jq -r '.drag.from | "\(.[0]) \(.[1])"' <<<"$step")" || { echo "drag.from が読めない（台本の誤り）" >&2; exit 2; }
      read -r fx fy <<<"$from"
      xd mousemove "$fx" "$fy"; sleep 0.1
      xd mousedown 1; sleep 0.1
      vias="$(jq -r '(.drag.via // [])[] | "\(.[0]) \(.[1])"' <<<"$step")" || { echo "drag.via が読めない（台本の誤り）" >&2; exit 2; }
      while read -r vx vy; do
        [ -z "$vx" ] && continue
        xd mousemove "$vx" "$vy"; sleep 0.1
      done <<<"$vias"
      xd mousemove "$(jq -r '.drag.to[0]' <<<"$step")" "$(jq -r '.drag.to[1]' <<<"$step")"; sleep 0.1
      xd mouseup 1 ;;
    type) xd type --delay 80 -- "$(jq -r '.type' <<<"$step")" ;;
    snap)
      echo "$i" > "$OUT/cmd/$i"
      wait_file "$OUT/done/$i" 60 "snap $i" || exit 3 ;;
    view)
      # 視点（位置と向き）を変える。ハーネスが移した先の描画が落ち着いてから done を書く
      echo "$i" > "$OUT/cmd/$i"
      wait_file "$OUT/done/$i" 60 "view $i" || exit 3 ;;
    close)
      # 窓を閉じる要求（×ボタンと同じ閉じる要求の処理。Main の保存・警告・終了）を出す。ハーネスが Main に通知し、done を書く（Issue #189）。
      # stay: 閉じず残る（警告が出る）。exit: 終了する（終了コード 0）。窓の枠へ WM_DELETE を送る方法は、Xvfb で Godot に届かなかった
      exp="$(jq -r '.close' <<<"$step")"
      case "$exp" in stay|exit) ;; *) echo "close の値が不明（$exp）。stay か exit にしてください（台本の誤り）" >&2; exit 2 ;; esac
      echo "$i" > "$OUT/cmd/$i"
      n=0
      while [ ! -e "$OUT/done/$i" ] && alive && [ "$n" -lt 600 ]; do sleep 0.1; n=$((n+1)); done
      if [ "$exp" = stay ]; then
        [ -e "$OUT/done/$i" ] || { echo "閉じる要求が処理されなかった（手順 $i。godot.log を見る）" >&2; exit 3; }
        sleep 0.5
        alive || { echo "閉じる要求で Godot が終了した（残るはずだった。手順 $i）" >&2; exit 1; }
        echo "閉じる要求の後も残った（手順 $i）"
      else
        m=0
        while alive && [ "$m" -lt 100 ]; do sleep 0.1; m=$((m+1)); done
        alive && { echo "閉じる要求の後も終了しなかった（手順 $i）" >&2; exit 1; }
        if wait "$GPID"; then crc=0; else crc=$?; fi
        GPID=
        echo "閉じる要求で終了した（手順 $i、終了コード $crc）"
        [ "$crc" -eq 0 ] || { echo "終了コードが 0 ではない（$crc）" >&2; exit 1; }
        EXITED=1
        break
      fi ;;
    *) echo "不明な手順: $step" >&2; exit 2 ;;
  esac
done

if [ -n "${EXITED:-}" ]; then
  # 閉じる要求で終了した台本は result.json を書けない（終了の確認は close の手順で済ませた）。画面の検査は台本の snap の画像で行う
  echo "結果: 合格（閉じる要求での終了を確認。result.json は終了時に書かれないため、snap の画像で確かめる）"
  exit 0
fi
import -window root "$OUT/screen-final.png" 2>/dev/null || true
touch "$OUT/cmd/finish"
wait "$GPID" && rc=0 || rc=$?
GPID=
if [ ! -f "$OUT/result.json" ]; then echo "result.json が無い（godot.log を見る）" >&2; exit 3; fi
jq -r '"結果: " + (if .passed then "合格" else "不合格" end) + " (" + .scenario + ")"' "$OUT/result.json"
# 台本の "expect_files"（SANDBOX_ART_DIR からの相対パス）が全て在るか検査する
files_ok=1
expect_files="$(jq -r '(.expect_files // [])[]' "$SCENARIO")" || { echo "台本の expect_files が読めない（台本の誤り）" >&2; exit 2; }
while read -r f; do
  [ -z "$f" ] && continue
  if [ -s "$ART_DIR/$f" ]; then echo "ファイルあり: $f"; else echo "ファイルが無い: $f" >&2; files_ok=0; fi
done <<<"$expect_files"
# 台本の "expect_png_size"（file, width, height）: PNG のヘッダーから幅と高さを読んで比べる
png_size() { # ファイル → "幅 高さ"（PNG でなければ失敗）
  local f="$1" sig w h
  sig="$(od -An -tx1 -N8 "$f" | tr -d ' \n')"
  [ "$sig" = 89504e470d0a1a0a ] || return 1
  w="$(od -An -tu1 -j16 -N4 "$f" | awk '{print $1*16777216+$2*65536+$3*256+$4}')"
  h="$(od -An -tu1 -j20 -N4 "$f" | awk '{print $1*16777216+$2*65536+$3*256+$4}')"
  echo "$w $h"
}
size_ok=1
expect_sizes="$(jq -r '(.expect_png_size // [])[] | "\(.file)\t\(.width)\t\(.height)"' "$SCENARIO")" || { echo "台本の expect_png_size が読めない（台本の誤り）" >&2; exit 2; }
while IFS=$'\t' read -r sf sw sh; do
  [ -z "$sf" ] && continue
  got="$(png_size "$ART_DIR/$sf" 2>/dev/null || true)"
  if [ "$got" = "$sw $sh" ]; then echo "PNG の大きさ OK: $sf ${sw}x${sh}"
  else
    actual="${got// /x}"; actual="${actual:-不明}"
    echo "PNG の大きさが違う: $sf（期待 ${sw}x${sh}、実際 $actual）" >&2; size_ok=0
  fi
done <<<"$expect_sizes"
[ "$files_ok" -eq 1 ] && [ "$size_ok" -eq 1 ] || exit 1
[ "$rc" -eq 0 ] && exit 0 || exit 1
