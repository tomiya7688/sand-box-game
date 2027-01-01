# ゲーム内ピクセルアートエディタ（ブロック模様用）の設計

日付: 2026-12-14 / 対象: Godot 4.3 .NET (C#) / 状態: 設計案（実装前）

オーナーの依頼（意訳）: 外部の Python 製ドットエディタ（`dot_editor`）を道具として使うのをやめ、その機能をこのゲームのエンジンに組み込む。ブロックの模様を、ゲームの中で描けるようにする。設計の判断はオーナーから委任されている。
この文書は設計だけを書く。コードは変更していない。Godot は起動していないので、エンジン上の動作・見た目・操作感はすべて **NOT RUN**（未実施）である。dot_editor のコードの移植元の性質（ライセンスの扱い）は、オーナーが「問題にしない」と決めたので、この文書では扱わない。

## 1. 目的

- ゲームの中でキー 1 つでエディタを開き、辺 16・32・64 の正方形（既定 32）のブロック模様を描いて保存できるようにする。
- 描いた絵は mod の画像ファイルとして保存され、ブロックの `texture` 項目から参照して、ゲーム内のブロックに貼られる。
- 移植元の変更（オーナー判断）: 移植元は Rust 版の中核ライブラリ `rust/crates/hyper-dot-core/src/`（README で正本とされる）にする。本文中の `*.py` の参照は、同じ役割の Rust ファイルに読み替える（`alpha_composite.rs`、`layered_canvas*.rs`、`flood_region.rs`、`raster.rs`、`canvas.rs`）。Ruling: 移植元は Rust 版 — README が正本と明記しているため、Python 版より仕様の根拠が確かだから — 間違っていれば、移植元の読み先だけ差し替える（Core の C# の形は変えない）。
- dot_editor の「論理（描画・レイヤー・履歴・保存）」を C# の Core に移植し、テストで守る。UI は Godot 側に作り直す（Tkinter は使わない）。

## 2. 移植元で確認したこと（読んだ範囲）

読んだもの: `README.md`、`docs/Command_API.md`、`docs/Non_destructive_resolution.md`、`docs/ユーザー操作インターフェース仕様.md`（一部）、`src/pixel_backend.py`、`src/pixel_layers.py`、`src/stroke.py`、`src/resolution_field.py` の主要部分。`src/pixel_commands.py` は関数一覧と先頭だけ。`src/dot_editor.py`（GUI）は読んでいない。

- 構成: `PixelCanvas`（1 枚の絵）と `LayeredPixelCanvas`（レイヤーの束）。操作は `PixelCommandAPI` に集約され、GUI・CLI は同じ API を呼ぶ。
- 操作: `paint` / `erase` / `fill`（4 近傍の幅優先、`deque` を使う）/ `sample`（スポイト）/ `undo` / `redo` / レイヤーの追加・選択・削除・改名・並べ替え・表示切替 / `save` / `load` / `export_png` / `import_image`。
- 消しゴムは「透明色（0,0,0,0）への描画」。履歴は状態のスナップショット方式で、上限 `HISTORY_LIMIT = 50`。レイヤー付きの Undo は全レイヤーの状態と選択レイヤーを一緒に戻す。
- `stroke.py`: ブレゼンハムの `line_cells` と `StrokeSession`（ストローク 1 回 = Undo 1 回）。純粋な論理で、画面部品を使わない。
- 保存形式（JSON、`version: 2`）: レイヤー付きは `{version, canvas_size, resolution, active_layer, layers:[{name, visible, source:{...}}]}`。1 枚の `source` は `pixels`（行ごとの色配列。色は `null`＝透明、`#RRGGBB`、`#RRGGBBAA`）と、細部用の `retained_field`・`retained_splits`・`refined_cells` を持つ。JSON は重複キー・NaN・128 階層超の入れ子を拒否し、保存は一時ファイル経由で置換する。
- 任意解像度と非破壊（`resolution_field.py`、約 500 行）: 有理数座標のパッチで、解像度を変えても細部を失わない。1 辺 1〜4096、1 ラスタ最大 4,194,304 画素、レイヤー最大 256、などの安全上限がある。
- セル分割（`split` / `collapse` / 子セルの描画）は、この任意解像度の仕組みの上に載っている。
- 確認できていない点: レイヤーの描画順（下から上と推測）・合成式の細部、GUI のツール挙動の細部（`dot_editor.py` を読んでいない）。これらは Task 5 で `pixel_layers.py` の `composite` を読み直して確定する。

## 3. 目標と非目標

目標:
- Core（`SandBox.Core.Art`、Godot 参照なし）に、キャンバス・レイヤー・描画ツール・履歴・保存・PNG 出力を置き、xUnit で守る。
- Godot 側に、ゲーム内から開けるエディタ画面（キャンバス、パレット、レイヤー一覧、ツール、保存・読込）を作る。
- 描いた RGB の絵を atlas に入れ、ブロックの面に貼る。

非目標:
- CLI（`pixel_cli`、Rust 版 `pixel-cli`）、Python API、Windows 配布、起動確認の `.bat`、CI の証明書対策など、dot_editor の配布・運用まわり。
- 任意解像度、セル分割、細部の保持・破棄（第 5 章）。
- 辺 16・32・64 以外の絵（24 や 48 などの任意の辺、正方形でない絵）。アニメーション。タイル以外の画像（アイコン、スプライト）。
- Tkinter の移植。UI は Godot の `Control` で一から作る。
- dot_editor 側の変更。ここから dot_editor を呼び出すこともしない（実行時に Python を要求しない）。

## 4. 全体の分け方

```
src/Core/Art/                 純粋な C#（Godot 型なし）
  ArtColor.cs                 RGBA 1 画素（byte 4 つ）
  ArtLayer.cs                 辺 × 辺 の RGBA 配列（辺は作成時に決まる）+ 名前 + 表示フラグ
  ArtCanvas.cs                レイヤーの束・選択レイヤー・描画ツール・合成
  FloodFill.cs                塗りつぶし（4 近傍）
  LineRasterizer.cs           ブレゼンハムの線（stroke.py の line_cells）
  StrokeSession.cs            ストローク 1 回 = 履歴 1 回
  ArtHistory.cs               スナップショット方式の Undo / Redo（上限つき）
  ArtProjectJson.cs           保存・読込（第 7 章の形式）
  PngEncoder.cs               RGBA → PNG のバイト列（ZLibStream を使う）
  ArtTileSource.cs            PNG 名 → atlas に入れる RGBA（辺 16/32/64、第 8 章・第 6A 章）
src/Godot/Art/
  ArtEditorScreen.cs          エディタ画面の全体（CanvasLayer の下に作る）
  ArtCanvasView.cs            キャンバス表示とマウス・キーの入力
  ArtPalettePanel.cs          色パレット・現在色
  ArtLayerPanel.cs            レイヤー一覧
  ArtFileStore.cs             ファイルの読み書き（user:// と mods/）
tests/Core.Tests/Art/         xUnit
```

## 5. dot_editor の機能の取捨

| 機能 | 初回の移植 | 理由 |
|---|---|---|
| ブラシ・消しゴム・塗りつぶし・スポイト | 入れる | 模様を描く最小の道具 |
| レイヤー（追加・選択・削除・改名・並べ替え・表示切替） | 入れる | 影・縁・色を分けて描ける。合成は単純な「上に重ねる」 |
| Undo / Redo（スナップショット、上限 50） | 入れる | 描き間違いを戻せないと使えない |
| ストローク（ドラッグの線補間、1 回 = Undo 1 回） | 入れる | マウスは移動が飛ぶので補間が要る |
| 作成時に選ぶ正方形のキャンバス（辺 16 / 32 / 64、既定 32） | 入れる | atlas の升は最大辺 64 画素（`TextureAtlasLayout.TileSize`）に最近傍で拡大して入れる（第 6A 章） |
| PNG 書き出し | 入れる | ゲームが読む形式 |
| JSON 保存・読込 | 入れる（新形式、第 7 章） | レイヤーを残して編集を再開するため |
| PNG の取り込み（`import_image`） | 後続（段階 4） | 既存の画像から描き始めたい場合の便利機能。必須ではない |
| 任意解像度・非破壊の解像度切替 | 入れない | 約 500 行の有理数パッチの仕組みと多くの安全上限を伴う。最大 64 画素の模様タイルでは使い道がない |
| セル分割・折りたたみ・細部の破棄 | 入れない | 任意解像度の仕組みに依存し、模様作りの目的では 1 画素が最小単位でよい |
| CLI / Python API / Rust クレート / Windows 配布 | 入れない | ゲームの中で使うのが目的。自動化が要るなら Core の API を直接テストから呼べる |
| ヘルプ画面・最近使った作品・メニューのキーボード操作 | 入れない | 初回は操作の説明を画面の 1 行ヒントに留める |

## 6. 判断（Ruling）

- Ruling: 論理は `src/Core/Art`（名前空間 `SandBox.Core.Art`、Godot 型なし）、画面と入力は `src/Godot/Art` に分ける — Core だけで xUnit が書け、このリポジトリの既存の分け方（Core に表・検証・JSON、Godot は当てるだけ）と同じで、ヘッドレスで確かめられる範囲が最大になる — 外れた場合: Godot の `Image` を直接使う方が速く書けるのに Core に PNG の書き出しを持った分、数十行の余計な実装が残る。Godot に寄せ直す費用は小さい。
- ~~Ruling: 初回は 16x16 固定の 1 サイズだけにし、任意解像度・セル分割・細部は移植しない — atlas の升目が 16 画素で、非破壊の仕組みは約 500 行と多くの上限を持ち込む割に模様作りでは使わない — 外れた場合: 32x32 や 8x8 の模様が欲しくなったら、`ArtCanvas` のサイズを引数にし、atlas の升目も変える。非破壊の保持は別の計画で足す（既存の絵の保存形式に `width`・`height` を持たせておけば互換は保てる）。~~ **【撤回: 第 6A 章の Ruling が置き換える。オーナーの決定ではなかった】**
- Ruling: 保存形式は新しい JSON `sandbox-art` version 1 を定義し、dot_editor の JSON 互換は「読み込みだけ」を後続段階の任意項目にする — dot_editor の形式は細部（`retained_field` など）の検証が重く、書き出し側に複製すると旧版との往復の約束（旧版へ戻さない）まで引き継ぐ — 外れた場合: dot_editor で描いた絵が読めない。その場合は読み込み専用のアダプタ（`pixels` とレイヤーだけを読む）を足せばよく、形式の変更は要らない。互換のために `pixels` の色表現（`null` / `#RRGGBB` / `#RRGGBBAA`）とレイヤーの `name` / `visible` の名前は同じにする。
- Ruling: 描いた絵は `mods/base/textures/<name>.png`（辺 × 辺 の RGBA）と、編集再開用の `mods/base/textures/<name>.art.json` の 2 つで保存する — `mods/base/` は既存の標準ブロックの置き場所で、ゲームが PNG だけを読めば済み、JSON は編集用の控えにできる — 外れた場合: ゲームの配布物に `.art.json` が混ざる。除外したければ読み込み側の対象を `.png` だけにするだけで済む（元から `.png` だけ読む）。
- Ruling: PNG の書き出しは Core の小さなエンコーダ（`ZLibStream` と CRC32）で行い、読みは Godot の `Image.LoadFromFile` に任せる — 書き出しのバイト列を xUnit で検証できる。読みは atlas に入れる RGBA をもらうだけで Godot 側が薄い — 外れた場合: エンコーダの CRC や IDAT の誤りでファイルが壊れても、Core のテストで往復（書き出し → 手書きの最小デコード）を確かめているので、気付ける。それでも読めない場合は Godot の `Image.SavePng` に切り替える（Core の書き出しは捨てる）。
- Ruling: atlas に RGB のセルを足す方式（第 8 章）を採る。ブロックの色（頂点色）とは掛けず、絵の色をそのまま使う面だけ頂点色を白に戻す — 描いた絵が、色と乗数で薄まったり濁ったりしないため — 外れた場合: 絵のブロックだけ色が AO と掛かって暗く見えるなどの見た目の問題。頂点色を白にする条件の位置を `ChunkMesher` で直す。
- Ruling: エディタの開閉キーは **F4** — F2 はグラフィック設定の計画が使い、F1 はヘルプと書いていたが未実装で割り当て無し（#240）、F3 は将来のデバッグ用に空けるため。`PlayerController` が使うキー（W A S D Space Shift 1 2 3 Tab R Esc）とは重ならない — 外れた場合: キーを 1 か所変えるだけ。
> 注記（#240）: この一覧に無い操作: `Q`（置く位置の予告の切替）、`Ctrl+Z` / `Ctrl+Y`（世界の取り消し・やり直し。アートエディタの同じキーとは別）、中クリック（視線の先の枠を選ぶ）。`F1` のヘルプは未実装で、割り当ても無い（`F1` は予約せず、判断は #240 に残す）。
- Ruling: キー処理は `Main` で行い、エディタを開いている間は `PlayerController` の入力処理を止める（マウスをキャンバスに使うため `Input.MouseMode` を可視に戻す）— プレイヤーの移動・ブロックの破壊と描画のクリックが同時に起きるのを防ぐ — 外れた場合: 描いている最中にブロックが壊れる。`PlayerController.SetProcessInput(false)` と `SetPhysicsProcess(false)` の呼び出しを見直す。
- Ruling: 履歴の上限は 50 件、スナップショットは全レイヤーの辺 × 辺 の RGBA（1 件あたり、辺 16 / 32 / 64 で 1 / 4 / 16 KiB × レイヤー数）とする — dot_editor と同じ値で、最大の 64 でも 8 レイヤー・50 件で最悪 6.4 MiB に収まり、容量が問題にならない — 外れた場合: 数 KiB × 50 の範囲で済むので実害はない。サイズを大きくする時（上のサイズの Ruling が外れた時）に差分方式へ変える。
- Ruling: 描画の合成は「下のレイヤーから順にアルファ合成する」とし、`composite` の詳細（丸め）は移植元の `pixel_layers.py` を読んで同じにする — 移植元と同じ見た目にし、テストの期待値を移植元の挙動から取れる — 外れた場合: 半透明の画素で 1 の差が出る。丸めの定義を変えるだけ。

## 6A. 改訂: キャンバスの大きさ（16x16 固定の撤回）

オーナーの指摘（原文）: 「アートエディタは16×16固定ではないと思うんだけど？ 適切な画素数に設定しな？」「色んなゲームの見た目を参考にしながらブロックの見た目作りな？」。16x16 固定はオーナーの決定ではなく、設計側の誤りだった。この章が、本文中の 16x16 固定の記述（目的、非目標「1 辺 16 以外の絵」、ファイル一覧、第 5 章の表、第 6 章の「16x16 固定」の Ruling、第 7 章の `width`/`height` 検証・PNG、第 8 章の `TileSize`、履歴の容量、段階 14、リスク R2/R4、未決事項）より優先する。本文の該当箇所は実装計画の改訂時に直す。コードはまだ変えていない（NOT RUN）。見た目の根拠は `2026-12-15-block-look-references.md`（出典の一部は未確認）。

- Ruling: キャンバスは「作成時に選ぶ正方形」とし、選べる辺は 16 / 32 / 64。既定は 32、最大は 64。選んだ値は `.art.json` の `width` と `height`（同じ値）に保存する — 参考にした作品で最も近い基準は、通常の Minecraft の 16（ただしグラスの葉先などの描き込みには足りない）と、Hytale が 32 とされる点（公式仕様ではなくコミュニティ資料。未確認）。このゲームのカメラでの 1 ブロックの画面上の画素数は未計測だが、近距離で拡大して見る場面では 16 では粗く、32 なら草の葉先・土の粒・影の 2 段階を描ける。64 は上限として許す（段差の少ない滑らかな絵用）。16 は粗い味が欲しい時の選択肢として残す — 外れた場合の費用: 既定を 16 や 64 に変えるのは定数 1 つ。上限を 128 に上げるなら atlas 升の大きさと PNG が 4 倍になる（第 6A 章の atlas の項）。
- Ruling: 辺は 2 の冪（16・32・64）に限り、任意の整数は許さない — atlas の升（最大辺）への拡大が整数倍になり、最近傍で画素が歪まない。任意値だと升への拡大に割り切れない比が出る — 外れた場合の費用: 24 や 48 が欲しくなったら、拡大の比が整数でなくなり、輪郭が揺れる。その時は辺ごとの UV 方式（下）を再検討する。
- Ruling: atlas は「最大辺（64）の固定の升」に、絵を最近傍で整数倍に拡大して入れる。辺ごとの UV 拡縮は採らない — 升の大きさが 1 つなら `CellUv` と `ChunkMesher` の UV 計算を変えずに済み、絵と模様を同じ升に置ける。UV 拡縮は、辺ごとに升の面積が違って詰め方（パッキング）が要り、境界のにじみ対策も辺ごとになる — 外れた場合の費用: 16 の絵も 64x64 の升に置くので、atlas のメモリが 16x16 時の 16 倍になる（256x256x4 = 256 KiB。小さい）。64 を超える辺を許す時は升を広げるので、atlas の寸法が大きくなる。
- Ruling: 保存形式 `sandbox-art` は version 1 のまま（版を上げない）— `width` と `height` は version 1 の定義に既にあり、これまでは検証で 16 だけを通していた。検証を「16・32・64 のいずれか、かつ width == height」へ広げるだけで、16 の既存ファイルはそのまま読める — 外れた場合の費用: 新しい辺を許したファイルを古い版のゲームが開くと「width が不正」で読み込みエラーになる（編集中の絵は置き換わらない）。互換が必要になったら version 2 を切る。
- Ruling: Core は Godot 型を使わないまま保つ。`ArtCanvas`・`ArtSnapshot`・`FloodFill` などは辺を引数で受け、`TextureAtlasLayout` の拡大は Core の純粋な関数にする — 既存の分け方（xUnit で守る）を保つため — 外れた場合の費用: なし（方針の確認）。

atlas の変更点（Core のみ）:
- `TextureAtlasLayout.TileSize`: 16 → 64（升の辺）。`AtlasSize`: 64 → 256（`Columns`×`Rows` は 4x4 のまま）。`ArtCapacity` は 11 のまま（升の数は変えない）。
- 手続きの模様の升（`ProceduralTile`）は、16 画素で作った乗数を最近傍で 4 倍に拡大して 64 の升に置く。見た目は今と同じで、手続きの升は引き続き動く。`BuildPixels`・`BuildRgba` と `ScaleArtCellsForGain` は `TileSize` を使うので、ループの範囲が自動で変わる。
- 絵は辺 `n`（16・32・64）から `64 / n` 倍の最近傍で升に入れる。`ArtTile.Rgba` の長さは `n × n × 4` になり、`ArtTile` が辺を持つ（検証は「16・32・64、かつ長さ一致」）。
- `ArtTileLoader`（Godot 側）の `Size` 定数は固定の 16 をやめ、読んだ PNG の実寸を `ArtTile` に渡す。`AtlasTextureBuilder` は `AtlasSize` が変わるだけ。
- 表: 辺 16 / 32 / 64 の Undo の 1 スナップショット（1 レイヤー）は 1 KiB / 4 KiB / 16 KiB。履歴 50 件 × 8 レイヤーで最悪 0.4 / 1.6 / 6.4 MiB。差分方式に変える必要はない。PNG（無圧縮の上限）は 1 KiB / 4 KiB / 16 KiB。
- 追加するテスト（Core）: 32 の絵が 64 の升に 2 倍で入る・16 の絵が 4 倍で入る、`width != height` や 48 は読み込みエラー、16 の既存の JSON がそのまま読める、手続きの升の乗数が 4 倍拡大でも値が変わらない。

## 7. 保存形式

`mods/base/textures/<name>.art.json`:

```
{
  "format": "sandbox-art",
  "version": 1,
  "width": 16,
  "height": 16,
  "active_layer": "layer1",
  "layers": [
    { "name": "layer1", "visible": true,
      "pixels": [ [null, "#7A5C3A", "#7A5C3AB0", ...16 個], ...16 行 ] }
  ]
}
```

- 色: `null` は完全な透明（0,0,0,0）、`#RRGGBB` は不透明、`#RRGGBBAA` はアルファつき。読むとき、`#RRGGBBAA` で A=255 は許す。書くとき、透明は常に `null`、不透明は `#RRGGBB` にする（dot_editor の `encoded_color` と同じ規則）。
- 検証（読み込み）: `format` と `version` が一致しない、`width`・`height` が 16・32・64 のいずれでない、または `width` と `height` が違う、レイヤーが 0 枚または 64 枚を超える（上限は暫定。dot_editor は 256）、行・列の数が違う、色の書式が違う、レイヤー名の重複、`active_layer` が存在しない、は読み込みエラーにして、編集中の絵は置き換えない。JSON の重複キー・NaN・入れ子の深さ（128）の拒否は移植元と同じにする。
- 保存: 同じ場所の一時ファイルに全部書いてから置き換える（途中で失敗しても元のファイルを壊さない）。この手順は `WorldInfoStore` の既存の方式と同じにそろえる（`graphics.json` の設計と同じ）。
- Undo / Redo の履歴は保存しない（移植元と同じ）。
- PNG: 辺 × 辺 の RGBA（辺は `width` と同じ。16・32・64）。全レイヤーを合成した結果。透明な画素は A=0 で、RGB も 0 に正規化して書く（ファイルが実行ごとに変わらない）。

ファイルの名前: `<name>` は小文字の英数字とアンダースコアだけ（`^[a-z][a-z0-9_]{0,31}$`）。パスの区切り・`..` は受け付けない（第 10 章のリスク R5）。

## 8. atlas の決定（前回の保留への答え）

現状: atlas は `TextureAtlasLayout`（4x4 升、1 升 16 画素、全体 64x64）で、1 画素 1 バイトの「明るさの乗数」だけを持つ。`BlockMaterialFactory` は `AlbedoTexture = atlas`、`VertexColorUseAsAlbedo = true` で、ブロックの色（頂点色）× 乗数で貼っている。ブロック定義の `texture` は既存の模様名（speckle など）で、`ModLoader` が未知の名前を警告して無効にする。

描いた絵は RGB なので、乗数の atlas には入らない。決定:

- 推奨: atlas を RGBA にし、既存の乗数セルは「灰色（乗数を輝度にした RGB）」として入れる。絵のセルは絵の RGBA をそのまま入れる。
- ブロック定義の `texture` に `"art:<name>"` を許す。`art:` で始まる値は `mods/*/textures/<name>.png` の絵を指す。`art:` が付かない値は今まで通り模様名。
- 絵のセルを使う面の頂点色は、色 × AO ではなく「白 × AO」にする（絵の色をそのまま見せるため）。乗数のセルを使う面は今まで通り。
- 升目は初回は 4x4 のままで、5 種の乗数セルの残りの 11 升が絵用。足りなくなったら 8x8 に広げる（`Columns`・`Rows`・`AtlasSize` の定数だけの変更）。
- Godot 側の変更は、`AtlasTextureBuilder` が `Image.Format.Rgba8` で作ること、読み込んだ PNG の RGBA を Core の `ArtTileSource` から受け取って入れることだけ。

最小の変更（Core）:
1. `TextureAtlasLayout.BuildPixels()`（byte 配列、1 画素 1 バイト）は互換のために残し、新しく `BuildRgba(IReadOnlyList<ArtTile> arts)`（`AtlasSize * AtlasSize * 4` バイト、行優先、RGBA）を足す。乗数セルは `m` を `ProceduralTile` の乗数 1.0 基準で 0〜255 の灰色にした RGBA（A=255）。未使用セルは乗数 1.0 の灰色（今の 232 に当たる値）。
2. `TextureAtlasLayout.CellIndexFor(string texture, IReadOnlyList<string> artNames)`: 模様名なら今の `CellIndex`、`art:<name>` なら乗数セルの数（`Patterns.Length`）に `artNames` 内の順番を足した番号を返す。未知は `ArgumentException`。
3. `TextureAtlasLayout.IsKnown` は `art:` の接頭辞を判定して `IsArt(string)` に分ける（模様名の判定は変えない）。`ModLoader` は `art:<name>` の PNG が存在しない場合に警告して `Texture = null` にする（読み込みは落とさない。今の「未知の模様」と同じ扱い）。
4. `ChunkMesher` は絵のセルを使うブロックの頂点色を白 × AO にする（`BlockDefinition.IsArtTexture` で判定）。

証明するテスト（すべて Core、`tests/Core.Tests`。Godot は起動しない）:
- `BuildRgba` に辺 16 と辺 32 の既知の絵（左上が赤、右下が青、中央が半透明）を 1 枚ずつ渡し、そのセルのバイトが絵と一致し、他のセルが灰色（乗数セル）または中立であること。
- `CellIndexFor("art:stone2", ["stone2"])` が乗数セルの数と等しく、`CellIndexFor("speckle", ...)` が従来の添字と等しく、未知の名前が例外になること。
- `CellUv` に相当する UV 計算が、絵のセルでも 0..1 に収まり、そのセルの外に出ないこと。
- `ChunkMesher` の出力で、`art:` のブロックの面の頂点色が白 × AO であり、乗数のブロックの頂点色が今まで通りであること。
- 既存の乗数 atlas のテスト（`BuildPixels`）が変わらず通ること。
- `ModLoader`: `texture: "art:missing"` が警告つきで `Texture = null` になり、読み込みが落ちないこと。

Godot 側（`AtlasTextureBuilder` の RGBA 化、`BlockMaterialFactory` の頂点色の扱い）はビルドが通ることだけを確かめる。見た目は NOT RUN（第 11 章）。

## 9. 段階と作業の分け方

計画（plans）は別に書く。ここでは段階とモデルの目安だけを置く（CLAUDE.md の配分: 基本 haiku、判断が要るものだけ sonnet）。各作業はテストで確かめられる単位にする。

### 段階 1: Core の絵の土台（haiku 中心）

| 作業 | 内容 | テスト | モデル |
|---|---|---|---|
| 1 | `ArtColor`・`ArtLayer`・`ArtCanvas` の基本（paint / erase / sample、範囲外は例外、透明の正規化） | 描いた画素が読める、消しゴムが (0,0,0,0)、範囲外で例外 | haiku |
| 2 | `FloodFill`（4 近傍、同色なら何もしない、端で止まる） | 領域の塗り分け、閉じた枠の外に漏れない、同色で無変更 | haiku |
| 3 | `LineRasterizer` と `StrokeSession`（`stroke.py` の移植） | 水平・垂直・斜め・始点=終点・逆向きの経路 | haiku |
| 4 | `ArtHistory`（スナップショット、上限 50、新しい操作で Redo を捨てる） | Undo / Redo の往復、上限超過で古いものが落ちる、ストローク 1 回 = 1 件 | haiku |
| 5 | レイヤー操作と合成（追加・選択・削除・改名・並べ替え・表示切替、アルファ合成） | 表示切替で合成が変わる、最後の 1 枚は削除できない、Undo が全レイヤーを戻す。移植元の `composite` を読み直して丸めを揃える | sonnet（合成の規則の判断） |

### 段階 2: 保存と PNG（haiku と sonnet）

| 作業 | 内容 | テスト | モデル |
|---|---|---|---|
| 6 | `ArtProjectJson`（第 7 章。検証、一時ファイル経由の保存は Godot 側の `ArtFileStore` で、Core は文字列の入出力まで） | 往復で同一、不正な書式・サイズ・重複名で読み込みエラー、透明は `null` | haiku（仕様は第 7 章で確定済み） |
| 7 | `PngEncoder`（署名、IHDR、IDAT（`ZLibStream`）、IEND、CRC32） | 既知の辺 16 と辺 32 の絵のバイト列を、テスト内の最小デコーダ（`ZLibStream` で展開し、フィルタ 0 を戻す）で往復。署名と CRC の検証 | sonnet（バイト形式の正しさ） |
| 8 | 名前の検証（`^[a-z][a-z0-9_]{0,31}$`）とパスの組み立て（`..`・区切りの拒否） | 正常な名前、大文字、空、`..`、区切り、長さ上限 | haiku |

### 段階 3: atlas と mod の接続（sonnet 中心）

| 作業 | 内容 | テスト | モデル |
|---|---|---|---|
| 9 | `TextureAtlasLayout` の RGBA 化と `CellIndexFor`（第 8 章 1・2） | 第 8 章のテスト | sonnet（既存の atlas を壊さない判断） |
| 10 | `ModLoader` と `BlockJson` の `art:` 対応と警告 | 存在しない絵で警告、`Texture = null`、読み込みが落ちない | haiku |
| 11 | `ChunkMesher` の頂点色（白 × AO）と `MeshConverter` の UV | 第 8 章のメッシュのテスト | sonnet（頂点色と UV の複数ファイルにまたがる統合） |
| 12 | Godot: `AtlasTextureBuilder` を RGBA にし、`art:` の PNG を読んで atlas に入れる | ビルドのみ（見た目は NOT RUN） | haiku |

### 段階 4: エディタ画面（Godot。ほぼ NOT RUN）

| 作業 | 内容 | 確認 | モデル |
|---|---|---|---|
| 13 | `ArtEditorScreen` の骨組み: F4 で開閉、`PlayerController` の入力停止、マウスの可視化 | ビルド。`tools/visual-check` の台本でスクリーンショット | haiku（仕様が決まっていれば）。入力の取り合いは sonnet |
| 14 | `ArtCanvasView`: 辺 16 / 32 / 64 の絵を、辺に応じた倍率で表示し、マウスのセル座標への変換・ドラッグの補間・ツール適用 | 座標変換の式は Core の純粋関数にしてテスト（画面の寸法 → セル）。実際の操作は NOT RUN | sonnet |
| 15 | パレット（初期色のリスト、現在色、スポイト）とツールの選択キー | ビルド・スクリーンショット | haiku |
| 16 | レイヤー一覧（追加・削除・選択・表示切替・並べ替え） | ビルド・スクリーンショット | haiku |
| 17 | `ArtFileStore`: 名前を入力して保存（PNG と `.art.json`）、一覧から開く、Undo / Redo のキー（Ctrl+Z / Ctrl+Y） | 名前の検証は Core でテスト済み。ファイルの読み書きは Godot なので NOT RUN の部分を明記 | sonnet（保存の失敗時の扱い） |
| 18 | `mods/base/textures/` に最初の絵を 1〜2 枚置き、`stone` などの `texture` を `art:` にして、スクリーンショットで確かめる | `tools/visual-check/run.sh` の台本で保存画像を開いて確認（CLAUDE.md の 8 章に従う） | haiku（描く）と sonnet（画像を読んで評価） |

### 段階 5: 任意（後続）

- dot_editor の JSON と PNG の取り込み（`import_image` に当たる）。
- 範囲選択・移動・コピー、左右反転、タイルの継ぎ目の確認（4 枚並べのプレビュー）。
- 16・32・64 以外のサイズ（24 や 48 など。辺ごとの UV 方式の再検討を含む）。

### Global constraints（全作業に共通）

- `src/Core/Art` は Godot の型を一切使わない（`using Godot` なし）。色は `byte` 4 つ、座標は `int`。
- 既存のテストと、`BuildPixels`（乗数 atlas）の結果を変えない。
- 新しいファイルは `src/`・`tests/`・`docs/`・`mods/base/` の下に置く。これらは `LICENSE` の別表の既存の行（[ENGINE]）に当たるので、新しい行は要らない。`tools/license-check/check.sh` は段階の最後に実行して通ることを確かめる。
- 既知の不具合を見つけたら、CLAUDE.md の 7 章に従い、その場で再現テストを足して直す。大きいものは Issue にする。
- 報告には、実際に実行したテスト・ビルドの結果だけを書く。

## 10. リスクと非目標の補足

| ID | リスク | 対応 |
|---|---|---|
| R1 | Godot でのマウス・キー入力の割り当て。左ボタンの描画、右ボタンの消去、Ctrl+Z、ホイール、ゲーム側のマウス捕捉（`Input.MouseMode.Captured`）との取り合い | 開閉時に `MouseMode` を `Visible` に戻し、閉じたら元へ戻す。画面の座標からセルへの変換は Core の関数にしてテストする。実際の操作は NOT RUN |
| R2 | Undo の記憶量 | 辺 16 / 32 / 64 で 1 / 4 / 16 KiB × レイヤー数 × 50 件（8 レイヤーで最悪 0.4 / 1.6 / 6.4 MiB）。問題にならない。上限を 64 より広げるときに差分方式を検討する（第 6A 章） |
| R3 | atlas の RGBA 化が既存の見た目を変える（乗数セルの灰色化で色味が変わる） | 乗数セルの灰色は「乗数 1.0 が 232」の値に合わせ、`StandardMaterial3D` の掛け算が従来と同じになるように定義する。違いが出ないことは画像で確認する（NOT RUN の項目に載せる） |
| R4 | PNG のサイズ・種類が想定外（16・32・64 の正方形でない、RGB のみ、パレット形式） | 読み込みは `Image.Convert(Rgba8)` の後でサイズを検査し、違うときは警告して `Texture = null` にする |
| R5 | ファイル名からのパス逃れ（`../`） | 名前の検証（第 7 章）を Core に置き、テストする。`ArtFileStore` は検証を通った名前だけを受け取る |
| R6 | mod の画像と `mods/base` への書き込み権限。エクスポートした実行ファイルでは `res://` に書けない | 初回は開発（エディタから起動）での使用を前提にし、書き込み先は `ProjectSettings.GlobalizePath("res://mods/base/textures")`。書けないときは `user://art/` に書いて警告を出す（`user://` の絵は `art:` から読まない。後続の課題） |
| R7 | 描画のキー・UI が `PlayerController` やグラフィック設定の F2 と衝突 | F4、開いている間は `PlayerController` を止める（第 6 章） |
| R8 | 透明画素の隠れた RGB が atlas のミップマップ境界でにじむ | 透明は RGB も 0 に正規化し、atlas の縁は既存の半画素の内側寄せに従う。見た目は NOT RUN |
| R9 | `dot_editor.py`（GUI）の細部の挙動を読んでいないので、取りこぼしがあり得る | この文書の移植範囲は Core の論理に限り、GUI の挙動は Godot 側で一から設計して決める |

## 11. NOT RUN（Godot の画面上でしか確かめられないもの）

- エディタ画面の表示・レイアウト・フォーカス、F4 の開閉、`PlayerController` の入力停止・再開。
- マウスのドラッグ描画、右クリックの消去、塗りつぶしのクリック、スポイト、ホイール、Ctrl+Z / Ctrl+Y の実際の動作。
- パレット・レイヤー一覧の見た目と操作。
- `Image.LoadFromFile` による PNG の読み込みと、RGBA の atlas の貼り付け、`NearestWithMipmaps` での遠景の見え方。
- 描いたブロックの見た目（色味、AO との重なり、縁のにじみ）。
- `res://` への保存が成功するか、保存後に再起動なしで絵が反映されるか（初回は再起動が要る前提）。
- 実機の性能（atlas の RGBA 化と升の拡大によるメモリは 256x256x4 = 256 KiB で小さい。測定はしない）。

ヘッドレスで確かめられるのは、第 9 章の段階 1〜3 のテストと、段階 4 以降の「ビルドが通ること」だけである。見た目の確認は `tools/visual-check/run.sh` の台本でスクリーンショットを撮り、保存された画像を開いて判断する。動き（描画の動作）は Xvfb の動画で確かめるが、入力の自動化の可否自体が未確認である。

## 12. 未決事項（オーナーに聞くもの）

- 絵を保存する場所を `mods/base/textures/` にするか、ゲーム用の `mods/demo/` や `assets/`（[GAME]）に置く選択肢も許すか。初回は `mods/base/` に固定する。
- エディタを開く経路を、キー（F4）だけでなく、メニューや専用のワールドの場所からも入れるか。初回はキーだけ。
- 16・32・64 以外の辺（24 や 48 など）を、どの段階で入れるか（第 6A 章の「2 の冪」の Ruling が外れる条件）。
