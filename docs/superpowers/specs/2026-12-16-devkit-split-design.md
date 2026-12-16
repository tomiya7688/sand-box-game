# 開発者ツールとゲーム本体の分離 設計（案）

## 目的
開発者用の仕組み（見た目の台本、撮影、パリティ検査、台本の検査）を、ゲーム本体から分ける。ゲーム本体は、開発用の環境変数や台本に依存しない。

## 現状（分離が必要な箇所）
- `src/Godot/VisualCheckHarness.cs`、`src/Godot/Visual/WaterParityCheck.cs`: 台本と検査の実行（Godot 側）。
- `src/Godot/Main.cs`: `SANDBOX_MODS_DIR`、台本用の `VisualCheckGraphics` を環境変数から読む。
- `src/Godot/Art/ArtSavePanel.cs`: `SANDBOX_ART_DIR` で保存先を切り替える（アートエディタの保存先は、ゲーム本体の機能として残す）。
- `src/Core/Verification/`（8 ファイル）: 台本の解析と検査。Core（エンジン）の中にあるが、ゲームの実行には使わない。

## 方針（提案）
1. **台本と検査を `tools/DevKit/` に移す**: `src/Core/Verification/` を DevKit のプロジェクトへ移し、Core はゲームの実行だけを持つ。
2. **Godot 側の開発用の処理を DevKit に移す**: `VisualCheckHarness.cs`、`WaterParityCheck.cs` を DevKit（Godot を参照する別プロジェクト）へ移す。
3. **環境変数の読み取りを、ゲーム本体から外す**: `Main.cs` は、起動時の設定（モードのフォルダ、画質の指定）を受け取る形にする。読み取りは開発用の起動口（DevKit）が行う。
4. **アートエディタの保存先**: 保存先はゲーム本体が決める既定値のままにする。切り替えは、DevKit が設定を渡す形にする。
5. **ライセンス**: DevKit は ENGINE（コピー自由）。ゲーム固有の内容だけが GAME。

## 判断が要る点（承認をお願いします）
- **A. 台本と検査（`src/Core/Verification/`）を DevKit に移す**: 推奨。Core のテストは台本に依存するので、テストも DevKit 側へ移すか、参照だけを残すかを決める必要がある。
- **B. Godot の起動口**: 推奨は「DevKit に専用の起動シーンを持つ」。ゲーム本体の `Main` は、設定を受け取るだけにする。
- **C. 環境変数**: 推奨は「DevKit の起動口だけが読む」。ゲーム本体は読まない。

### 承認と実装の記録
- A（承認済み）: 台本と検査は `tools/DevKit/Verification/`（名前空間は `SandBox.Core` のまま。Ruling A1）。Verification を使うテストは `tests/Core.Tests` に残し、DevKit を参照する（Ruling A2）。
- B（承認済み）: 専用の起動シーンは `tools/DevKit/Godot/`（DevEntry）。`Main` は `GameConfig` を受け取るだけ。
- C（承認済み）: 環境変数は DevKit の起動口（`tools/DevKit/Godot/DevEntry.cs`）だけが読む。`tools/devkit-boundary-check.sh` が `src/` の `GetEnvironmentVariable` を検出する。

### 使い方（分離後）
- DevKit の場所: `tools/DevKit/`（Verification、Godot の起動口）。
- visual-check: `SANDBOX_GRAPHICS=high tools/visual-check/run.sh tests/visual/scenarios/<台本>.json <出力先>`（スクリプトの場所は従来どおり `tools/visual-check/run.sh`）。

## 範囲の外
- 地形生成の開発用切り替え（草の横線の実験）は、この分離の後に行う。
- 見た目の変更そのものは含まない（挙動を変えない分離）。
