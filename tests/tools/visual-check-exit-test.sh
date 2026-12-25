#!/usr/bin/env bash
# tools/visual-check/run.sh の終了コードが、道具の失敗と台本の誤りを検査の失敗（1）にしないかを確かめる。
# Godot と xdotool は偽物に差し替える（仮想ディスプレイも Godot も要らない）。
# 終了コード: 0 = すべて合格、1 = 失敗
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
RUN="$HERE/../../tools/visual-check/run.sh"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
fail=0

# 偽の Godot: --out を読み、ready と合格の result.json を書いて正常終了する
cat > "$T/godot" <<'EOS'
#!/usr/bin/env bash
out=""; while [ $# -gt 0 ]; do [ "$1" = --out ] && { out="$2"; shift; }; shift; done
mkdir -p "$out"; : > "$out/ready"; printf '{"passed":true,"scenario":"t"}' > "$out/result.json"
EOS
chmod +x "$T/godot"
# 偽の道具: xvfb-run は素通し、xdotool は FAIL_KEY=1 のとき key を失敗させる
mkdir -p "$T/bin"
printf '#!/usr/bin/env bash\nexec "$@"\n' > "$T/bin/xvfb-run"
cat > "$T/bin/xdotool" <<'EOS'
#!/usr/bin/env bash
[ "${1:-}" = key ] && [ "${FAIL_KEY:-0}" = 1 ] && exit 1
exit 0
EOS
chmod +x "$T/bin/xvfb-run" "$T/bin/xdotool"

run_case() { # 名前 期待 台本の内容 [FAIL_KEY]
  local name="$1" want="$2" json="$3" fk="${4:-0}" rc out
  printf '%s' "$json" > "$T/s.json"
  out="$(VC_INNER=1 GODOT="$T/godot" FAIL_KEY="$fk" PATH="$T/bin:$PATH" bash "$RUN" "$T/s.json" "$T/out" 2>&1)"
  rc=$?
  if [ "$rc" -eq "$want" ]; then
    echo "ok: $name（終了 $rc）"
  else
    echo "FAIL: $name（期待 $want、実際 $rc）"
    echo "$out" | sed 's/^/    /'
    fail=1
  fi
}

# 1. 道具（xdotool）の失敗は、検査の失敗（1）ではなく道具の失敗（2）
run_case "xdotool の失敗は 2" 2 '{"steps":[{"key":"Return"}]}' 1
# 2. 台本の expect_files が配列でないとき、検査を素通りさせず 2
run_case "expect_files の形が違う台本は 2" 2 '{"steps":[],"expect_files":"oops"}'
# 2b. steps が配列でないとき、jq の失敗（終了 5）を漏らさず台本の誤り 2
run_case "steps が数値の台本（jq の失敗）は 2" 2 '{"steps":5}'
# 2c. steps の要素が手順（オブジェクト）でないとき、jq の失敗を漏らさず 2
run_case "steps の要素が数値の台本（jq の失敗）は 2" 2 '{"steps":[5]}'
# 3. 正しい台本は合格（0）のまま
run_case "正しい台本は 0" 0 '{"steps":[{"key":"Return"}]}'

if [ "$fail" -ne 0 ]; then echo "visual-check の終了コードの試験: 失敗"; exit 1; fi
echo "visual-check の終了コードの試験: すべて合格"
