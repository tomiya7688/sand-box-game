# 見た目の段階 5（仕上げ）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development. Steps use checkbox (`- [ ]`) syntax. 各タスクの「モデル」は CLAUDE.md §2 の階層（haiku / sonnet）。実装 → タスクレビューの順に回し、レビューを省かない。

**Goal:** 影・Glow・コントラスト／彩度・パレットを、保存された画像を開いて較正し、`--visual-check` 用の設定の切り替え（R2）を足し、台本のしきい値を実測値から決め直す。影は「有効にするか、しないか」の結論を必ず残す。完了条件は、ゴール A・B・C の画像をコントローラが開いて読み、承認すること。

**Architecture:** 新しいコードはほぼ無い。(1) `--visual-check` の撮影で使うグラフィックプリセットを環境変数 `SANDBOX_GRAPHICS`（low/medium/high）で選べるようにする（既定は今と同じ Medium。出荷設定の High を撮れる）。(2) 影の細部（バイアス・ぼかし・モード）を `VisualPalette` の定数にして `SunBuilder` が当てる。(3) 較正は「測る → 台帳に表で記録 → 決める → 定数と台本を更新」の順。測定タスク（haiku）と判断タスク（sonnet）を分ける。

**Tech Stack:** C# (.NET 8)、xUnit、Godot 4.3 (.NET、Compatibility)、`tools/visual-check/run.sh`（Xvfb + llvmpipe）

**Spec:** `docs/superpowers/specs/2026-12-13-visual-design.md`（§4.a 影、§4.e 後処理、§5.3 自動で測れないこと、§6 やらないこと、§7.1〜7.3 Ruling・R2・R5〜R7・未決事項 4、§8 段階 5）。前提の段階 1〜4 と、グラフィック設定（`GraphicsPresets`: Low/Medium/High、High だけ影 4096 でなく 2048・MSAA 4・Glow あり。Medium は影なし・MSAA 2・Glow なし）は実装済み。

## Global Constraints

- `src/Core` は Godot を参照しない。識別子は英語、コメントは日本語。各タスクの終わりでコミットする。
- 影（仕様 §4.a から）: `ShadowEnabled = true`、`DirectionalShadowMode = Orthogonal`（分割なし。最も軽い）、`DirectionalShadowMaxDistance = 64`、`ShadowBias`・`ShadowNormalBias` は影のにじみとアクネを見ながら較正（初期案 0.05 と 1.0 は根拠のない出発点）。`ShadowBlur`（初期案 1.5）。PCSS 風の半影は Forward+ 専用なので使わない。影は「あれば嬉しい」扱い。ゴール A〜C は影なしで満たす。影が llvmpipe で遅すぎたら、`--visual-check` のときだけ影を切る。
- 後処理（仕様 §4.e の初期案）: トーンマップ `Filmic`、`TonemapWhite = 6.0`、`TonemapExposure = 1.0`。調整 `AdjustmentBrightness = 1.0`、`AdjustmentContrast = 1.06`、`AdjustmentSaturation = 1.08`。Glow `GlowIntensity = 0.25`、`GlowHdrThreshold = 1.0`、`GlowBloom = 0.0`（水の光沢と太陽だけ光る）。FXAA は使わない（Compatibility 非対応）。SSAO は使わない。暖色化は色の調整ではなく光の色（sun, ambient）で出す。
- 仕様 §6（やらないこと）のうち本段階に関わるもの: 新しいアート素材ファイル（PNG、モデル、音など）を足さない。SSR、SDFGI、体積霧、SSAO を使わない。動的な光源、時刻による昼夜の変化を足さない。mod の `color` の変更、既存 mod の見た目の再設計をしない。形のあるブロックの AO は任意項目（Task 8）で、箱の外側の面だけ。
- 仕様 §7.1 の Ruling「パレットはエンジン側（空・霧・光・水）だけを決め、ブロックの色は触らない」を守る。例外は 1 つだけ: `mods/base/blocks/grass.json` の草の色 `[60, 170, 60]` は仮の値と台帳に書いてあるので、Task 6 で画像を見て必要なら 1 回だけ調整してよい（`base` mod は [ENGINE] 分類。他のブロックの色は触らない）。
- 撮影の既定は変えない: 引数なしの `tools/visual-check/run.sh` は今までどおり Medium（影なし・Glow なし・MSAA 2）。CI の合否に使う値は Medium で測る。出荷設定（High）の撮影は、画像を読む用の補助で、合否に使わない。
- 画像の判断はコントローラが保存された PNG を自分で開いて書く（CLAUDE.md §8）。サブエージェントの「良い」「問題ない」はそのまま確認済みにしない。ユーザーに GUI の確認を頼まない。
- 台本の実行結果: `tools/visual-check/run.sh <台本.json> <出力先>`。終了コード 0 合格 / 1 検査の失敗 / 2 道具・引数の不足 / 3 タイムアウト。
- テスト実行: `export DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH` のうえで `dotnet test tests/Core.Tests`。基準は **1653 件通過**。各タスクは足した件数だけ増えることを確かめる（台帳に書く）。ビルド: `dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。
- エンジン上の見た目（影、Glow、色調、速度）は撮影して画像を開くまで **NOT RUN**。llvmpipe の所要時間は実機 GPU の速度を表さない（仕様 §5.3）。実行した結果と、画像を開いて読んだ所見だけを「確認済み」と書く（CLAUDE.md §5、§8）。
- 新しいファイルを足したら `bash tools/license-check/check.sh` が通ること。作業ブランチは `ccr-59a6814a-w3dcsv`。コミットのたびに main も同じコミットへ進める（`git push origin <ブランチ>:refs/heads/main`、force しない）。
- Issue: #16（C2 のしきい値 0.9 と仕様 0.8、`FoamStart` 0.2 と仕様 0.35）はオーナーの判断待ちなので **この計画では触らない**（Task 7 で C2 を較正するときも、しきい値を 0.8 へ戻す提案は台帳に書くだけで、変更しない）。#17・#18・#19 も触らない。作業中に新しい不具合を見つけたら、CLAUDE.md §7 に従い、再現する台本かテストを先に足して直すか、Issue にして番号を台帳と最終報告に書く。

## Rulings（この計画で決めたこと）

（末尾の「確定した Ruling」にまとめた。）

## Review Focus

1. 撮影の既定が変わっていないこと（引数なしで Medium、環境変数が不正なら Medium へ戻り警告）。Task 2。
2. 影の判断が、画像を実際に開いた所見と、事前に書いた判断基準（Task 3 の先頭）に基づくこと。結論がどちらでも台帳と仕様 §7.1 に残ること。Task 3。
3. 較正の数値が「測った値 → 余白 → 決めた値」の表で追えること。測っていない数字を書いていない。Task 1、5、7。
4. しきい値を決め直しても、否定の対照（模様のない面、水なし）が失敗側に残ること（しきい値を緩めすぎて何でも通る状態にしない）。Task 7。
5. #16 の値に触れていないこと。mod の `color` が草以外変わっていないこと。Task 6、7。

---

### Task 1: 現状の測定（基準線）

モデル: `haiku`（台本を回して値を表に写す機械的な作業。レビューも `haiku`）

**Files:**
- Create（git 管理外）: `.superpowers/sdd/2026-12-15-visual-phase5-finish/progress.md`、`.superpowers/sdd/2026-12-15-visual-phase5-finish/measure/`（撮影の出力先）
- Modify（必要な場合のみ）: `src/Core/Verification/VisualCheckResult.cs`、`src/Godot/VisualCheckHarness.cs`

- [ ] `export DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH` のうえで `dotnet build SandBoxGame.csproj`（警告 0）と `dotnet test tests/Core.Tests`（1653 件）を 1 回ずつ実行し、件数を台帳に書く。
- [ ] 次の台本を、それぞれ **3 回** 実行し（出力先 `measure/<台本名>-<回>`）、終了コードと、`result.json` にある各期待値の実測値（stddev、輝度比、平均色、平均彩度、フレーム差など）を表にして台帳へ書く: `visual-light`、`visual-sky-fog`、`visual-ao-corner`、`visual-texture`、`visual-art-texture`、`visual-grass`、`visual-water`。
- [ ] `result.json` が実測値を持たず合否しか無い期待値があれば、`VisualCheckResult` と `VisualCheckHarness` に「各期待値の実測値（数値）を `measured` として書く」変更を足す。足す場合は `tests/Core.Tests` に `measured` の JSON 出力を確かめるテストを 1 件以上足す。既に実測値があれば何も足さない（足したか足さなかったかを台帳に書く）。
- [ ] 3 回の値のばらつき（最小・最大）を表に書く。ばらつきが 0 でなければ、その大きさを台帳へ書く（Task 7 の余白の根拠にする）。
- [ ] 撮った PNG は **まだ判断しない**（コントローラが Task 6 で読む）。
- [ ] 検証: 各台本の終了コードが 0。表の「前回の記録」（草 8.8〜20、`visual-texture` 3.3、`visual-art-texture` 12.08）と今回の値の差を台帳に書く。差が 2 倍以上ある項目は理由の仮説を 1 行（確かめられなければ「未確認」）。

### Task 2: `--visual-check` の撮影設定の切り替え（R2）

モデル: `haiku`（仕様は下に全部ある。テストの値も指定済み）

**Files:**
- Create: `src/Core/Verification/VisualCheckGraphics.cs`
- Modify: `src/Godot/Main.cs`（`SetupGraphics` の確認用の分岐だけ）
- Test: `tests/Core.Tests/VisualCheckGraphicsTests.cs`
- Modify: `tools/visual-check/run.sh`（先頭のコメントに環境変数の説明を 2 行足すだけ。環境変数は子プロセスへそのまま引き継がれる）

**Interfaces:** produces: `static GraphicsPresetId VisualCheckGraphics.Resolve(string? envValue, out string? warning)`。`null`・空白は Medium、`GraphicsPresets.TryParse` が読めれば その ID、読めなければ Medium と `warning = "SANDBOX_GRAPHICS の値 '<値>' は使えないため Medium で撮影する"`。

- [ ] `Main.SetupGraphics` の確認用の分岐（`ApplyGraphics(GraphicsPresets.Default, ...)` の所）で、`VisualCheckGraphics.Resolve(System.Environment.GetEnvironmentVariable("SANDBOX_GRAPHICS"), out var w)` の結果を当てる。`w` があれば `GD.PushWarning`。設定ファイルは読まず・書かない（今のまま）。
- [ ] テスト: (1) `null` → Medium・警告なし。(2) `""`・`"  "` → Medium・警告なし。(3) `"high"`・`"HIGH"`・`"Low"` → それぞれ High・High・Low。(4) `"ultra"` → Medium と、警告の文言が上のとおり。
- [ ] 検証: `dotnet test tests/Core.Tests` が 1653 + 4 件通過（4 件は上のテスト。数が違えば台帳に理由）。`dotnet build` 警告 0。`SANDBOX_GRAPHICS=high tools/visual-check/run.sh tests/visual/scenarios/visual-light.json <出力先>` の `godot.log` にエラーが無く、終了コード 0（影の見た目は Task 3 で読む。ここでは「起動して撮れる」ことだけ）。`SANDBOX_GRAPHICS` なしの実行が Task 1 と同じ結果であること。`bash tools/license-check/check.sh`。コミット。

### Task 3: 影の判断（Compatibility で有効にするか）

モデル: `sonnet`（判断を要する。レビューも `sonnet`）

**Files:**
- Modify: `src/Core/Rendering/Visual/VisualPalette.cs`（`ShadowBias`、`ShadowNormalBias`、`ShadowBlur` の定数。初期案 0.05・1.0・1.5）、`src/Godot/Visual/SunBuilder.cs`（`DirectionalShadowMode = Orthogonal`、バイアス、ぼかしを当てる。`ShadowEnabled` と `ShadowMaxDistance` は `GraphicsApplier` の持ち分のまま）
- Create: `tests/visual/scenarios/visual-shadow.json`
- Test: `tests/Core.Tests/VisualPaletteTests.cs`（定数 3 つの値）
- 結論の記録先: 台帳、仕様 §7.1 に Ruling を 1 行（「影を High で有効にする／しない」）、`GraphicsPresets`（結論が「しない」のときだけ変更し、`GraphicsPresetsTests` を直す）

- [ ] **測る前に**、判断基準を台帳へ書いて固定する（後から動かさない）。有効にする条件は 3 つすべて: (a) High の撮影画像に、アクネ（影のない面の縞・まだら）と、ブロックの足元で影が離れる（浮く）ような破綻が目で見て無い。(b) 影の中の床と日向の床の輝度比が、台本で「影が出ている」と言える範囲（下で決める）に入る。(c) High の所要時間が Medium の **2 倍以内**（同じ台本・同じ回数の平均。llvmpipe の値で、実機の速度は NOT RUN と書く）。2 倍は根拠のない出発点なので、台帳の Ruling として書く。
- [ ] `visual-shadow.json`: 平らな床の上に、高さ 3 の石の柱を 1 本置き、太陽の向き（`VisualPalette.SunDirection`、+X・+Z 側が明るい）に対して柱の反対側（−X・−Z 側）に影が落ちる位置の点 `a`（影の中）と、同じ床ブロック種で影から離れた点 `b` を取る。期待値は `point_luminance_ratio`（`a`/`b`、`max`）と、画像の読み取り用に 1 枚。点の座標は柱の位置と太陽の向きから計算し、台帳に計算を書く（影の長さ ≒ 高さ × 水平成分 / 0.744）。`max` の値は、まず影ありの実測値を取ってから「実測値 + 0.1 の余白」で決める（測る前に書かない）。
- [ ] `SANDBOX_GRAPHICS=high` で `visual-shadow.json` を 3 回、`SANDBOX_GRAPHICS=medium` で 3 回撮り、所要時間（台本全体の秒）と実測の輝度比を表にする。続けて `visual-light`・`visual-water`・`visual-grass` を High で 1 回ずつ撮る。
- [ ] バイアスの掃引: `ShadowNormalBias` を 0.5・1.0・2.0、`ShadowBias` を 0.02・0.05・0.1 で（9 通りまでは回さない。まず既定、アクネが出たら `NormalBias` を上げ、足元が離れたら下げる、の最大 4 回）撮り、採った値と理由を台帳へ。
- [ ] **コントローラが** 上の PNG（High の影あり、Medium の影なし）を開いて所見を書く。判断基準 (a)(b)(c) に当てて、結論を 1 行にする。
- [ ] 結論が「有効にする」: 較正したバイアス・ぼかしを `VisualPalette` に反映し、`GraphicsPresets` の High はそのまま。「有効にしない」: `GraphicsPresets` の High の `ShadowsEnabled` を `false` にして `GraphicsPresetsTests` を直し、`SunBuilder` の影の設定は残す（将来用。使われないことをコメントに書く）。どちらでも `visual-shadow.json` は残す（影ありの回帰として。合否に使うのは `SANDBOX_GRAPHICS=high` で回したときだけと台本の説明に書く。通常の CI は影なしなので、この台本を CI の一覧に入れる必要があるかは `tools/` を調べて台帳に書く）。
- [ ] 検証: `dotnet test tests/Core.Tests`（1653 + Task 2 の件数 + 定数の件数）。`dotnet build` 警告 0。台本の終了コード 0。`bash tools/license-check/check.sh`。コミット。

### Task 4: Glow の判断

モデル: `sonnet`（見た目の判断。レビューは `haiku`）

**Files:**
- Modify（必要な場合のみ）: `src/Core/Rendering/Visual/VisualPalette.cs`（`GlowIntensity`・`GlowHdrThreshold`・`GlowBloom`）、`tests/Core.Tests/VisualPaletteTests.cs`
- 結論の記録先: 台帳

- [ ] Glow 設定のある High（`GlowEnabled = true`）と、Glow だけ切った状態を比べる。切る方法: `GraphicsPresets` を変えずに、一時的な作業で `EnvironmentBuilder.ApplyGlow` の呼び出しの引数を `false` にしてビルドしたものを撮る（比較用の一時変更。コミットしない。作業のたびに `git diff` で戻っていることを確かめる）。対象の台本: `visual-water`（水の光沢）、`visual-sky-fog`（空）、`visual-light`（太陽の当たる上面）。
- [ ] 各 2 枚（Glow あり／なし）を **コントローラが** 開いて所見を書く。見る点: 白飛びの縁のにじみ、空の帯の変色、水の光沢が効いているか、文字（HUD）が読めるか。Glow は「効果が見えて、害がない」ときだけ残す。効果が見えない場合は、`GlowIntensity` を 0.25 → 0.4、0.6 の 2 通りだけ試し、それでも見えなければ「効果なし。High の `GlowEnabled` は変えず、パレットも変えない」と記録する（使わない機能を消す判断は、オーナーに聞く未決事項 4 の範囲なのでここではしない）。
- [ ] 結論（残す／強さを変える／効果なし）と、採った数値を台帳に書く。数値を変えたら `VisualPaletteTests` の期待値を同じコミットで直す。
- [ ] 検証: `dotnet test tests/Core.Tests` 全件通過。`dotnet build` 警告 0。一時変更が残っていない（`git diff --stat` に `EnvironmentBuilder.cs` が無い）。コミット（値を変えたときだけ）。

### Task 5: コントラスト・彩度の測定（掃引）

モデル: `haiku`（定数を差し替えて撮る機械的な作業。レビューも `haiku`）

**Files:**
- 一時変更（コミットしない）: `src/Core/Rendering/Visual/VisualPalette.cs` の `AdjustContrast`・`AdjustSaturation`
- 出力（git 管理外）: `.superpowers/sdd/2026-12-15-visual-phase5-finish/measure/grade-<コントラスト>-<彩度>/`

- [ ] 次の 5 通りを撮る（コントラスト, 彩度）: (1.00, 1.00)（調整なしの基準）、(1.06, 1.08)（現状）、(1.10, 1.08)、(1.06, 1.15)、(1.10, 1.15)。各条件で `visual-sky-fog`・`visual-light`・`visual-water`・`visual-grass` を Medium で 1 回ずつ撮る。
- [ ] 各条件で、`result.json` の実測値（平均色、平均彩度、輝度比）を 1 つの表にして台帳へ書く（条件 × 台本 × 値）。表の下に、Core の `ColorGrading.Apply` による予測値と実測の差を、平均色 1 点について書く（式の一致は「見込み」だったので、ここで初めて確かめる。差の大きさだけを書き、原因は推測しない）。
- [ ] 検証: 作業後 `git diff` で `VisualPalette.cs` が元に戻っている。`dotnet test tests/Core.Tests` 全件通過。コミットなし。

### Task 6: パレットの微調整と、3 つのゴールの画像の承認（判断）

モデル: `sonnet`（美しさ・暖色・彩度の判断。レビューは `haiku`）

**Files:**
- Modify: `src/Core/Rendering/Visual/VisualPalette.cs`（`AdjustContrast`・`AdjustSaturation`、必要なら `Sun`・`SunEnergy`・`Ambient`・`AmbientEnergy`・霧・空の色。**値を変えたら `VisualPaletteTests` を同じコミットで直す**）、`mods/base/blocks/grass.json`（草の色。必要なときだけ 1 回）
- Test: `tests/Core.Tests/VisualPaletteTests.cs`

- [ ] **コントローラが** Task 5 の 5 条件の PNG を開き、ゴール A（立体感: 面ごとの明暗、AO、模様）、B（空気感: 空の縦変化、遠景の霧、暖色）、C（水: 半透明、深さの濃さ、泡）の見え方を条件ごとに所見に書く。基準は仕様 §1.2 の After の項目と、「コテージコアらしい暖色で、過飽和でない」。1 条件を選び、理由を 2〜3 行で書く。
- [ ] 草の色（仮の `[60, 170, 60]`）を `visual-grass` の画像で判断する。周囲の暖色の空・霧と喧嘩していれば、1 回だけ色を決めて `grass.json` を直し、`visual-grass` を撮り直して開く（最大 2 回。決まらなければ元の値のまま、「草の色は仮のまま」を台帳に書き、Issue にして番号を書く）。草のアートの側面（Issue #20: 側面の反転は Faces ブロックだけ）は直さない。
- [ ] 太陽・環境光・霧・空の微調整は、画像で「暖色が足りない」「日陰が暗すぎる／平板」と書けるときだけ、変える定数を **最大 3 つ** に絞り、変更前後の PNG を 2 枚ずつ開いて確かめる。仕様の暖色化の方針（色の調整ではなく光の色で出す）に従う。変えなかった場合は「変更なし」と理由を書く。
- [ ] 選んだ設定で `visual-light`・`visual-sky-fog`・`visual-ao-corner`・`visual-texture`・`visual-water`・`visual-grass` を Medium で撮り、コントローラがゴール A・B・C ごとに「承認／差し戻し」を書く（差し戻しなら理由と、直す定数）。承認できない項目は **「未承認」のまま残し**、最終報告に書く（承認済みと書かない）。
- [ ] 検証: `dotnet test tests/Core.Tests` 全件通過、`dotnet build` 警告 0、各台本の終了コード（しきい値は Task 7 で決めるので、ここでは失敗してもよい。失敗した項目と実測値を台帳に書く）。`bash tools/license-check/check.sh`。コミット。

### Task 7: しきい値の較正（実測値から決める）

モデル: `haiku`（決め方は下に全部ある。レビューは `haiku`）

**Files:**
- Modify: `tests/visual/scenarios/visual-texture.json`、`visual-art-texture.json`、`visual-grass.json`、`visual-art-resolution.json`、`visual-grass-bottom.json`、`visual-light.json`、`visual-sky-fog.json`、`visual-ao-corner.json`、`visual-water.json`（しきい値の数値だけ。キーや構造は変えない）
- Test: なし（台本の値。検証は台本の実行）

**決め方（測った値 → 余白 → 決めた値。表を台帳に書く）:**
- 下限の期待値（`min_stddev`、`min`、`min_delta`、`min_ratio` など）= **Task 6 の最終設定で 3 回測った最小値の 50%**（stddev）または **最小値と対照値の間の 1/3 だけ最小値側へ寄せた値**（比・差。例: 最小 1.40、対照 1.00 なら 1.40 − (1.40 − 1.00)/3 ≒ 1.27）。小数第 2 位に切り捨てる。
- 上限の期待値（`max`、`max_ratio`）= 最大値に、最大値と対照値の差の 1/3 を足した値。
- **対照値（否定の対照）を必ず測る**: 模様のない面（`min_stddev` 用: 模様の無い単色のブロックか、レンダリングで無地になる面）、水なし（C1 の対照）などで、しきい値が通ってはいけない値を測り、決めた値がそれより厳しい側にあることを表に示す。対照が作れない項目は、しきい値を変えず台帳に「対照が無いため据え置き」と書く。
- Task 1 のばらつきが 0 でなければ、その大きさの 2 倍を最小余白とする。
- 現行の値より **緩める変更** は、理由を 1 行ずつ台帳に書く（緩める変更が 3 件を超えたら、立ち止まって Task 6 の設定を見直す）。
- #16（C2 の 0.9、FoamStart 0.2）は **据え置く**。仕様の 0.8 / 0.35 と実測の差だけを表の注に書く。

- [ ] 上の決め方に従い、全台本の値を更新する。更新前後の値を台帳に表にする。
- [ ] 検証: 全台本を Medium で実行して終了コード 0。続けて **対照の台本**（しきい値が通ってはいけない状態）を 1 つ以上実行して終了コード 1 になること（例: 模様のない面を指す一時の台本。一時ファイルはコミットしない）。`dotnet test tests/Core.Tests` 全件通過。コミット。

### Task 8: 形のあるブロックの AO（任意）

モデル: `sonnet`（箱の面の角の扱いに判断が要る。レビューも `sonnet`）。**Task 3〜7 が終わり、コントローラが「続ける」と台帳に書いたときだけ実施する。** 実施しなければ、仕様 §8 の「任意項目」は「見送り」と最終報告に書く（Issue にする: 「形のあるブロックの AO」）。

**Files:**
- Modify: `src/Core/Rendering/Visual/AmbientOcclusion.cs`、`src/Core/Rendering/ChunkMesher.cs`（`EmitBox` の呼び出し側）
- Test: `tests/Core.Tests/ChunkMesherAoShapeTests.cs`（新規。登録簿・ワールドの作り方は `ChunkMesherAoTests.cs` に合わせる）
- Create: `tests/visual/scenarios/visual-ao-shape.json`

- [ ] 先に `ChunkMesher.EmitBox` と `AmbientOcclusion` を読み、箱の面のうち「ブロックのセル境界に接している面」と「セルの内側にある面」を区別できるか台帳に書く。区別できなければ、この Task は実施せず Issue にする。
- [ ] 範囲は仕様の「箱の外側の面だけ」。セルの境界に接する面だけ、既存の AO の式（`level` と `AO_CURVE`）を、その面の法線方向に 1 つ出た層の 3 ブロックで当てる。内側の面は今のまま（level 3 = 基本色）。
- [ ] テスト（失敗を先に確認してから実装）: (1) 階段（または柵）の外側の面が、隣に不透明ブロックの壁があるとき基本色より暗い頂点を持つ。(2) 隣が空気だけなら全頂点が基本色のまま。(3) セルの内側の面の色が AO の有無で変わらない。(4) 既存の `ChunkMesher*Tests` が全件通る。
- [ ] `visual-ao-shape.json`: 壁際に置いた階段の外側の面と、離れた同じ面の輝度比（`point_luminance_ratio`）。しきい値は Task 7 の決め方で、実測から。
- [ ] 検証: `dotnet test tests/Core.Tests` 全件通過、台本の終了コード 0、**コントローラが PNG を開いて**角の暗さが自然か（筋・破綻が無いか）を書く。コミット。

### Task 9: 最終確認と記録

モデル: 撮影と一覧の作成は `haiku`。画像の判断と承認はコントローラ（サブエージェントに判断させない）。

**Files:**
- Create（git 管理外）: `.superpowers/sdd/2026-12-15-visual-phase5-finish/final/`（最終の PNG と動画）
- Modify: `docs/superpowers/specs/2026-12-13-visual-design.md`（§7.1 に影の結論の Ruling、§7.3 の未決事項 4 へ「既定: High は影・Glow・MSAA 4、Medium は影なし、の設定項目として実装済み」と段階 5 の結論を追記。内容は台帳と同じ）

- [ ] 最終設定で、全台本を Medium で実行して終了コードが 0。`SANDBOX_GRAPHICS=high` で `visual-light`・`visual-sky-fog`・`visual-water`・`visual-grass`（任意で `visual-shadow`）を撮る。`dotnet build SandBoxGame.csproj` 警告 0、`dotnet test tests/Core.Tests` の件数（1653 + この計画で足した件数）、`bash tools/license-check/check.sh` を実行して台帳へ。
- [ ] ゴール A・B・C の代表の PNG を各 1〜2 枚選び（Medium と High の対）、`final/` に集める。水の動きは、Xvfb 上で `ffmpeg`（x11grab）の短い動画（数秒）を 1 本作る。作れなければ「動画: 未実施（NOT RUN）」と書く。
- [ ] **コントローラが** `final/` の PNG を全部開き、ゴール A・B・C を「承認／未承認」で書き、影の結論（有効／無効と根拠）を書く。承認が出るまで Task 6 へ戻る（最大 2 周。超えたら未承認のまま最終報告に書き、Issue にする）。
- [ ] 仕様の更新、台帳の最終整理（Ruling をすべて列挙、保留の Minor、Issue 番号）。コミットして main へ進める。台帳の Ruling は最終メッセージにまとめてからワークスペースを削除する（CLAUDE.md §3）。
- [ ] 最終報告に「未実施（NOT RUN）」として必ず残す項目: 実機 GPU の速度と見た目、Forward+・Mobile の見た目、アニメーションの滑らかさ、Task 8 を実施しなかった場合はその旨。

---

## 確定した Ruling

- Ruling: 影を High で有効にする条件は、(a) 破綻なし、(b) 影の輝度比が台本で確認できる、(c) llvmpipe の所要時間が Medium の 2 倍以内、の 3 つで、**測る前に台帳へ固定する** — 結果を見てから基準を動かすと判断が恣意的になる — 外れた場合: 2 倍が厳しすぎ／甘すぎなら、実機で測ってから High の影を切り替えるだけ（プリセットの 1 項目）。
- Ruling: 撮影設定の切り替えは環境変数 `SANDBOX_GRAPHICS`（既定 Medium）にする — 台本の形式と `run.sh` を変えずに済み、CI の既定が変わらない — 外れた場合: 台本ごとに設定を指定したくなったら、`setup` に `graphics` キーを足す（Core の台本パーサの変更）。
- Ruling: CI の合否に使うしきい値は Medium（影なし・Glow なし・MSAA 2）で測り、High は画像を読む補助だけにする — 「出荷する設定」と「検査する設定」が違う点は R2 で認めてある — 外れた場合: High の見た目だけが壊れる不具合を CI が見逃す。`visual-shadow` を High で回す手順を台帳に残して補う。
- Ruling: しきい値の余白は、最小実測値と対照値の間の 1/3（stddev は 50%）とする — 数字の根拠が無いまま緩めず、否定の対照が失敗側に残る — 外れた場合: 余白が狭すぎて CI が揺れる。Task 1 のばらつきの 2 倍を最小余白とする規則で緩和し、それでも揺れたらそのしきい値だけ広げる。
- Ruling: Task 5 のコントラスト・彩度の掃引は 5 通りに絞る — 全探索は費用が大きく、画像の判断が追いつかない — 外れた場合: 5 通りに良い条件が無ければ 1 周だけ追加の掃引をする。
- Ruling: パレットの微調整は、定数を最大 3 つまで、画像で理由を書けるときだけ変える — 好みの調整が際限なく続くのを避ける — 外れた場合: 承認できなければ Task 9 で差し戻し（最大 2 周）。
- Ruling: 草の色だけは `mods/base` の値を 1 回だけ直してよい — 仮の値と台帳にあり、周囲の色に合わせるのは見た目の仕上げ。他の mod の `color` は仕様 §6 のとおり触らない — 外れた場合: 草の色が mod の意図とずれるなら、色の変更だけ元に戻す（1 ファイル）。
- Ruling: Task 8（形のあるブロックの AO）は任意で、コントローラの合図があるときだけ行う — 仕様は初期段階で対象外としており、ゴール A〜C の条件でもない — 外れた場合: 階段・柵の角が平板に見えたままになる。見送りなら Issue にして残す。
- Ruling: #16 は据え置き — オーナーの判断待ちで、勝手に仕様側へ寄せると決定を奪う — 外れた場合: C2 と泡のしきい値が緩いまま。実測との差だけ記録してあるので、判断が出たら数値 2 つの変更で済む。
