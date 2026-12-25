# クラッシュログ設計（調査メモ）

状態: 調査のみ。コードは変更していない。

## 現状（file:line）

- **警告（画面に出ない）**: `GD.PushWarning` が Main.cs:117, 142, 147, 151-154, 159, 165, 256-271, 302-304, 325, 502, 510, 517, 519-520 にある。PlayerController.cs:388, 421, 430 も同じ。
- **エラー**: `GD.PushError` は PlayerController.cs:392（構造物を置く）と 437（構造物の保存）の catch だけ。
- **画面表示**: GraphicsHud.cs:29-31 `ShowMessage` は 3 秒で消え、`GD.Print` も呼ぶ。Main.cs:205 の HUD は ModLoader の警告より後に作られる（#83）。
- **Core の握りつぶし**: ModLoader.cs:105, 193, 321, 458, 474 は想定外の例外を文字列の警告に変えるだけ。`CorruptFileBackup.cs` は読めないファイルを `.corrupt-` 名へ移すが、理由は残さない。
- **未捕捉例外**: Main.cs の `_Ready`（93）と `_Process`（310）に try/catch は無い。
- **ファイル出力**: `Console.Error`、`user://logs`、`StreamWriter` は src/ に無い。autoload は project.godot に無い。

## 無いもの

- 永続のログファイル。プレイヤーも開発者も、後から警告を読めない。
- 起動失敗と未捕捉例外の記録。
- 重複の抑止。Main.cs:502 だけにある。
- 警告の時刻と発生場所。
- #83 は読込警告を HUD に出す件、#228 は保存・読込の警告の監査。どちらも永続ログは扱っていない。

## 提案

- **場所**: `user://logs/game.log`。Core は Godot を参照しないため、Godot 層が `ProjectSettings.GlobalizePath("user://logs")` で解決して文字列で渡す。
- **回転**: 起動ごとに追記し、1 ファイルが上限を超えたら `game.1.log` へ移す（3 世代）。加えて直近 200 行を `last.log` に上書きで残す。
- **集約**: `PushWarning` / `PushError` / `GD.Print` を `GameLog.Write(level, text)` 1 か所に通す。
- **未捕捉例外**: `_Ready` と `_Process` を try/catch で包んで `GameLog` に書き、再スローする。
- **プレイヤーへの案内**: 警告が出た最初の 1 回だけ「ログは user://logs/game.log」と HUD に出す。

## NOT VERIFIED（未確認）

- Godot 4.3 の既定ログ設定（`debug/file_logging`）と、エンジンが既にログを残すかは未確認。
- 未捕捉例外時に Godot が何を出すかは、実行していない。
- 起動失敗は再現していない（ヘッドレス実行は未実施）。
- `user://` の実パス（OS ごと）は未確認。
- 回転サイズ 3 世代と 200 行は提案値で、性能への影響は未計測。
- 画面での文字の見え方: NOT RUN。
