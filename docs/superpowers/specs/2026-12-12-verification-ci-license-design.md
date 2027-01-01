# 実入力での見た目確認・CI・ライセンス 設計書

日付: 2026-12-12
前提: ギミック 3a（条件・アニメ・`tools/ModCheck`）が作業ブランチに入っていること。
ステータス: 決定済み（計画担当が決定。実装計画は `docs/superpowers/plans/2026-12-12-verification-ci-license.md`）

## 1. 目的

1. ライセンスを発行する。エンジンと開発者ツールは誰でも自由に使えて、同じゲーム（ゲーム内容）をそのままコピー・配布・販売することだけを禁止する。
2. 見た目とキーボード・マウス操作を、実際の Godot で確認できるようにする。仮想ディスプレイ上で実際のキーとマウスボタンを送り、画面を撮り、ゲームの状態を検査する。
3. ビルド、テスト、mod 検証、見た目の確認を GitHub Actions で自動で回す。

## 2. 確かめた事実（この環境で実行して確認したもの）

- Godot 4.3 .NET: `/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64`。動かすには `DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH` が要る。
- `xvfb-run -a -s "-screen 0 1280x720x24"` と `--rendering-method gl_compatibility`（Mesa llvmpipe）で描画でき、`import -window root` で撮った画像に地面が見えた。ヘッドレス起動（`--headless --quit-after 300`）は通る。
- `xdotool` は未インストール（`apt-get install -y xdotool`）。`jq`、`import` はある。
- Godot の公式配布 URL `https://github.com/godotengine/godot/releases/download/4.3-stable/Godot_v4.3-stable_mono_linux_x86_64.zip` は HTTP 200 を返した（取得先の存在は確認。中身の展開は CI で初めて行う）。zip の中身の構成は、手元の展開済みの配置から `Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64` と推定（未確認）。
- 今のゲームの入力: 数字キー 1 で設置ブロックの切替、左クリックで破壊、右クリックで設置（動きを持つブロックなら操作 = `BehaviorEngine.Interact`）、WASD / Space / Shift で移動、マウス移動で視点。マウスは起動時に捕捉（Captured）される。
> 注記（#240）: 数字キーは今は循環しない。`1` と `4`〜`9` は、押した枠を直接選ぶ（`PlayerController.cs`）。`2` と `3` は構造物モードが使う。中クリックは視線の先の枠を選ぶ（Pick Block）。動作は読み取りによる確認（NOT RUN）。

## 3. 境界（ライセンス）

判断: リポジトリを「エンジン」と「ゲーム内容」にパスで分ける。LICENSE に別表を置き、`git ls-files` のすべてのパスがどちらかに入っていることを `tools/license-check/check.sh` で機械的に確かめる（分類漏れを CI で止める）。

| 区分 | パス | 理由 |
|---|---|---|
| エンジン（自由） | `src/`、`tests/`、`tools/`、`scenes/`、`docs/`、`.github/`、`SandBoxGame.csproj`、`project.godot`、`CLAUDE.md`、`LICENSE`、`.gitignore`、`mods/base/` | `mods/base/` はエンジンの標準ブロック（`base:stone`、`base:grass` は地形生成が直接参照し、扉・レバーなどは 3a の見本の土台）で、無いとエンジンが起動しない。`scenes/Main.tscn` はカメラと太陽だけの起動用シーン。 |
| ゲーム内容（複製・配布・販売を禁止） | `mods/demo/`、今後追加する `mods/<base 以外>/`、`assets/`（画像・音・モデル・文章） | 「このゲームらしさ」を作る固有の内容。 |

結果として、今のリポジトリではゲーム内容に入るのは `mods/demo/` だけで小さい（未決事項 1）。この境界は、ゲーム内容が増えたときに別表へ 1 行足すだけで広げられる。

## 4. Approaches（見た目確認）

- 案 A（採用）: シェルのドライバ（`tools/visual-check/run.sh`）が `xdotool` で実際のキー・クリックを送る。Godot 側の確認用ノードが、ファイル（`cmd/<番号>`）で合図を受けて、画面の保存と状態の検査を行い、結果を JSON に書く。台本は JSON。実入力が本物（X11 のキーイベントが Godot の入力処理を通る）で、状態は Core の既存 API で読める。短所: 仮想ディスプレイ、`xdotool`、窓のフォーカスに依存する。
- 案 B: Godot 内で `Input.ParseInputEvent` を使って入力を合成する。ドライバが要らず安定するが、X11 とフォーカスを通らないので、ユーザーの指摘（実入力で確認）を満たさない。入力イベントの処理の確認には使えるので、案 A がフォーカスで詰まったときの退避とする。
- 案 C: 画面を golden 画像とピクセル比較する。ドライバ、フォント、Mesa のバージョンの違いで壊れやすく、保守費が高い。今回は行わない。

判断: 案 A を採用する。画像の比較はせず、スクリーンショットの取得と状態の検査だけにする。将来の拡張の余地: 固定した Mesa のコンテナを CI に用意すれば、`snap` の結果に画像の差分の閾値を足せる。

## 5. 確認用の仕組みの方針

- 有効にするのは、コマンドラインのユーザー引数 `-- --visual-check <台本> --out <出力先>` があるときだけ。無ければ `Main` は何も足さない。
- 台本（シナリオ）の読込・検査の評価・結果 JSON の組み立ては Core に置く（Godot 無しでテストできる）。Godot 側は、画面の保存、ブロックの設置、視点の設定、プレイヤー・ワールドの値の読出しだけを持つ。
- 台本の手順: `key`（キーを押す、`hold_seconds` で押し続ける）、`click`（`left` / `right`）、`wait`（秒）、`snap`（名前、検査 `expect`、`within_seconds`）。検査の種類: `selected_block`、`look_block`、`block_at`、`state_at`。
- 状態は、ワールドの値を読む既存の API（`World.GetBlock`、`PlayerController` の選択、`VoxelRaycast`）と、足す小さな読出し `BehaviorEngine.CurrentStateName` で得る。ゲームの内部を書き換える経路は作らない。ただし台本の `setup`（開始時のブロックの設置と視点）だけは、ワールドと視点を書き換える。
- 保存先は、`XDG_DATA_HOME` を一時フォルダにして `user://` を分け、普段のワールドを読み書きしない。
- スクリーンショットは `tests/visual/out/` に出し、git に入れない（`.gitignore`）。CI ではアーティファクトに保存する。

## 6. CI のジョブ構成

判断: 4 つの独立したジョブ（`core-tests`、`godot-build`、`modcheck`、`visual-check`）と、ライセンス分類の確認 `license-check`。`godot-build` は Godot の実体を取得しない。`Godot.NET.Sdk` は NuGet から入り、`dotnet build` に Godot のバイナリは不要なため。取得するのは Godot を実際に動かす `visual-check` だけ（キャッシュあり）。

## 7. 未決事項

1. ゲーム内容の範囲: 今は `mods/demo/` と今後の `assets/` だけ。`mods/base/` もゲーム内容にしたい場合は、エンジンの起動に要る最小のブロックを別に用意する作り直しが要る。
2. 著作権者の名義と準拠法（LICENSE では名義を「このリポジトリの所有者」としている）。
3. 法務確認は未実施。LICENSE の文面は独自で、弁護士による確認をしていない。
4. `xdotool` で窓にフォーカスが渡るか（窓マネージャ無しの Xvfb）と、捕捉中のマウスの相対移動が届くかは、実装時に実行して確かめる（計画の Task 6）。届かない場合の台本は、視点を `setup` で決め、クリックとキーだけを実入力にする。

## 8. 判断の記録

- Ruling: 境界はパスで切り、LICENSE の別表と `check.sh` で分類漏れを CI が止める — 新しいファイルの区分を黙って曖昧にしない — 間違っていた場合の費用: 追加のたびに別表を更新する手間。
- Ruling: `mods/base/` をエンジン側に置く — 地形生成が `base:stone` を直接参照し、無いと起動しないため — 間違っていた場合の費用: 今のゲーム内容が `mods/demo/` だけで小さい。広げるには起動に要る最小ブロックの切り出しが要る。
- Ruling: 独自文面のライセンスにする（MIT 等は使わない）。エンジン側は条件なし、ゲーム内容側は閲覧・学習・私的な実行は許可、複製・公開・配布・販売は禁止 — 依頼のとおり、同じゲームのコピーだけを禁じる — 間違っていた場合の費用: 法務確認が無く、効力が確かでない。OSI の認定ライセンスではないので、ツールや依存関係の検査に引っかかることがある。
- Ruling: 実入力は `xdotool`、検査と画像の保存は Godot 側、結果は JSON — 実入力の経路を通しつつ、状態の検査は同期した値で行える — 間違っていた場合の費用: フォーカス・タイミングの不安定さ。`within_seconds` で状態の検査を再試行して吸収する。
- Ruling: 画像のピクセル比較はしない — ドライバと文字の違いで壊れやすい — 間違っていた場合の費用: 見た目の微妙な崩れは人の目で気づくしかない（スクリーンショットは残る）。
- Ruling: 台本の読込・検査・結果は Core、画面と入力は Godot 層 — Core の単体テストで大半を確かめられる — 間違っていた場合の費用: Core に確認用の型が増える。
- Ruling: CI の実行は、この環境ではできないため、ローカルで同じコマンドを実行して確認する — GitHub Actions を動かせない — 間違っていた場合の費用: ランナー固有の差（Ubuntu のバージョン、Mesa、`xdotool` の挙動）は、初回の CI で見つかる。
