"""開発ツールが、入力の欠けや誤りを成功（0）として扱わないことを確かめる（#494）。

- 入力が無い・壊れているときは、0 以外で終わり、理由を標準エラーに出す（Traceback を出さない）。
- 正しい入力のときは、従来どおり 0 で終わる。

実行: python3 -I -m unittest discover -s tests/tools -v
"""
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
GATE = REPO / "tools/agent-budget/gate.py"
FEATURE_CHECK = REPO / "tools/feature-checklist/check.py"
PARALLEL = REPO / "tools/parallel-gate/check.py"
BOUNDARY = REPO / "tools/devkit-boundary-check.sh"
LICENSE = REPO / "tools/license-check/check.sh"


def run(cmd, stdin="", env=None, cwd=None):
    full_env = dict(os.environ)
    full_env.update(env or {})
    return subprocess.run(
        cmd, input=stdin, capture_output=True, text=True,
        env=full_env, cwd=cwd, timeout=120,
    )


class GateBadInput(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp()
        self.env = {"CLAUDE_PROJECT_DIR": self.tmp}

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def gate(self, stdin):
        return run([sys.executable, "-I", str(GATE)], stdin=stdin, env=self.env)

    def test_empty_stdin_is_blocked(self):
        # 予算ゲートは fail closed。入力が読めないときは判定できないので、Agent 呼び出しを止める（#494）。
        r = self.gate("")
        self.assertEqual(r.returncode, 2, "空の入力で Agent 呼び出しを通している")
        self.assertIn("予算の判定ができないため、この Agent 呼び出しは止めます", r.stderr)

    def test_invalid_json_is_blocked(self):
        r = self.gate("not json")
        self.assertEqual(r.returncode, 2, "読めない入力で Agent 呼び出しを通している")
        self.assertIn("予算の判定ができないため、この Agent 呼び出しは止めます", r.stderr)

    def test_json_array_is_rejected_without_traceback(self):
        r = self.gate("[1, 2]")
        self.assertNotEqual(r.returncode, 0)
        self.assertNotIn("Traceback", r.stderr, "例外の Traceback を出している")

    def test_valid_haiku_input_passes(self):
        r = self.gate('{"tool_input": {"model": "haiku", "description": "x"}}')
        self.assertEqual(r.returncode, 0, r.stderr)


class FeatureChecklistBadInput(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        # check.py は自分の場所から ROOT を決めるので、同じ相対位置に置く
        (self.tmp / "tools/feature-checklist").mkdir(parents=True)
        shutil.copy(FEATURE_CHECK, self.tmp / "tools/feature-checklist/check.py")
        (self.tmp / "docs/superpowers/features").mkdir(parents=True)
        self.doc = self.tmp / "docs/superpowers/features/sandbox-common-features.md"

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def check(self, stdin=""):
        return run([sys.executable, "-I", str(self.tmp / "tools/feature-checklist/check.py")], stdin=stdin)

    def test_missing_document_is_rejected(self):
        r = self.check()
        self.assertNotEqual(r.returncode, 0)
        self.assertTrue(r.stderr.strip())

    def test_document_without_rows_is_rejected(self):
        self.doc.write_text("# none\n", encoding="utf-8")
        r = self.check()
        self.assertNotEqual(r.returncode, 0, "行が 1 つも無い一覧を成功にしている")
        self.assertTrue(r.stderr.strip())

    def test_document_without_rows_passes_with_warning_on_stop_retry(self):
        # 停止の再試行（stop_hook_active）では、他の停止検査と同じく一度だけ通し、警告を出す（#494）。
        self.doc.write_text("# none\n", encoding="utf-8")
        r = self.check(stdin='{"stop_hook_active": true}')
        self.assertEqual(r.returncode, 0, "再試行なのに行の無い一覧で止め続けている")
        self.assertTrue(r.stderr.strip(), "警告が標準エラーに無い")

    def test_header_only_table_is_rejected(self):
        self.doc.write_text("| 機能 | 状態 |\n|---|---|\n", encoding="utf-8")
        r = self.check()
        self.assertNotEqual(r.returncode, 0, "見出しだけの表を成功にしている")

    def test_valid_document_passes(self):
        self.doc.write_text("| 機能 | 状態 | 参照 |\n|---|---|---|\n| 扉 | 実装済 | 全作品 |\n",
                            encoding="utf-8")
        r = self.check()
        self.assertEqual(r.returncode, 0, r.stderr)


class ParallelGateBadInput(unittest.TestCase):
    def test_empty_stdin_does_not_pass(self):
        tmp = tempfile.mkdtemp()
        try:
            r = run([sys.executable, "-I", str(PARALLEL)], stdin="", env={"CLAUDE_PROJECT_DIR": tmp})
            self.assertNotEqual(r.returncode, 0, "入力が無いのに並列の確認を通している")
        finally:
            shutil.rmtree(tmp, ignore_errors=True)


class BoundaryBadInput(unittest.TestCase):
    def test_missing_directory_is_rejected(self):
        tmp = tempfile.mkdtemp()
        try:
            r = run(["bash", str(BOUNDARY), os.path.join(tmp, "nope")])
            self.assertNotEqual(r.returncode, 0)
        finally:
            shutil.rmtree(tmp, ignore_errors=True)

    def test_non_git_directory_is_rejected(self):
        tmp = tempfile.mkdtemp()
        try:
            r = run(["bash", str(BOUNDARY), tmp])
            self.assertNotEqual(r.returncode, 0)
        finally:
            shutil.rmtree(tmp, ignore_errors=True)

    def test_valid_repository_passes(self):
        r = run(["bash", str(BOUNDARY), str(REPO)])
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)


class LicenseBadInput(unittest.TestCase):
    def test_missing_directory_is_rejected(self):
        tmp = tempfile.mkdtemp()
        try:
            r = run(["bash", str(LICENSE), os.path.join(tmp, "nope")])
            self.assertNotEqual(r.returncode, 0)
        finally:
            shutil.rmtree(tmp, ignore_errors=True)

    def test_license_without_table_is_rejected(self):
        tmp = tempfile.mkdtemp()
        try:
            subprocess.run(["git", "-C", tmp, "init", "-q"], check=True)
            Path(tmp, "LICENSE").write_text("no table here\n", encoding="utf-8")
            r = run(["bash", str(LICENSE), tmp])
            self.assertNotEqual(r.returncode, 0, "別表の無い LICENSE を成功にしている")
        finally:
            shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    unittest.main()
