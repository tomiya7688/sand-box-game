#!/usr/bin/env bash
# LICENSE の別表で、git 管理下のすべてのファイルを [ENGINE] か [GAME] に分類できるか確かめる。
# 複数の行に当たるときは、最も長く一致する行の分類を使う（LICENSE の定め）。
# 使い方: check.sh [--list] [ROOT]   --list は「分類<TAB>パス」を標準出力に出す（確認用）。
# 終了コード: 0 = すべて分類済み、1 = 未分類あり、2 = 実行できない。
set -euo pipefail
LIST_MODE=0
if [ "${1:-}" = --list ]; then LIST_MODE=1; shift; fi
ROOT="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
LICENSE_FILE="$ROOT/LICENSE"
[ -f "$LICENSE_FILE" ] || { echo "LICENSE が無い: $LICENSE_FILE" >&2; exit 2; }
command -v git >/dev/null || { echo "git が必要です" >&2; exit 2; }

# 別表の行を、分類（TAGS）とパス（PATS）に分けて取り出す
TAGS=(); PATS=()
while IFS= read -r line; do
  tag="${line%%]*}"; tag="${tag#[}"
  TAGS+=("$tag"); PATS+=("${line#"[$tag] "}")
done < <(grep -E '^\[(ENGINE|GAME)\] ' "$LICENSE_FILE")
[ "${#PATS[@]}" -gt 0 ] || { echo "別表が空です" >&2; exit 2; }

# 同じパスが [ENGINE] と [GAME] の両方に載っていると、長さで決められない矛盾になる（#187）
conflict=0
for ((i = 0; i < ${#PATS[@]}; i++)); do
  for ((j = i + 1; j < ${#PATS[@]}; j++)); do
    if [ "${PATS[i]}" = "${PATS[j]}" ] && [ "${TAGS[i]}" != "${TAGS[j]}" ]; then
      echo "別表の衝突: ${PATS[i]} が [${TAGS[i]}] と [${TAGS[j]}] の両方にある" >&2
      conflict=1
    fi
  done
done
[ "$conflict" -eq 0 ] || exit 1

LIST="$(mktemp)"; trap 'rm -f "$LIST"' EXIT
git -C "$ROOT" ls-files -z > "$LIST" || { echo "git ls-files に失敗" >&2; exit 2; }

bad=0
while IFS= read -r -d '' path; do
  best=-1; cls=""
  for ((k = 0; k < ${#PATS[@]}; k++)); do
    e="${PATS[k]}"
    if [[ "$e" == */ ]]; then
      [[ "$path" == "$e"* ]] || continue
    else
      [[ "$path" == "$e" ]] || continue
    fi
    # 当たった行のうち最も長いものの分類を採る
    if [ "${#e}" -gt "$best" ]; then best=${#e}; cls="${TAGS[k]}"; fi
  done
  if [ "$best" -lt 0 ]; then
    echo "未分類: $path" >&2; bad=1
  elif [ "$LIST_MODE" -eq 1 ]; then
    printf '%s\t%s\n' "$cls" "$path"
  fi
done < "$LIST"

if [ "$bad" -ne 0 ]; then exit 1; fi
[ "$LIST_MODE" -eq 1 ] || echo "ライセンスの分類: すべて分類済み（${#PATS[@]} 行）"
