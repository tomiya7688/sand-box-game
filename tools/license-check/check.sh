#!/usr/bin/env bash
# LICENSE の別表で、git 管理下のすべてのファイルを [ENGINE] か [GAME] に分類できるか確かめる。
set -euo pipefail
ROOT="${1:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
LICENSE_FILE="$ROOT/LICENSE"
[ -f "$LICENSE_FILE" ] || { echo "LICENSE が無い: $LICENSE_FILE" >&2; exit 2; }
command -v git >/dev/null || { echo "git が必要です" >&2; exit 2; }

# 別表の行（[ENGINE] パス / [GAME] パス）だけを取り出す
mapfile -t ENTRIES < <(grep -E '^\[(ENGINE|GAME)\] ' "$LICENSE_FILE" | sed -E 's/^\[(ENGINE|GAME)\] //')
[ "${#ENTRIES[@]}" -gt 0 ] || { echo "別表が空です" >&2; exit 2; }

LIST="$(mktemp)"; trap 'rm -f "$LIST"' EXIT
git -C "$ROOT" ls-files -z > "$LIST" || { echo "git ls-files に失敗" >&2; exit 2; }

bad=0
while IFS= read -r -d '' path; do
  matched=0
  for e in "${ENTRIES[@]}"; do
    if [[ "$e" == */ ]]; then
      [[ "$path" == "$e"* ]] && { matched=1; break; }
    else
      [[ "$path" == "$e" ]] && { matched=1; break; }
    fi
  done
  if [ "$matched" -eq 0 ]; then echo "未分類: $path" >&2; bad=1; fi
done < "$LIST"

if [ "$bad" -ne 0 ]; then exit 1; fi
echo "ライセンスの分類: すべて分類済み（${#ENTRIES[@]} 行）"
