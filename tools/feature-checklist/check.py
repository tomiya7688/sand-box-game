"""普通の機能の一覧を検査する。未調査か書式違反が残っていれば、停止を止める（終了コード 2）。

Stop フックから呼ばれる。停止の再試行（stop_hook_active）では一度だけ通す。
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DOC = ROOT / "docs/superpowers/features/sandbox-common-features.md"
ALLOWED = re.compile(r"^(未調査|実装済|未実装 #\d+|対象外 .+)$")


def rows(text):
    for line in text.splitlines():
        line = line.strip()  # 行頭の空白があっても表の行として数える（#494: 0 件で通っていた）
        if not line.startswith("|") or line.startswith("|---"):
            continue
        cells = [c.strip() for c in line.strip("|").split("|")]
        if len(cells) >= 2 and cells[1] != "状態":
            yield cells[0], cells[1]


def main():
    try:
        stop_active = bool(json.load(sys.stdin).get("stop_hook_active", False))
    except (ValueError, AttributeError):
        stop_active = False

    if not DOC.is_file():
        # 一覧が無いのに「0 件」で通すと、未調査の機能を見落とす（#494）。
        print(f"普通の機能の一覧が無い: {DOC}（CLAUDE.md 8c）。ファイルを戻すか、場所を直してください。", file=sys.stderr)
        return 2
    items = list(rows(DOC.read_text(encoding="utf-8")))
    if not items:
        # 行が 1 つも読めないのに「0 件」で通すと、書式が崩れた一覧を見落とす（#494）
        print(f"普通の機能の一覧に表の行が 1 つも読めない: {DOC}。表の書式を確かめてください。", file=sys.stderr)
        return 2
    todo = [f for f, s in items if s == "未調査"]
    bad = [(f, s) for f, s in items if not ALLOWED.match(s)]
    print(f"機能: {len(items)} 件、未調査: {len(todo)} 件、書式エラー: {len(bad)} 件")
    if not todo and not bad:
        return 0

    lines = [f"  未調査: {f}" for f in todo] + [f"  書式エラー: {f} / {s}" for f, s in bad]
    msg = "普通の機能の一覧に未調査か書式違反が残っている（CLAUDE.md 8c）:\n" + "\n".join(lines)
    if stop_active:
        print(msg + "\n（再試行のため今回は通す。次の作業で必ず解消すること）", file=sys.stderr)
        return 0
    print(msg, file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
