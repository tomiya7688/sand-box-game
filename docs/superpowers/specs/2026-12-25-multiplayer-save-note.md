# 複数人編集を見越した保存形式のメモ（ネットワーク無し）

調査のみ。コードは変更していない。既知の件: #143（読込失敗で編集を捨てる）、#167（チャンク保存失敗でも world.json が進む）、#198（分割保存で world.json だけ先に進む）。

## 単一の書き手を前提にしている箇所

- `ChunkSerializer.cs:10` `Version = 3`。ヘッダに改訂番号も書き手の識別子も無い（:60-64）。
- `ChunkSerializer.cs:165` 読めるのは v1〜3 だけ。新形式は旧ビルドで破損扱いになり、退避される。
- `WorldSaveService.cs:59` 一時ファイルが `path + ".tmp"` 固定。二人が同時に書くと衝突する。
- `WorldSaveService.cs:81` `File.Move(..., overwrite: true)` は後勝ち。書く前に保存済みの版と比べない。
- `WorldSaveService.cs:44-57` 上書き前の確認は「読めなかったチャンク」だけ。版の食い違いは見ていない。
- `WorldInfoStore.cs:60-64` world.json は 1 ファイルの全体上書き。TickCount と位置が一組で、版も書き手も無い（`WorldInfo.cs:214`）。

## 最小の変更（単一プレイヤーの保存を読めたまま保つ）

1. チャンク: 版を 4 に上げ、CZ の後に `uint64 Revision` を足す。読込は v1〜3 を Revision = 0 として扱う。
2. world.json: 任意項目 `FormatVersion` と `Revision` を足す。`FindMissingField`（`WorldInfoStore.cs:152`）の必須項目は増やさないので、既存の world.json は読める。
3. 保存時は「読んだ Revision と、ファイルの Revision が一致するときだけ置き換える」。一致しなければ保存を中止して報告する。
4. 旧ビルドは v4 を読めない。ダウングレード時の扱いを決めておく。

## 確認していないこと（NOT RUN）

- 二人分の並行書込、同時の `File.Move`、ロックの挙動は、実行もテストもしていない。
- #143・#167・#198 の再現は、読解による推定のまま。実行していない。
- `Chunk.cs`、`Main.cs`（保存の呼び出し順）、`PersistentWorldGenerator.cs` は読んでいない。
- 変更後の読込互換（v1〜3 の実ファイルでの確認）は未実施。
