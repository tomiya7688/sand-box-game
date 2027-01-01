#!/usr/bin/env bash
# tools/visual-check/run.sh の安全の検査（#185）。
# 1. 出力先（OUT / SANDBOX_ART_KEEP）が、リポジトリ自身・その親・追跡ファイルのあるフォルダのとき、消す前に 2 で止まる。
# 2. クリックの値（left / middle / right）以外は、右クリックに化けず 2 で止まる。
# 本体のリポジトリは消さない。検査は、作業用に複製した git リポジトリの中で行う。
# Godot と xdotool は偽物に差し替える（仮想ディスプレイも Godot も要らない）。
# 終了コード: 0 = すべて合格、1 = 失敗
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SRC_RUN="$HERE/../../tools/visual-check/run.sh"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
fail=0

# 複製したリポジトリ: $T/outer/repo（outer は repo の親）。消されたら作り直す（危険な場合に備える）
REPO="$T/outer/repo"
RUN="$REPO/tools/visual-check/run.sh"
make_repo() {
  rm -rf "$T/outer"
  mkdir -p "$REPO/tools/visual-check" "$REPO/mods/base" "$REPO/src"
  cp "$SRC_RUN" "$RUN"
  echo '{}' > "$REPO/mods/base/base.json"
  echo 'class Keep { }' > "$REPO/src/Keep.cs"
  git -C "$REPO" init -q
  git -C "$REPO" add -A
  git -C "$REPO" -c user.email=t@example.invalid -c user.name=t commit -qm init
}
make_repo

# 偽の Godot: --out を読み、ready と合格の result.json を書いて正常終了する
cat > "$T/godot" <<'EOS'
#!/usr/bin/env bash
out=""; while [ $# -gt 0 ]; do [ "$1" = --out ] && { out="$2"; shift; }; shift; done
mkdir -p "$out"; : > "$out/ready"; printf '{"passed":true,"scenario":"t"}' > "$out/result.json"
EOS
chmod +x "$T/godot"
# 偽の道具: xvfb-run は素通し、xdotool は引数を記録する
mkdir -p "$T/bin"
printf '#!/usr/bin/env bash\nexec "$@"\n' > "$T/bin/xvfb-run"
cat > "$T/bin/xdotool" <<'EOS'
#!/usr/bin/env bash
echo "$*" >> "$XD_LOG"
exit 0
EOS
chmod +x "$T/bin/xvfb-run" "$T/bin/xdotool"
export XD_LOG="$T/xd.log"

# run_case 名前 期待終了コード 台本JSON 出力先 [追加の確認コマンド]
run_case() {
  local name="$1" want="$2" json="$3" out_dir="$4" rc out
  [ -f "$REPO/src/Keep.cs" ] || make_repo
  printf '%s' "$json" > "$T/s.json"
  : > "$XD_LOG"
  out="$(VC_INNER=1 GODOT="$T/godot" SKIP_BUILD=1 PATH="$T/bin:$PATH" bash "$RUN" "$T/s.json" "$out_dir" 2>&1)"
  rc=$?
  if [ "$rc" -eq "$want" ]; then
    echo "ok: $name（終了 $rc）"
  else
    echo "FAIL: $name（期待 $want、実際 $rc）"
    echo "$out" | sed 's/^/    /'
    fail=1
  fi
}

# 消されてはいけないファイルが、今も在ることを確かめる
must_survive() {
  local name="$1"
  if [ -f "$REPO/src/Keep.cs" ] && git -C "$REPO" ls-files --error-unmatch src/Keep.cs >/dev/null 2>&1; then
    echo "ok: $name: リポジトリの追跡ファイルが残っている"
  else
    echo "FAIL: $name: リポジトリの追跡ファイルが消えた"
    fail=1
  fi
}

STEP='{"steps":[{"wait":0}]}'

# 1. 出力先がリポジトリ自身のとき、消す前に 2 で止まる（#185 の主な事故）
run_case "OUT がリポジトリ自身（.）なら 2" 2 "$STEP" "$REPO"
must_survive "OUT = リポジトリ自身"

# 2. 出力先がリポジトリの親のとき 2
run_case "OUT がリポジトリの親なら 2" 2 "$STEP" "$REPO/.."
must_survive "OUT = 親"

# 3. 出力先が追跡ファイルのあるフォルダ（src/）のとき 2
run_case "OUT が追跡ファイルのあるフォルダなら 2" 2 "$STEP" "$REPO/src"
must_survive "OUT = src/"

# 4. 出力先が追跡ファイルのないフォルダ（既定の出力先に相当）は従来どおり通る
run_case "OUT が通常の出力先なら 0" 0 "$STEP" "$REPO/tests/visual/out"

# 5. SANDBOX_ART_KEEP がリポジトリ自身のときも、消す前に 2 で止まる
[ -f "$REPO/src/Keep.cs" ] || make_repo
printf '%s' "$STEP" > "$T/s.json"
out="$(VC_INNER=1 GODOT="$T/godot" SKIP_BUILD=1 SANDBOX_ART_KEEP="$REPO" PATH="$T/bin:$PATH" bash "$RUN" "$T/s.json" "$T/out5" 2>&1)"; rc=$?
if [ "$rc" -eq 2 ]; then echo "ok: SANDBOX_ART_KEEP がリポジトリ自身なら 2（終了 $rc）"
else echo "FAIL: SANDBOX_ART_KEEP がリポジトリ自身なら 2（実際 $rc）"; echo "$out" | sed 's/^/    /'; fail=1; fi
must_survive "SANDBOX_ART_KEEP = リポジトリ自身"

# 6. クリックの値: 既知の値（left / middle / right）は通り、対応するボタン番号で送られる
run_case "click right は通る" 0 '{"steps":[{"click":"right"}]}' "$T/out6"
grep -qx 'click 3' "$XD_LOG" && echo "ok: click right は xdotool の 3 で送られる" || { echo "FAIL: click right が 3 で送られない: $(cat "$XD_LOG")"; fail=1; }
run_case "click middle は通る" 0 '{"steps":[{"click":"middle"}]}' "$T/out6"
grep -qx 'click 2' "$XD_LOG" && echo "ok: click middle は xdotool の 2 で送られる" || { echo "FAIL: click middle が 2 で送られない: $(cat "$XD_LOG")"; fail=1; }

# 7. 知らない値（大文字の Left、綴り違い）は右クリックに化けず 2 で止まる
run_case "click Left（大文字）は 2" 2 '{"steps":[{"click":"Left"}]}' "$T/out7"
run_case "click lfet（綴り違い）は 2" 2 '{"steps":[{"click":"lfet"}]}' "$T/out7"

if [ "$fail" -ne 0 ]; then
  echo "visual-check の安全の試験: 失敗"
  exit 1
fi
echo "visual-check の安全の試験: すべて合格"
