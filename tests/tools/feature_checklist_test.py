#!/usr/bin/env python3
"""tools/feature-checklist/check.py の試験（#494）。

一覧の行が読めないとき（インデント、行が 1 つも無い）に「0 件で合格」としないこと、
未調査・書式違反を止めること、一覧が無いときに止めること を確かめる。
一覧ファイルは一時フォルダに作り、本体の docs/ は触らない。
終了コード: 0 = 合格、1 = 失敗。
"""
import importlib.util
import io
import json
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

HERE = Path(__file__).resolve().parent
CHECK = HERE / ".." / ".." / "tools" / "feature-checklist" / "check.py"

spec = importlib.util.spec_from_file_location("check", CHECK)
check = importlib.util.module_from_spec(spec)
spec.loader.exec_module(check)

HEADER = "| 機能 | 状態 | 参照（確かめたゲーム） |\n|---|---|---|\n"


class FeatureChecklistTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.doc = Path(self.tmp.name) / "features.md"
        self._orig = check.DOC
        check.DOC = self.doc

    def tearDown(self):
        check.DOC = self._orig
        self.tmp.cleanup()

    def run_main(self, text=None, stop_active=False):
        if text is not None:
            self.doc.write_text(text, encoding="utf-8")
        stdin = io.StringIO(json.dumps({"stop_hook_active": stop_active}))
        out, err = io.StringIO(), io.StringIO()
        old_stdin = sys.stdin
        sys.stdin = stdin
        try:
            with redirect_stdout(out), redirect_stderr(err):
                rc = check.main()
        finally:
            sys.stdin = old_stdin
        return rc, out.getvalue(), err.getvalue()

    def test_all_implemented_passes(self):
        rc, _, _ = self.run_main(HEADER + "| 扉 | 実装済 | 全作品 |\n")
        self.assertEqual(rc, 0)

    def test_unresearched_row_is_blocked(self):
        rc, _, err = self.run_main(HEADER + "| 扉 | 未調査 | 全作品 |\n")
        self.assertEqual(rc, 2)
        self.assertIn("未調査: 扉", err)

    def test_bad_status_is_blocked(self):
        rc, _, err = self.run_main(HEADER + "| 扉 | たぶん | 全作品 |\n")
        self.assertEqual(rc, 2)
        self.assertIn("書式エラー", err)

    def test_indented_unresearched_row_is_not_skipped(self):
        # 行の先頭に空白があっても項目として数える（#494: 0 件で通っていた）
        rc, _, err = self.run_main(HEADER + "   | 扉 | 未調査 | 全作品 |\n")
        self.assertEqual(rc, 2, err)
        self.assertIn("未調査: 扉", err)

    def test_zero_rows_is_an_error_not_a_pass(self):
        # 行が 1 つも読めないときは、「0 件」で合格にしない（#494）
        rc, _, err = self.run_main("# 見出しだけの一覧\n")
        self.assertEqual(rc, 2, err)

    def test_missing_doc_blocks(self):
        rc, _, err = self.run_main(None)  # ファイルを作らない
        self.assertEqual(rc, 2)
        self.assertIn("無い", err)

    def test_stop_retry_lets_it_through_once(self):
        rc, _, err = self.run_main(HEADER + "| 扉 | 未調査 | 全作品 |\n", stop_active=True)
        self.assertEqual(rc, 0, err)


if __name__ == "__main__":
    unittest.main()
