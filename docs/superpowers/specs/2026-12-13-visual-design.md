# 見た目の設計（ビジュアル刷新）

日付: 2026-12-13 / 対象: Godot 4.3 .NET (C#) / 状態: 設計案（実装前）

この文書は設計だけを書く。コードは変更していない。Godot は起動していないので、エンジン上の動作・見た目・速度はすべて **NOT RUN**（未実施）である。
調査した事実は第2章に URL 付きで書き、確認できなかったものは「未確認」と明記する。

---

## 1. 目的と「良くなった」の具体的な意味

### 1.1 現状（コードを読んで確認した事実）

| 項目 | 現状 | 根拠 |
|---|---|---|
| メッシュ | `ChunkMesher`（Core）が隣接面カリング済みの `MeshData`（頂点・法線・頂点色・インデックス）を作る。UV なし | `src/Core/Rendering/ChunkMesher.cs`, `MeshData.cs` |
| 変換 | `MeshConverter.ToArrayMesh` が 1 サーフェスの `ArrayMesh` にする。巻き順を (0,2,1) に入れ替える | `src/Godot/MeshConverter.cs` |
| マテリアル | `StandardMaterial3D { VertexColorUseAsAlbedo = true }` を全チャンクで共有 | `src/Godot/ChunkNode.cs` |
| 光 | `scenes/Main.tscn` に `DirectionalLight3D` が 1 つだけ（影なし、色は白）。`WorldEnvironment` は無い | `scenes/Main.tscn` |
| 空 | Environment が無いので Godot 既定の単色背景（灰色） | 同上 |
| 水 | ブロック定義に水・液体の概念が無い（`BlockDefinition` は名前・不透明か・色・行動・形だけ） | `src/Core/Blocks/BlockDefinition.cs`, `mods/base/blocks/` |
| 確認 | `tools/visual-check/run.sh` が Xvfb 上で `--rendering-method gl_compatibility` で起動し、台本どおりに操作して PNG を保存する。検査は「ブロック ID・状態」のみで、画素は測っていない | `tools/visual-check/run.sh`, `src/Core/Verification/Scenario.cs` |

### 1.2 三つの前後ゴール

「良くなった」を次の三つに分け、それぞれ画面を撮って測れる形にする。しきい値は初期案で、最初に撮った画像で較正する（較正前の値は未検証）。

**ゴール A: 立体感（光と面の差）**
- Before: 同じ色の箱が、面の向きによらず同じ色で塗られる（Lit だが光が白 1 本で、環境光は既定）。
- After:
  - A1 面の向きで明るさが変わる。上面 > 側面 > 下面の順（`LookBlock` 先の立方体で、上面と日陰側の側面の平均輝度比が 1.25 以上）。
  - A2 凹んだ角に環境遮蔽（AO）が出る。壁際の床の画素が、離れた床より暗い（輝度比 0.85 以下）。
  - A3 ブロックの面に細かい模様と縁の暗さがある（同一面の画素の輝度の標準偏差が 0 でなく、縁の画素が内側より暗い）。

**ゴール B: 空気感（空・霧・色調）**
- Before: 背景が単色の灰色。遠景も近景も同じ色。
- After:
  - B1 空が縦に変化する。画面最上部の帯と地平線直上の帯で、輝度差が 0.08 以上、かつ上が青寄り（B−R が地平線側より大きい）。
  - B2 遠くの地面が霧色に寄る。同じ種類の床ブロックの画素で、遠い点が近い点より霧色（238,214,182）に近い。
  - B3 全体が暖色寄り（コテージコア）。画面全体の平均色で R ≥ B、かつ彩度が過飽和でない（平均彩度 0.15〜0.55）。

**ゴール C: 水の質**
- Before: 水が無い。
- After:
  - C1 水面が半透明で、水底のブロックが透けて見える（水の画素が、同じ位置の水なしの画素と完全には一致せず、水底の色の影響が残る）。
  - C2 深い所ほど色が濃く暗い（深さ 5 の水の画素の輝度 / 深さ 1 の水の画素の輝度 ≤ 0.9（段階 4 で 0.8 から変更。#16）、かつ深い方がより青緑寄り）。
  - C3 波が動く（時刻をずらした 2 枚の撮影で、水領域の画素の変化率が 0.5% 以上、水以外の領域は一致）。
  - C4 岸（水が地面に接するところ）に泡の明るい縁がある（岸の画素帯が、水の中央より明るい）。

### 1.3 人が見る項目（自動では測れない）

「居心地がよい」「コテージコアらしい」「水が綺麗」は、画像を人またはエージェントが読んで判断する。自動の測定は、明らかな退行（空が灰色に戻る、AO が消える）を拾うための最低限の網である。

---

## 2. 参考資料

調べ方: WebSearch の標準モードを先に使い、薄かった 2 件（Terabit、Cube Life）だけ拡張モードで再検索した。取得したのは検索結果の要約であり、各ページ本文を全部読んだわけではない。検索結果の要約に書かれていた範囲だけを「確認」とした。

| 出典 | 取り入れるもの | 取り入れないもの | 確認状況 | URL |
|---|---|---|---|---|
| Complementary Shaders（Reimagined/Unbound） | 高度な AO、大気霧の色の扱い、水の屈折・吸収・反射、擬似的な半影の影という「方向性」 | スクリーン空間 AO、屈折、視差遮蔽マッピング、時間的フィルタ（Compatibility で動かない／重い） | 要約で確認。公式の最新機能表は未読 | https://modrinth.com/shader/complementary-reimagined/changelog / https://www.curseforge.com/minecraft/customization/complementary-reimagined |
| BSL Shaders | リアルタイム影、ボリューメトリック光、AO、ブルーム、カスタマイズできる水と雲、内蔵アンチエイリアス | ボリューメトリック光、被写界深度、モーションブラー（重い／方針外） | 公式一覧の要約で確認。水の反射の有無は要約では不明（Modrinth のタグに Reflections あり） | https://www.curseforge.com/minecraft/customization/bsl-shaders |
| Minecraft Vibrant Visuals | 方向性のある光、距離で霞む霧、水の見た目の改善、「遅延ライティング（PBR）で全体を統一する」考え方 | 遅延ライティングの描画パイプライン、サブサーフェス散乱、反射（Bedrock の RenderDragon 前提） | 3 つの記事の要約で確認。Java 版の時期は不明 | https://learn.microsoft.com/en-us/minecraft/creator/documents/deferredlighting / https://news.xbox.com/en-us/2025/03/25/minecraft-vibrant-visuals/ / https://www.pcgamer.com/games/survival-crafting/minecraft-vibrant-visuals-update |
| Cottagecore（配色） | やわらかく暖かい色、くすんだ自然色（緑・青・クリーム・桃・茶）、真っ白を避ける、濃い色は少量の差し色 | 家具・衣装など視覚以外の要素 | 要約で確認。具体的なヘックス例は Filmora の 2 配色（Mossy Stone Hearth: #f3ebe1 #c4b39e #8e7a63 #6b7a63 #3f4a3c） | https://filmora.wondershare.com/video-creative-tips/cottagecore-color-palette.html / https://www.apartmenttherapy.com/cottagecore-color-palette-37472640 |
| **Terabit** | （なし） | （なし） | **未確認。** 「Terabit」「Terrabit」とも、ボクセルゲームとしてはヒットしなかった（標準と拡張の両方で検索。出たのは Cubyz、Vintage Story、Starbase、Terasology など別作品）。どちらの綴りが正しいか確定できない。オーナーに作品名・開発元・URL を聞く（第7章の未決事項） | 該当 URL なし |
| **Cube Life: Island Survival** | 「半透明・深さで色が変わる・波がある」というオーナーの記述を水の目標にする | 具体的な描画手法（実装が不明） | ゲームの存在は確認（開発元 Cypronia、2018-04-20 Steam 公開、島のサバイバル）。**水の描画の具体は未確認**（検索で水の描画に触れる資料が出なかった）。したがって水の要件はオーナーの記述が根拠で、当ゲームの実際の見た目とは未照合 | https://store.steampowered.com/app/760800/Cube_Life_Island_Survival/ / https://en.wikipedia.org/wiki/Cube_Life:_Island_Survival |
| Godot の機能表（Compatibility と Forward+ の比較） | 使える機能の判断 | Forward+ 専用機能 | 公式 stable ドキュメントの表を取得して確認。**ただし stable は 4.3 より新しい版の可能性があり、4.3 での厳密な表は未確認**。4.3 に関する補足は下の記事 | https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html / https://godotengine.org/article/rendering-priorities-september-2024/ |
| AO の頂点計算（ボクセル向けの定番手法） | 辺 2 つと角 1 つの占有から 0〜3 を決める式、四角形の対角線の入れ替え | なし | **URL は検索していない（記憶に基づく）。未確認** | https://0fps.net/2013/07/03/ambient-occlusion-for-minecraft-like-worlds/ |

### 2.1 Godot の Compatibility で使えるか（第3〜4章の前提）

公式 stable の表と 2024-09 の記事から読み取れた範囲。4.3 そのものでの動作は **NOT RUN**。

| 機能 | stable の表の記述 | 本設計での扱い |
|---|---|---|
| 深度・高さの霧 | 対応 | 使う |
| 体積霧（Volumetric Fog） | 非対応 | 使わない |
| SDFGI | 非対応 | 使わない |
| SSR | 非対応 | 使わない |
| SSAO | 表では「対応」と出たが、検索の別要約と食い違い、4.3 で動くか未確認 | **使わない**（頂点 AO で代替する。動いたらおまけ） |
| Glow | 対応（4.3 の記事にも Compatibility への取り込みの記述） | 弱く使う（任意） |
| Adjustments（明るさ・コントラスト・彩度） | 対応 | 使う |
| MSAA 3D | 対応（アルファ to カバレッジなし） | 2x を使う（任意） |
| FXAA | 非対応 | 使わない |
| 指向性ライトの影 | 表に直接の記述なし | 影は段階的に試す（4.4 節） |
| 半透明（blend_mix）、頂点シェーダの変位 | 表に記述なし。Godot の基本機能なので Compatibility でも動くと見込むが **未確認** | 水で使う（第 5 章で最初に動作確認） |

---

## 3. 取りうる方式と選択

### 方式 A: 頂点に光を焼く + 標準ライト（ハイブリッド）【採用】

- 頂点 AO・水の深さ・岸の情報を Core が計算し、頂点色と UV に入れる。Godot 側は標準の `DirectionalLight3D` + `Environment`（空・霧・調整）+ `StandardMaterial3D`（ブロック）+ 小さな水シェーダ 1 本。
- ブロック用のシェーダは書かない。模様は Core が作った 16x16 のタイルを atlas にして UV で貼る。
- 得るもの: Compatibility で確実に動く見込み。頂点 AO と模様はテストを Core に書ける。シェーダは水だけなので、第 6 章の「エンジンの描画全体を作り直さない」を守れる。
- 失うもの: 動的な影は標準ライトの影に頼る（Compatibility の品質は限定的）。光源（松明など）の頂点ライトは扱わない。AO は頂点の 4 値の補間なので、斜めに筋が出ることがある（対角線の入れ替えで軽減）。

### 方式 B: 完全に焼く（ライトなし、Unshaded）

- 面の向きの明暗も頂点色に焼き、`ShadingMode = Unshaded`。
- 得るもの: 最も軽く、CI（llvmpipe）でも確実。見た目が完全に決定的で、画素の測定が安定する。
- 失うもの: 太陽の向きを変えても見た目が変わらない。影・ハイライト・水の光沢が作れない。「最新の Minecraft とシェーダ」という方向性からは遠い。

### 方式 C: 全面カスタムシェーダ（シェーダパック風）

- ブロックも水もカスタム spatial シェーダ。影のカスケード、SSAO 風の処理、ボリューメトリック風の霧を自前で書く。
- 得るもの: 参考資料に最も近い見た目の上限。
- 失うもの: Compatibility では体積霧・SSR・SDFGI が使えず、自前実装は重い。Xvfb + llvmpipe の CI で遅くなる／落ちる危険が大きい。保守する量が増え、第 6 章に反する。

### 選択

**方式 A を採る。** 理由: CI が Compatibility 固定という制約の下で、見た目の改善の大半（面の明暗、AO、空、霧、模様、水の深さ色）が、新しいシェーダ 1 本（水）と Core の純粋な計算で得られる。方式 B は計画の第 1 段階の安全網（ライトを使わずに確認できる退避先）として残す（第 7 章 R2）。

---

## 4. 設計

### 4.0 全体の分担

```
src/Core/Rendering/Visual/      （Godot 参照なし。単体テストあり）
  AmbientOcclusion.cs     頂点 AO の段階値と、四角形の対角線の選択
  FaceBrightness.cs       面の向きごとの理論上の明るさ（予測とテスト用）
  TextureAtlasLayout.cs   atlas の升目と UV 計算
  ProceduralTile.cs       16x16 の模様（バイト配列）を決定的に生成
  WaterWave.cs            波の高さ・傾き（正の式）と WaterParams
  WaterShading.cs         水の深さ→色/不透明度、岸の係数
  FogMath.cs              霧の係数（Godot の式に合わせた予測用）
  VisualPalette.cs        空・霧・光・水の色の定数（RGB 整数）
  ImageMetrics.cs         画素バッファ上の測定（平均輝度、帯の比較、変化率）
src/Godot/Visual/               （Godot 専用）
  EnvironmentBuilder.cs   WorldEnvironment・Sky・Fog・Tonemap・Adjustments・Glow を組む
  SunBuilder.cs           DirectionalLight3D の向き・色・影の設定
  BlockMaterialFactory.cs StandardMaterial3D（atlas・頂点色）
  AtlasTextureBuilder.cs  ProceduralTile の結果から ImageTexture を作る
  WaterMaterialFactory.cs ShaderMaterial と water.gdshader
  water.gdshader          水の頂点変位・色・泡
```

`MeshData` は拡張する（Core 内の型）: `Uvs`（`Vec2`）と、水用の第 2 メッシュ `Water`（頂点・法線・頂点色・インデックス）。`MeshConverter` は 2 サーフェスにする（0: 不透明、1: 水）。

### 4.a 光

#### 太陽

- 太陽へ向かう方向（光が来る方向）: `L = normalize(0.45, 0.75, 0.50)` ≒ (0.447, 0.744, 0.496)。
- 光の進む向きは `-L`。`DirectionalLight3D` はこの向きに回して置く（現在の `scenes/Main.tscn` の `Transform3D(1,0,0, 0,0.7,0.7, 0,-0.7,0.7 ...)` は進む向きが (0,-0.7,-0.7) で、-Z 側へ向かう。新しい向きでは +X・+Z 側の面が明るく、−X・−Z 側の面は環境光だけになり、面ごとの差が出る）。
- 色: (255, 236, 204)（暖かい白）。エネルギー: 1.15（初期案）。
- 角度が低すぎると上面が暗くなるので、高さ成分 0.75 を保つ。

面の向き別の拡散光係数 `max(0, n·L)`（理論値。Core の `FaceBrightness` で計算しテストする）:

| 面 | n·L |
|---|---|
| +Y（上） | 0.744 |
| +Z | 0.496 |
| +X | 0.447 |
| −X / −Z / −Y | 0（環境光のみ） |

#### 環境光

- 光源: 色指定（`AmbientLightSource = Color`）。色 (176, 188, 208)（空のやや冷たい青）、エネルギー 0.7。
- 理由: 空由来の環境光（`Sky`）は Compatibility で動く見込みだが、色指定の方が決定的でテストしやすい。日陰の面が冷たい青灰、日向が暖色になり、暖冷の差で立体感が出る。
- 予測: 日陰の面の明るさ ≒ ambient × 0.7、上面 ≒ 1.15 × 0.744 + ambient × 0.7（Godot の拡散係数のスケールは未確認なので、較正は画像で行う。NOT RUN）。

#### 頂点 AO（式の定義）

方式は 0fps の定番手法（出典は未確認、第 2 章）。各面の 4 頂点ごとに、その頂点の角に接する 3 つの隣接ブロック（辺 2 つ side1・side2 と角 corner）の「遮蔽するか」を調べる。

```
遮蔽する = 不透明 かつ 形なし かつ 非アニメ（ChunkMesher.Covers と同じ判定）
level(side1, side2, corner) =
    if side1 && side2 then 0
    else 3 - (side1 ? 1 : 0) - (side2 ? 1 : 0) - (corner ? 1 : 0)
brightness(level) = AO_CURVE[level]   AO_CURVE = { 0.55, 0.72, 0.86, 1.00 }
```

- 隣接の取り方: 面の法線を n とし、n 方向に 1 つ出た層（その面が向いている空間）で、頂点が位置する角の周りの 3 ブロックを調べる。頂点ごとの接線方向は `ChunkMesher.Faces` の頂点順から決める（実装計画で表にする）。
- 頂点色 = `ブロックの基本色 × brightness(level)`（各チャンネルに同じ係数。四捨五入で byte に戻す）。水平な開けた地面は level 3 なので色は現状と同じ（既存テストが壊れにくい）。
- 四角形の対角線の選択（異方性の筋を減らす）: 頂点 0〜3 の level を a0..a3 とし、`a0 + a2 >= a1 + a3` なら現状の分割 (0,1,2)(0,2,3)、そうでなければ (1,2,3)(1,3,0) に変える。`MeshConverter` の巻き順入れ替えは三角形ごとの (0,2,1) なので、この分割の変更とは独立。
- 形のあるブロック（階段、柵など `EmitBox`）への AO は **初期段階では付けない**（箱の内部の角で式が成り立たない）。第 2 段階で、箱の外側の面だけ検討する。
- チャンクの境界: `World.GetBlock` が未読込チャンクを空気として返すため、隣のチャンクが後から読み込まれると AO が古い値のままになる。隣のチャンクの読込・変更時に、境界のブロックに触れるチャンクを再メッシュする必要がある（既存の接続ブロックの再メッシュ処理を確認して流用する。**未確認**）。

#### 影（Compatibility で何ができるか）

- 4.3 の Compatibility で `DirectionalLight3D.ShadowEnabled` が使えるかは、公式の表に直接の記述が無く、**NOT RUN・未確認**。2024-09 の記事は Compatibility が機能面で一通り揃ったと述べるのみ。
- 計画: 段階 5 で `ShadowEnabled = true`、`DirectionalShadowMode = Orthogonal`（分割なし。最も軽い）、`DirectionalShadowMaxDistance = 64`、`ShadowBias`・`ShadowNormalBias` は影のにじみとアクネを見ながら較正（初期案 0.05 と 1.0 は根拠のない出発点）。
- 柔らかさ: `ShadowBlur`（初期案 1.5）。PCSS 風の半影は Forward+ 専用なので使わない。
- 影は「あれば嬉しい」扱い。ゴール A〜C は影なしで満たす。影が llvmpipe で遅すぎたら、`--visual-check` 時だけ影を切る（ruling は第 7 章）。

### 4.b 空と霧

#### パレット（コテージコア寄り。RGB は 0〜255 の整数）

| 名前 | RGB | 用途 |
|---|---|---|
| sky_top | (124, 170, 206) | 天頂（くすんだ空色） |
| sky_horizon | (247, 222, 186) | 地平線（クリーム〜桃のやわらかい色） |
| ground_horizon | (226, 200, 168) | 地平線より下（見えにくいが下を向いたとき） |
| ground_bottom | (150, 140, 120) | 真下（くすんだ茶灰） |
| fog | (238, 214, 182) | 距離霧（sky_horizon より少し深い） |
| sun | (255, 236, 204) | 太陽光 |
| ambient | (176, 188, 208) | 環境光 |
| water_shallow | (132, 204, 196) | 浅い水（やわらかい青緑） |
| water_deep | (24, 80, 112) | 深い水（#47 で濃く） |
| foam | (250, 246, 236) | 泡（真っ白を避けた生成り） |

- 純白 (255,255,255) を避ける、濃い色を少量の差し色に使う、という点が Cottagecore の取り入れ内容（第 2 章）。ブロック自体の色は mod（ゲーム内容）が決める。ここでは空・霧・光・水（エンジン側の見た目）だけを決め、ブロックの色は触らない。
- これらは `VisualPalette`（Core）の定数にし、Godot 側は 255 で割って `Color` にする。値は初期案で、画像を見て調整する。

#### 空

- `Environment.BackgroundMode = Sky`、`Sky` に `ProceduralSkyMaterial`。`SkyTopColor = sky_top`、`SkyHorizonColor = sky_horizon`、`GroundHorizonColor = ground_horizon`、`GroundBottomColor = ground_bottom`、`SkyCurve` 初期案 0.15、`SunAngleMax` は小さめ。
- Compatibility で `ProceduralSkyMaterial` が使えるかは **未確認（NOT RUN）**。使えない場合の退避: `BackgroundMode = Color` で `sky_horizon` 単色にし、ゴール B1 を「半球メッシュの頂点色の勾配」で実現する（実装計画のリスク対応）。

#### 霧

- `Environment.FogEnabled = true`、`FogLightColor = fog`、`FogDensity = 0.012`、`FogSkyAffect = 0.5`、高さ霧は使わない。
- Godot の深度霧は指数式と理解している（`1 - exp(-距離 × 密度)`）が、正確な式は **未確認**。Core の `FogMath.Factor(distance, density) = 1 - exp(-distance * density)` を予測用に置き、実測と合わなければ式を直す。
- 予測値: 32 ブロックで約 32%、64 で約 54%、100 で約 70%、200 で約 91%。カメラの `far = 400` はそのまま。
- 霧の色と空の地平線色を近づけておけば、遠景が空へ溶ける。

### 4.c ブロックの見た目

#### 模様（手続き生成）

- Core の `ProceduralTile.Generate(pattern, seed)` が 16x16 の輝度乗数マップ（0.80〜1.10 程度、byte で 0〜255 に量子化）を返す。外部の画像ファイルは使わない。
- パターン（ブロック定義の任意項目 `"texture"`。省略時は `speckle`）:

| pattern | 見た目 | 生成法 |
|---|---|---|
| `speckle`（既定） | 土・石のざらつき | 各画素に整数ハッシュ（`seed`, x, y）で ±6% |
| `grain` | 木目（水平の筋） | 行ごとのハッシュ ±8% + 画素ごと ±3% |
| `blocks` | 切り石・レンガ | 4 画素ごとに目地（−18%）+ speckle |
| `leafy` | 草・葉 | 2x2 のまとまりのノイズ ±10% |
| `flat` | 模様なし | 全画素 1.0 |

- 乱数は `System.Random` を使わず、整数ハッシュ（例: 32 ビットの混合関数）を使い、結果が実行間・OS 間で決定的になるようにする（テスト・画像比較のため）。
- 縁の暗さ（edge darkening）: タイルの外周 1 画素に 0.90 を掛けて焼き込む。ブロックの継ぎ目に線が出て、箱の輪郭が読める。UV を使うのでシェーダは不要。
- atlas: 4x4 升のタイル（64x64 画素）。1 つの `ImageTexture`。`TextureFilter = NearestWithMipmaps`（遠景のちらつきを抑える）、リピートなし。

#### UV と atlas

- `TextureAtlasLayout.CellUv(pattern, u, v)`: セルの端から半画素内側に寄せて UV を返す（にじみ防止）。`ChunkMesher` は各面の 4 頂点に (0,0)(0,1)(1,1)(1,0) を渡し、パターンの atlas 位置へ写す。
- ブロックの色は頂点色（AO 込み）、模様は atlas の乗数。`StandardMaterial3D.AlbedoTexture = atlas`、`VertexColorUseAsAlbedo = true`。Godot は両者を掛ける（標準の挙動と理解しているが、**NOT RUN**）。
- 頂点色の色空間: Godot 4 は頂点色を線形として扱う。`VertexColorIsSrgb = true` にすると sRGB として扱う。現状の見た目を保つには、実機で両方を撮って選ぶ（第 7 章の未決事項）。

#### 面の明暗

- 面の向きによる明暗は **実ライト**（4.a の n·L と環境光）で出す。頂点色には面の明暗を焼かない（二重にかかるのを避ける）。
- 方式 B（退避）では `FaceBrightness` の値（上 1.00、+Z 0.80、+X 0.75、−X 0.65、−Z 0.60、下 0.50。初期案）を頂点色に掛ける。

### 4.d 水

#### ブロックとデータ

- 水は新しいブロック種として扱う。`mods/base/blocks/water.json`（[ENGINE]）に `"id": "base:water", "opaque": false, "color": [132,204,196], "liquid": true` を足す案。`liquid` は `BlockJson`・`BlockDefinition` に足す新しい項目で、**Core の変更**（実装計画に入れる）。
> 注記（#259）: `liquid: true` と併用できないもの: `opaque: true`・`shape`・`textures`（`src/Core/Mods/BlockJson.cs`）。`liquid` と `texture` は併用できる。書式は `docs/modding.md` §3.4。
- 現在の地形は平らな 1 面（`FlatTerrainGenerator`、`SurfaceY = 8`）で水域が無い。水を見るために、台本の `setup.blocks` で池を作る（既存の仕組みを使う）。地形生成に水域を入れるのは本設計の範囲外（第 7 章）。

#### 水メッシュ（Core が作る）

- `ChunkMesher` は液体ブロックの面を `MeshData.Water` に出す。出す面: 上面（上が空気または液体でない透過ブロック）と、側面（隣が不透明でなく、同じ液体でもない場合）。水と水の間の面は出さない。
- 上面の高さ: ブロック上端より 0.125 低い（y + 0.875）。水面の上に水が連なる場合は 1.0。
- 頂点色に水の情報を入れる（Godot の `Color` へ 0..1 で渡す）:
  - R = 深さ係数 `depth01`: その水ブロックの真上に同じ液体が連なる数を `d`（水面の段は 0、最大 8）とし、`depth01 = d / 8`。水面 0（浅い）、底に近いほど 1 に近い（深い）。
> 注記（#200）: 以前は「下へ連なる数」で数えていたため、水面が最も深く・底が最も浅く描かれていた。水面を浅くする向きに直した。
  - G = 岸係数 `shore01`: 頂点の周りの水平 8 近傍に、液体でない不透明ブロックがあれば 1、無ければ 0。頂点が岸の角にあるときは補間で滑らかに 0〜1 になる（頂点ごとに 4 つのブロックで平均: `shore01 = 非水の不透明の数 / 4`）。
  - B = 波の振幅係数 `amp01`（岸では波を弱める: `1 - 0.6 * shore01`）。
  - A = 1。
- 深さの測り方を Core に置くので、深度テクスチャ（Compatibility での可否が未確認）を使わずに、深さ色と泡を作れる。

#### 波の高さ（Core が正の式を持つ）

`WaterWave.Height(x, z, t, p)` は 3 つの正弦の和（x, z はワールド座標、t は秒）:

```
h(x, z, t) = Σ_{i=0..2} A_i * sin( dot(k_i, (x, z)) + ω_i * t + φ_i )
p.Amplitudes   = { 0.060, 0.0375, 0.018 }     // ブロック単位。合計の最大 0.1155（#48: 旧 0.040, 0.025, 0.012 は 1.5 倍）
p.Directions   = { (1.0, 0.3), (-0.6, 1.0), (0.2, -1.0) }  // 正規化して使う
p.Wavelengths  = { 6.0, 3.1, 1.7 }            // k = 2π / 波長
p.Speeds       = { 0.8, 1.1, 1.5 }            // ω = k * 速さ
p.Phases       = { 0.0, 1.7, 4.1 }
```

- 値域: `|h| ≤ ΣA_i = 0.1155`。水面の上端（y+0.875）に足しても 0.9905 で、ブロック上端（y+1.0）の手前に収まる（#48）。
- `WaterWave.Slope(x, z, t, p)` は ∂h/∂x と ∂h/∂z を解析式で返す（法線 `(-hx, 1, -hz)` 用）。
- ゲーム側の用途: プレイヤーが水に浸かる高さの判定、浮かぶものの高さに使える（本計画では使わない。将来用）。
- **Godot の役割**: `water.gdshader` の `vertex()` が同じ式を実装し、`uniform` で `WaterParams`（Core の `WaterParams` を `ShaderMaterial.SetShaderParameter` で渡す）を受け取る。頂点の y に `h * amp01` を足し、`fragment()` で `Slope` から法線を作る。**式が二重実装になる**ので、`WaterWave` の定数は Core が唯一の出所とし、シェーダは uniform で受ける。シェーダと C# の一致は、Core の単体テストでは測れない（第 5 章、第 7 章 R4）。
- 時刻 `t` は Godot の `TIME`（シェーダ）。台本の撮影で時刻を固定したい場合は、uniform `time_override` を用意し、検査時だけ固定する（第 5 章）。

#### 水の色と半透明（`WaterShading`、Core）

```
depthFactor  = 1 - exp(-3.0 * depth01)          // 浅い所で急に色が付き、深いと飽和
color        = lerp(water_shallow, water_deep, depthFactor)
alpha        = lerp(0.55, 0.88, depthFactor)
```

> 注記（#214・#81）: 現在の調整値は `DepthFalloff = 2.0`・`AlphaDeep = 0.80`（コミット 0d66779「水の透明度と深さの変化を既存ゲームに近づける」で変更）。上の式の 3.0 と 0.88 は調整前の値で、今は使わない。`WaterShading.cs` と `WaterShadingTests.cs` の値が正。
> Ruling: 水の調整値は 2.0 / 0.80 を正とする — 0d66779 が意図的な調整だったため — 間違っていた場合の費用: 定数 2 つの変更と、テストの 2 行。

- `fragment()` は頂点色の R（`depth01`）から同じ式で色とアルファを決める（式の一致は uniform の定数で保つ）。
- 空の反射: フレネル近似 `f = pow(1 - dot(N, V), 3)` で、水の色を `sky_horizon` 側へ混ぜる（`f × 0.6` まで）。SSR は使わない。
- 太陽の光沢: `SPECULAR` と `ROUGHNESS = 0.12`。Glow が動くなら光沢が少し滲む。
- 半透明: `render_mode blend_mix, depth_draw_never, cull_back;`（水の裏面は描かない。水中に入ったときの見た目は第 6 章で対象外）。不透明メッシュより後に描く（透明パスで自動的にそうなる）。
- 注意: 水メッシュは Core の `MeshData.Water`。1 チャンクの 2 つ目のサーフェスで、`ChunkNode` が 2 つのマテリアルを `SetSurfaceOverrideMaterial` で割り当てる。

#### 泡（岸）

- `fragment()` で、上面の固体に接する辺からの距離 `d`（面の中の座標を UV で渡して求める。`fract(world_xz)` は面の端で 0 に戻るので使わない）に対し `foam = 1 − smoothstep(0, 0.125, d)`。辺は頂点色 A に 4 ビット（西・東・北・南）を 15 で割って持つ（#62。旧: 頂点の岸値の `smoothstep(0.2, 1.0, shore01)` は段階 4 で 0.35 から変更。#16）。側面には泡を出さない。さらに時間で揺らす: `foam *= 0.6 + 0.4 * sin(波の位相 + 世界座標の高周波ノイズ)`（ノイズはシェーダ内の整数ハッシュ。外部テクスチャなし）。
- 最終色 = `mix(水の色, foam 色, foam × 0.85)`、アルファは `max(alpha, foam)`。
- 泡の線の幅は 1/8 ブロック（`WaterShading.FoamLineWidth`）。辺のビットは上面の 1 枚ごとに持つので、岸の帯（約 1 ブロック）に縛られない（#62。旧記述: 頂点補間で最大 1 ブロック程度の幅）。

### 4.e 後処理

| 項目 | 設定（初期案） | 備考 |
|---|---|---|
| トーンマップ | `Filmic`、`TonemapWhite = 6.0`、`TonemapExposure = 1.0` | Compatibility で使える見込み（未確認） |
| 調整 | `AdjustmentEnabled = true`、`AdjustmentBrightness = 1.0`、`AdjustmentContrast = 1.06`、`AdjustmentSaturation = 1.08` | 表で対応と確認した |
| Glow | `GlowEnabled = true`、`GlowIntensity = 0.25`、`GlowHdrThreshold = 1.0`、`GlowBloom = 0.0` | 任意。水の光沢と太陽だけ光る |
| MSAA 3D | `Viewport.Msaa3D = Msaa.Msaa2X` | 表で対応。llvmpipe で遅ければ `--visual-check` で 0 にする（R5） |
| FXAA | 使わない | Compatibility 非対応（表） |
| SSAO | 使わない | 4.3 で動くか未確認。頂点 AO で代替 |
| 暖色化 | 色の調整ではなく、光の色（sun, ambient）で出す | Environment の調整に色味の項目が無いため |

- すべての Environment 設定は `EnvironmentBuilder`（Godot）で組み、`Main._Ready` が `WorldEnvironment` ノードを足す。シーンファイル `scenes/Main.tscn` は、`Sun` の向きの変更を除き触らない（実装計画で決める）。

---

## 5. テストのしやすさ（確認方法）

既存の確認（`tools/visual-check/run.sh`）は、Xvfb + Compatibility で Godot を動かし、`GetViewport().GetTexture().GetImage()` を `SavePng` している（`VisualCheckHarness.SaveSnapAsync`）。画素の測定は未実装。次を足す案。

### 5.1 Core の単体テスト（`dotnet test`、Godot 不要）

| 対象 | テスト内容 |
|---|---|
| `AmbientOcclusion` | 入力 8 通り（side1, side2, corner）の level が 0〜3 の表どおり。両辺が遮蔽なら 0。対角線の選択が a0+a2 と a1+a3 の大小で決まる |
| `ChunkMesher` + AO | 平らな地面の上面の頂点色が基本色と一致（level 3）。壁際の頂点が暗い。ブロックを足して隣のチャンクの境界で AO が変わる |
| `ProceduralTile` | 同じ seed で同じバイト列。値域。外周が内側より暗い。パターンごとに異なる |
| `TextureAtlasLayout` | UV が 0..1 に収まり、セルの外に出ない |
| `WaterWave` | 値域 |h| ≤ ΣA、t に対する周期性（`t + 2π/ω`）、`Slope` と数値微分が近い |
| `WaterShading` | depth01 に対して色が単調に深い色へ、アルファが単調増加 |
| `ChunkMesher` + 水 | 水と水の間の面が出ない。水面が y+0.875。depth01 が水柱の数に一致。岸係数が接する不透明ブロックで増える |
| `FogMath` | 距離に対して単調増加、0 で 0、飽和 |
| `ImageMetrics` | 合成した画素バッファ（グラデーション、AO を模した暗い帯）に対し、期待どおりの数値 |

これらは **すべて新規に書くテストで、現時点では存在しない**。実行結果は無い（NOT RUN）。既存の `ChunkMesherTests` のうち色を厳密に比べるものは、AO の導入で影響を受けうる（平らな面は level 3 で同じ色のはず。第 1 段階で確認する）。

### 5.2 撮影での測定（Xvfb + llvmpipe + Compatibility）

台本（`tests/visual/scenarios/*.json`）に、新しい期待値の種類を足す案。画素バッファの計算は Core（`ImageMetrics`）、`Image` から `byte[]` への変換とカメラ投影は Godot（`VisualCheckHarness`）。

| 期待値（新） | 意味 | 対応ゴール |
|---|---|---|
| `band_luminance_delta` | 画面の 2 つの水平帯の平均輝度の差としきい値（空の上端と地平線直上） | B1 |
| `band_blue_red_delta` | 2 帯の (B−R) の差 | B1 |
| `point_luminance_ratio` | ワールド座標 2 点を `Camera3D.UnprojectPosition` で画面に投影し、各点の周り 5x5 の平均輝度の比 | A1, A2, C2 |
| `point_fog_distance` | 同種のブロックの 2 点（近・遠）で、遠い方が霧色に近い | B2 |
| `image_mean_color` | 画面全体の平均 RGB・彩度の範囲 | B3 |
| `region_variation` | ある点の周りの標準偏差が下限以上（模様の存在） | A3 |
| `frame_diff_ratio` | 同じ台本内の 2 枚の撮影の差の割合（水領域 vs それ以外の領域） | C3 |
| `point_foam_brightness` | 岸の点が水中央の点より明るい | C4 |

台本の例:
- `visual-ao-corner.json`: 石の壁と床で凹角を作り、カメラを斜め上から向ける。壁際 1 点と離れた床 1 点を `point_luminance_ratio ≤ 0.85`（A2）。上面と −X 側の側面で `≥ 1.25`（A1）。
- `visual-sky-fog.json`: ピッチを上げて地平線を入れる。`band_luminance_delta`、`band_blue_red_delta`、遠近の床で `point_fog_distance`（B1, B2）。
- `visual-water.json`: 深さ 1 と深さ 5 の池を並べる。`point_luminance_ratio ≤ 0.8`（C2）、岸の泡（C4）。時刻を変えた 2 回の `snap` で `frame_diff_ratio`（C3）。

実装の注意（画像の決定性）:
- llvmpipe は GPU と結果が少し違うので、厳密一致ではなくしきい値で測る。MSAA と Glow の有無で値が動くので、しきい値は検査時の設定で較正する。
- 水の時刻: `TIME` はフレームに依存するので、検査では `time_override` を使い、2 枚の撮影の時刻差を決める。
- `snap` の `within_seconds` は検査の成立を待つ仕組みだが、画素の期待値は撮影した画像に対して計算するので、「成立を待つ」と順序が違う。撮影後に評価する（`SaveSnapAsync` の後）設計を、実装計画で決める。

### 5.3 自動では測れないこと（正直に）

- 美しさ、居心地、コテージコアらしさ。画像を人またはエージェントが読んで判断する。
- 実機 GPU の速度と見た目。CI は llvmpipe（ソフトウェア描画）なので、フレームレートは参考にならない。
- Forward+ や Mobile での見た目（本設計は Compatibility だけを対象にする）。
- 影の品質（アクネ、にじみ）。画像を人が読む。
- シェーダの式（水の波）と Core の式（`WaterWave`）の一致。Core の単体テストは C# 側だけを測る。一致は撮影で水面のずれを目で見るか、Godot 側で `ShaderMaterial` を使う小さな比較ハーネスを作って測る必要がある（第 7 章 R4。未実装・NOT RUN）。
- アニメーション（連続的な動き）。2 枚の差でしか測れず、滑らかさは測れない。

---

## 6. やらないこと

- エンジンの描画全体のシェーダ書き直し（方式 C）。ブロックのシェーダは書かない。シェーダは水だけ。
- 新しいアート素材ファイル（PNG、モデル、音など）。模様・水の泡・空はすべて手続き生成。素材はゲーム内容でライセンスが別（`LICENSE` の [GAME]）なので、そこへ寄せない。
- SSR、SDFGI、体積霧、SSAO（Compatibility の制約または 4.3 での未確認）。
- 動的な光源（松明）、頂点ライト、時刻による昼夜の変化。
- 水の物理（流れ、水位の伝播）、水中に入ったときの画面処理、水域の地形生成。
- 雲、天体（太陽・月の描画）、天気。
- ブロックの色（mod の `color`）の変更、既存 mod の見た目の再設計。`texture` は任意項目で、省略時は speckle。
- 形のあるブロック（階段・柵）の AO（初期段階）。
- FXAA（Compatibility 非対応）。

---

## 7. リスクと未決事項

### 7.1 判断（Ruling）

- Ruling: 方式 A（頂点に光を焼く + 標準ライト + 水だけシェーダ）を採る — Compatibility 固定の CI でも動く見込みが最も高く、テストの大半を Core に書ける — 外れた場合: 第 1 段階で Compatibility で空・霧・半透明が動かないと分かれば、方式 B へ切り替える。やり直す範囲は Godot 側の Environment と材質で、Core の AO・模様・水の計算は流用できる。
- Ruling: SSAO は使わず頂点 AO にする — Compatibility での 4.3 の可否が未確認で、頂点 AO は Core で測れる — 外れた場合: 画面空間 AO が使えると分かっても、追加の費用は小さい（任意の上乗せ）。頂点 AO を作った手間が無駄になる程度。
- Ruling: 水の深さと岸は頂点色に焼く（深度テクスチャを使わない） — Compatibility での深度テクスチャの可否が未確認で、Core でテストできる — 外れた場合: 泡の幅が頂点の粗さ（約 1 ブロック）に縛られる。細い泡が要るなら、深度テクスチャの方式を追加する。
- Ruling: ブロックの面の明暗は実ライトで出し、頂点色には AO だけを焼く — 二重にかかるのを避け、太陽の向きの調整が効く — 外れた場合: 方式 B へ退く（`FaceBrightness` を頂点に焼く。小さな変更）。
- Ruling: 模様は Core が作った 16x16 を atlas にして UV で貼る（ブロックのシェーダなし） — テストが書け、新しいシェーダが要らない — 外れた場合: `MeshData` に UV を足したことで `ChunkMesher` の出力が増える。メモリが問題になるなら UV を頂点色のアルファに圧縮する。
- Ruling: 影は段階 5 の任意項目とし、ゴール A〜C の条件にしない — Compatibility の影の品質・速度が NOT RUN — 外れた場合: 影を後から足す設計になるが、他の部分に影響しない。
- Ruling: 水は新しいブロック種 `base:water`（`liquid: true`）として足す — 既存の mod の仕組みに乗る — 外れた場合: `BlockDefinition` のコンストラクタに項目を足すので、`BlockJson` と呼び出し側のテストを直す手間が出る。
- Ruling: パレットはエンジン側（空・霧・光・水）だけを決め、ブロックの色は触らない — ブロックの色はゲーム内容（mod）で、`LICENSE` の分類を越えない — 外れた場合: 暖色の統一感が足りなければ、`base` mod の色を調整する別の作業にする。
- Ruling: 影（段階 5）: High は影を有効にする（Orthogonal、分割なし、最大距離 64） — 根拠: High の撮影（final/high/visual-shadow/01-shadow.png）で、影が柱の根元に付き、アクネが見えず、方向が太陽と合う。時間は Medium の約 1.87 倍（llvmpipe の測定、実機 GPU は NOT RUN） — 外れた場合: High の ShadowsEnabled を false にする。
- Ruling: Glow（段階 5）: High の Glow を切る — 根拠: Glow を入れると草が明るく飽和し、地平線の霧の帯が白く飛ぶ。GlowHdrThreshold と GlowIntensity の変更は効果がなかった — 外れた場合: GraphicsPresets の 1 行とテスト。Issue #21 に関係する地平線の見え方は別途扱う。
- Ruling: ColorGrading（Core の予測用の型）は作らない — 現在の使い道（台本の期待値、将来の LUT）がなく、LUT は本計画の対象外 — 実際の調整は VisualPalette の値を EnvironmentBuilder が Godot の Environment に渡す — 将来、色の期待値を予測したくなったら型を足す。
- Ruling: 後処理（段階 5）: AdjustmentContrast と AdjustmentSaturation は 1.00（初期案の 1.06 と 1.08 から変更） — 根拠: 彩度を上げると草が強い黄緑に寄り、暖かい方向（コテージコア）に合わない — 外れた場合: 2 定数と VisualPaletteTests の戻し。
- Ruling: 撮影の閾値（段階 5）: 下限は Medium の 3 回の実測の最小値に余白を取った値、上限は最大値に余白を足した値（台帳 task7/thresholds.md に表）。否定の対照は全部失敗する（確認済み） — 外れた場合: 緩めた値は 1 件（visual-sky-fog の青赤差 25.30）。

### 7.2 リスク

| ID | リスク | 対応 |
|---|---|---|
| R1 | 4.3 の Compatibility で、`ProceduralSkyMaterial`・霧・調整・半透明・頂点変位のどれかが期待どおりに動かない（すべて NOT RUN） | 段階 1 の最初に、最小のシーンで Xvfb 撮影し、使える機能を確認する。駄目なら退避策（単色背景 + 半球の頂点色、など）に切り替える |
| R2 | llvmpipe で MSAA・影・Glow が遅くて CI が時間切れになる | `--visual-check` のときだけ MSAA 0・影オフ・Glow オフにできるスイッチを用意し、画素のしきい値はその設定で較正する。ただし「出荷する設定」と「検査する設定」が違う点は残る |
| R3 | 頂点色の色空間（sRGB か線形か）で、現行の色が変わる | `VertexColorIsSrgb` の両方を撮って決める。mod の `color` の見た目が変わる場合は、変換を `MeshConverter` で行う |
| R4 | 水の波の式がシェーダと Core で食い違う | 定数は Core の `WaterParams` を uniform で渡す一本化。式の同一性は、小さな比較ハーネス（Godot 内でシェーダと同じ式を GDScript/C# で計算して比べる）を段階 4 で追加する案。未実装 |
| R5 | AO がチャンク境界で切れる（隣が未読込の間は空気扱い） | 隣のチャンクの読込・変更時に、境界に触れるチャンクを再メッシュする。既存の再メッシュ処理（接続ブロック）の流用可否は未確認 |
| R6 | 頂点数・メッシュ作成の増加（AO の周囲 3 ブロック参照、水メッシュ、UV） | `MaxRebuildPerFrame` が効く。段階 1 で 1 チャンクの再メッシュ時間を測る（NOT RUN）。GPU 側の費用は未計測 |
| R7 | AO の対角線の筋、atlas のにじみ、模様のモアレ | 半画素の内側寄せ、`NearestWithMipmaps`、対角線の選択で軽減。画像を人が読んで確認する |
| R8 | 水の半透明の並び順（チャンクをまたぐ重なり） | 水メッシュは不透明メッシュの後に描く。チャンク同士の水の並び順の乱れは起こりうる。まず 1 枚の水面で確認する |
| R9 | 参考資料の記述が要約止まり（本文を全部読んでいない） | 取り入れるのは「方向性」だけで、数値は自前の初期案。事実の主張は第 2 章の確認状況に限る |

### 7.3 未決事項（オーナーに聞く）

1. **Terabit の正しい名前と参照点。** 検索で見つからなかった（「Terabit」「Terrabit」両方）。作品名・開発元・URL、または「ここを真似たい」画像があれば追記する。
2. **Cube Life: Island Survival の水のどこを真似たいか。** 本設計は「半透明・深さ色・波」というオーナーの記述に従った。実際の見た目との照合は未実施。
3. 水域の地形（海・池）を、この見た目の作業に含めるか。本設計は台本で池を作る前提で、地形生成は範囲外。
4. 出荷時の MSAA・Glow・影の既定値（実機の性能が分からないので、設定項目にするか固定にするか）。
   - 既定（段階 5 の結論）: High は影なし（一時的に無効・#21 の地平線の帯のため。後で入れ直す）・Glow なし・MSAA 4（GraphicsPresets）。Medium は影なし・Glow なし・MSAA 2。`SANDBOX_GRAPHICS` で撮影の設定を選べる。CI の合否は Medium で測る。
5. 4.3 で SSAO が Compatibility で動くなら使うか（本設計は使わない）。

---

## 8. 段階的な実装の概要

各段階は 1 つの計画（`docs/superpowers/plans/`）に収まる大きさにする。実装は CLAUDE.md の規則どおり、サブエージェント駆動で行う。

### 段階 1: 空・霧・光（Environment）と、画素測定の土台

- 範囲: `VisualPalette`、`FogMath`、`FaceBrightness`、`ColorGrading`、`ImageMetrics`（Core、テスト付き）。`EnvironmentBuilder`、`SunBuilder`（Godot）。`Main._Ready` に `WorldEnvironment` を足し、太陽を新しい向き・色にする。
- 台本: `visual-sky-fog.json`。新しい期待値 `band_luminance_delta`、`band_blue_red_delta`、`image_mean_color`、`point_fog_distance`、`point_luminance_ratio`（A1）。
- 最初の作業は、Compatibility（Xvfb）で `ProceduralSkyMaterial`・霧・調整・MSAA・Glow・影が動くかの確認（R1）。結果を計画に残す。
- 完了条件: ゴール B1〜B3 と A1 の自動検査が通り、撮った画像を読んだ結果を記録する。

### 段階 2: 頂点 AO と対角線の選択

- 範囲: `AmbientOcclusion`（Core）、`ChunkMesher` への組み込み、境界の再メッシュ（R5）、既存テストの更新。
- 台本: `visual-ao-corner.json`（A2）。
- 完了条件: Core テストが通り、A2 の自動検査が通る。形のあるブロックは対象外。

### 段階 3: 模様と縁の暗さ（atlas）

- 範囲: `ProceduralTile`、`TextureAtlasLayout`、`MeshData.Uvs`、`AtlasTextureBuilder`、`BlockMaterialFactory`、`BlockJson` の `texture` 項目（任意）。`MeshConverter` に UV を追加。
- 台本: `region_variation`（A3）。
- 完了条件: パターンが決定的で、既定（speckle）で全ブロックに模様が出る。mod が `texture` を省略しても動く。

### 段階 4: 水

- 範囲: `liquid` ブロックの定義、`WaterWave`・`WaterParams`・`WaterShading`、`MeshData.Water` と `ChunkMesher` の水メッシュ、`MeshConverter` の 2 サーフェス、`water.gdshader`、`WaterMaterialFactory`、波の式の比較ハーネス（R4）。
- 台本: `visual-water.json`（C1〜C4）。`frame_diff_ratio`、`point_foam_brightness`、`time_override`。
- 完了条件: C1〜C4 の検査が通り、画像を人が読んで水の見た目を判断する。

### 段階 5: 仕上げ（影・Glow・調整の較正）

- 範囲: 影（Compatibility での品質と速度を見て有効化を判断）、Glow、コントラスト・彩度の較正、パレットの微調整、`--visual-check` 用の軽量設定（R2）、形のあるブロックの AO（任意）。
- 完了条件: 3 つのゴールの画像を人が読んで承認する。影を有効にするか、しないかの結論を残す。

---

## 付録: 実行した確認

- 実装コードの調査: `src/Core/Rendering/ChunkMesher.cs`、`MeshData.cs`、`src/Godot/ChunkNode.cs`、`MeshConverter.cs`、`Main.cs`、`scenes/Main.tscn`、`tools/visual-check/run.sh`、`src/Core/Verification/Scenario.cs`、`VisualCheckHarness.cs` を読んだ。
- 調べた資料: 第 2 章。要約ベースで、本文を全部読んだ資料は無い。
- Godot、`dotnet build`、`dotnet test`、`tools/visual-check/run.sh` は実行していない（**NOT RUN**）。第 4〜5 章の動作・数値・しきい値は、すべて設計上の初期案で、実測していない。
