#!/usr/bin/env python3
"""サブエージェント起動の予算ゲート（PreToolUse フック, matcher: Agent）。

CLAUDE.md §2 の使用割合（呼び出し回数の目安）: haiku 90 / sonnet 10 / opus 0（使用量の都合で変更）。
- haiku は常に許可する（目安より多い分には問題ない、という指示どおり）。
- sonnet / opus は、目安の割合を上限とし、超えると拒否する（余裕は 0。MARGIN を参照）。
  ただし、役割の接頭辞がある起動は上限の判定を受けない（計画の作成・設計・修正・大きな差分のレビュー・複雑な作業）。
- 許可したら .superpowers/agent-budget.log に 1 行追記する（この台帳は git 管理外）。

入力: 標準入力に Claude Code のフック JSON（tool_input.model と tool_input.description を見る）。
終了コード 0 で許可、2 で拒否（理由を標準エラーに出す）。
"""
import json
import os
import sys
from datetime import datetime, timezone

TARGET = {"haiku": 0.90, "sonnet": 0.10, "opus": 0.0}
FAMILIES = ("haiku", "sonnet", "opus")
MARGIN = {"haiku": 1.0, "sonnet": 0.0, "opus": 0.0}  # 余裕なし: 目安をそのまま上限にする（必ず守らせる）
MIN_SAMPLE = 10  # これ未満の件数では割合で止めない（序盤の偏りを避ける）
SANCTIONED = {
    "sonnet": ("[plan]", "[design]", "[fix]", "[review-large]"),
    "opus": (),  # opus は使用停止中。接頭辞でも通さない
}


def repo_root() -> str:
    return os.environ.get("CLAUDE_PROJECT_DIR") or os.getcwd()


def log_path() -> str:
    return os.path.join(repo_root(), ".superpowers", "agent-budget.log")


def read_counts() -> dict:
    counts = {"haiku": 0, "sonnet": 0, "opus": 0}
    path = log_path()
    if not os.path.exists(path):
        return counts
    with open(path, encoding="utf-8") as f:
        for line in f:
            parts = line.split()
            if len(parts) >= 2 and parts[1] in counts:
                counts[parts[1]] += 1
    return counts


def family(model: str) -> str:
    """モデル指定を家系（haiku / sonnet / opus）にする。完全な ID（claude-haiku-5-5 など）も受ける（#184）。"""
    if model in FAMILIES:
        return model
    for part in model.replace(".", "-").split("-"):
        if part in FAMILIES:
            return part
    return model


def decide(model: str, description: str, counts: dict) -> tuple[bool, str]:
    model = family(model)
    if model == "haiku":
        return True, ""
    if model not in TARGET:
        return False, (
            f"モデル指定が不明です（{model or '省略'}）。haiku / sonnet / opus のいずれかを明示してください。"
            "省略すると、このセッションの最も高価なモデルが継承されます（CLAUDE.md §2）。"
        )
    if TARGET[model] == 0:
        return False, f"{model} は使用停止中です（使用量の都合で割合 0）。haiku か sonnet で起動してください。"
    if description.startswith(SANCTIONED[model]):
        return True, ""
    total = sum(counts.values())
    if total < MIN_SAMPLE:
        return True, ""
    share = (counts[model] + 1) / (total + 1)
    cap = TARGET[model] + MARGIN[model]
    if share <= cap:
        return True, ""
    tags = " / ".join(SANCTIONED[model])
    return False, (
        f"{model} の使用割合が上限を超えます（起動後 {share:.0%}、上限 {cap:.0%}、"
        f"現在 haiku {counts['haiku']} / sonnet {counts['sonnet']} / opus {counts['opus']}）。"
        f"haiku で起動し直してください。どうしても必要な場合は説明に次の接頭辞を付けてください: {tags}"
    )


def append(model: str, description: str) -> None:
    os.makedirs(os.path.dirname(log_path()), exist_ok=True)
    stamp = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
    safe = " ".join(description.split())[:120]
    with open(log_path(), "a", encoding="utf-8") as f:
        f.write(f"{stamp} {model} {safe}\n")


def main() -> int:
    try:
        payload = json.load(sys.stdin)
    except (json.JSONDecodeError, ValueError):
        return 0  # 入力が読めないときは止めない（フックの障害で作業を止めないため）
    if not isinstance(payload, dict):
        return 0  # オブジェクトでない入力も、読めない入力と同じく止めない（例外で落ちない）
    tool_input = payload.get("tool_input") or {}
    if not isinstance(tool_input, dict):
        return 0
    model = family(str(tool_input.get("model") or "").strip().lower())  # 台帳にも家系で記録する
    description = str(tool_input.get("description") or "").strip()
    if not os.path.exists(log_path()):
        # 台帳が無いと集計が 0 件から始まり、上限が効かない。黙って始めず、理由を出す（#494）。止めはしない
        sys.stderr.write(f"予算の台帳が無いので、使用割合を 0 件から数えます（{log_path()}）。\n")
    ok, reason = decide(model, description, read_counts())
    if not ok:
        sys.stderr.write(reason + "\n")
        return 2
    append(model, description)
    return 0


if __name__ == "__main__":
    sys.exit(main())
