# 面ごとの絵と草ブロック Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development. Steps use checkbox (`- [ ]`) syntax. 各タスクの「モデル」は CLAUDE.md §2 の階層（haiku / sonnet）。実装 → タスクレビューの順に回し、レビューを省かない。

**Goal:** 草ブロックを草に見せる。上面は草、側面は「上端 4〜6 画素が草で下端がギザギザの土」、底面は土。そのために、ブロック定義に面ごとの texture（上 / 側 / 下）を足し、メッシャーが面の向きで絵を選ぶ。絵は 32 画素（sandbox-art v1）で、Core のコードから決定的に生成してコミットする。

**Architecture:** `BlockDefinition` に任意の `Faces`（`BlockFaceTextures`）を足す（既存の単一 `Texture` は変えない。`Faces` で指定の無い面は `Texture`、それも無ければ既定の模様に戻る）。`BlockRegistry` は全面の `art:` 名を 1 つの名前表（atlas のセル順）へ集める。`ChunkMesher` は面の法線の y 成分で `Top / Bottom / Side` を決め、その面の texture を引く（Core のみ、Godot 型なし。UV と色の経路は既存の `TextureAtlasLayout.CellUvFor` と白 × AO のまま）。頂点の並びと数は変わらないので `MeshConverter` / `ChunkNode` / `AtlasTextureBuilder` / `ArtTileLoader` は変更しない（`Main.cs` が `registry.ArtTextureNames` を渡す経路がそのまま 3 枚の絵を運ぶ）。絵は `src/Core/Art/BaseBlockArt.cs`（Core）が生成し、`tools/ArtGen`（小さなコンソール）が `ArtFileStore` で `mods/base/textures/` に書く。

**Tech Stack:** C# (.NET 8)、xUnit、Godot 4.3 (.NET)、`tools/visual-check/run.sh`、`tools/ModCheck`

**Spec:** `docs/superpowers/specs/2026-12-15-block-look-references.md`（§3 提案 A）、`docs/superpowers/specs/2026-12-13-visual-design.md`（atlas、`TextureAtlasLayout`、`ProceduralTile`、`ArtCapacity` 11）、`docs/superpowers/specs/2026-12-14-art-editor-design.md`（`art:<name>`、`mods/base/textures/<name>.png`、16/32/64、sandbox-art v1）。

## Global Constraints

- `src/Core` は Godot を参照しない。識別子は英語、コメントは日本語。各タスクの終わりでコミットする（main への push はコントローラーが行う。サブエージェントは push しない）。
- テスト実行: `export DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH` のうえで `dotnet test tests/Core.Tests`。ビルドは `dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。**最初に基準の件数を 1 回測って台帳に書き**、各タスクは足した件数だけ増えることを確かめる。
- 「失敗を先に」: 各タスクで、実装の前にテストを書いて実行し、期待した理由で赤になることを確かめてから実装する。
- 既存の単一 `texture` のブロック（`base:stone`、`arttest:*` など）は、頂点・UV・色・インデックスが 1 つも変わらない。
- 新しい公開の型・名前（すべて Core）:
  - `public enum BlockFace { Top, Side, Bottom }`
  - `public sealed record BlockFaceTextures(string? Top, string? Side, string? Bottom)` と `string? For(BlockFace face)`
  - `BlockDefinition` の末尾に任意引数 `BlockFaceTextures? Faces = null`（既存の呼び出しを壊さない）。メソッド `string TextureFor(BlockFace face)`（`Faces?.For(face) ?? Texture ?? TextureAtlasLayout.DefaultPattern`）、`bool IsArtFor(BlockFace face)`、`IEnumerable<string> ArtNamesUsed()`（`art:` を除いた、全面の有効な絵の名前。重複なし、Top → Side → Bottom → `Texture` の順）。
  - `public static class BaseBlockArt`（`SandBox.Core.Art`）: `string[] Names = { "grass_top", "grass_side", "dirt" }`、`ArtCanvas Create(string name)`。
- ブロック JSON の新キー（任意）: `"textures": { "top": "...", "side": "...", "bottom": "..." }`。値は `texture` と同じ書式（模様名か `art:<name>`）。

## Rulings

- Ruling: `textures` は `texture` と並ぶ別キー（`top` / `side` / `bottom` の 3 つだけ）。指定の無い面は `texture`、それも無ければ既定の模様（`speckle`）へ戻る。`all` / `sides` などの別名は作らない — 面は 3 種で足り、別名は検証と文書を増やすだけ — 費用: 4 面を別々にしたい（前と後で違う絵）要望が出たら、キーを足す（`BlockJson` と `BlockFace` の拡張で済み、既存データは壊れない）。
- Ruling: `textures` の検証は `BlockJson` では「JSON の形」だけを見る（オブジェクトであること、キーが `top/side/bottom` のみ、空でないこと、値が文字列か null、`liquid: true` と同時でないこと）。未知の面名はエラー（`未知のキーです: <名前>` 形式、既存の `JsonKeys.TryFindUnknown` を使う）で定義ごと読み込みを拒否する。模様名と `art:` の中身（未知の模様、PNG が無い、升が満杯）は、既存の `texture` と同じく `ModLoader` が警告して、その面だけ既定へ戻す — 既存の規則（`texture` の不正は警告して null）を面ごとに適用するのが最も驚きが少ない — 費用: 面名の打ち間違いは定義ごと消える（警告は出る）。`texture` 側のように「警告して続行」にしたければ `BlockJson` を緩める 1 か所の変更。
- Ruling: 面ごとの絵が `ArtCapacity` を超えるときは、そのブロックの `Faces` を全部捨てる（`Texture` と色へ戻す）。一部の面だけ絵になる半端な見た目を作らない。PNG が無い面だけは、その面だけ戻す — 満杯は「どの面を捨てるか」に正解がなく、見つからない 1 枚は原因が 1 面だけだから — 費用: 満杯の mod では草が単色に戻る。警告で気づける。
- Ruling: `ArtCapacity` は 11 のまま延ばさない。草が 3 つ使い、残りは 8。`mods/base/textures/` にはユーザーがアートエディタで保存する絵も入る（`ArtNames.TextureDirectory`）ので、使える数は実際には 8 から減る — atlas を 256 → 512 にすると `TextureAtlasLayout` の `Columns/Rows/AtlasSize`、UV、`ArtCapacity_Is11` など 11 を固定した既存テスト（`TextureAtlasArtCellTests`、`TextureAtlasScaleTests`）、メモリ、ミップの作り直しに触れる。3 枚で足りる今は触らない — 費用: 面ごとの絵を持つブロックが 2〜3 種増えると 11 に届く。そのときは atlas を 512（8 × 8 升、容量 59）へ上げる別の計画にする。
- Ruling: 面の向きは法線の y 成分だけで決める（`dy > 0` が `Top`、`dy < 0` が `Bottom`、それ以外が `Side`）。向きによる回転や、4 側面の別々の絵はしない — 草の側面は 4 面とも同じ絵でよく、`Faces` の面は 3 種という上の Ruling と揃う — 費用: 側面の向き別の絵（例: 前面だけ顔のあるブロック）は別の設計になる。
- Ruling: 形のあるブロック（`Shape`）の箱の面も同じ規則で `TextureFor` を引く — `Faces` を書いたブロックが形ありで黙って無視される方が驚きが大きく、コードも 1 か所で済む — 費用: 箱の面に絵の全体が貼られる（切り出しではない）ので、細い箱では絵が潰れて見える。今の base の形ありブロックは `Faces` を使わないので影響は無い。
- Ruling: `color` は必須のまま残す。草の `color [60,170,60]` はそのまま — 絵の無い面（`Faces` を捨てたとき）、アイコンや他の UI の代表色、`art:` が読めなかったときの色として使われる — 費用: 無し。
- Ruling: 絵の生成器は Core（`BaseBlockArt`）に置き、`tools/ArtGen` は書き出すだけの薄い道具にする。コミットした PNG / JSON が生成器の出力と一致することをテストで確かめる — 手で描いた PNG を置くと再現できず、ずれても気づけない。Core に置けば `ProceduralTile.Hash`（決定的な整数ハッシュ）を使えて、テストできる — 費用: 絵を変えるときは生成器を直して `tools/ArtGen` を走らせ直す（手でエディタから直した絵は一致テストで落ちる。意図した変更なら生成器を更新する）。
- Ruling: 絵のファイルは `grass_top.art.json` / `grass_top.png`、`grass_side.art.json` / `grass_side.png`、`dirt.art.json` / `dirt.png`（それぞれ `mods/base/textures/`、32 × 32、sandbox-art v1、1 レイヤー、不透明）。ブロックの `textures` は `art:grass_top`、`art:grass_side`、`art:dirt` — `ArtFileStore.Save` が出す組（JSON と PNG）をそのまま使え、アートエディタでも開ける。`dirt` という絵の名前は作るが `base:dirt` ブロックは作らない（範囲外）— 費用: 後で土ブロックを足すとき、同じ絵を `texture` で使えばよく、升は増えない。
- Ruling: 絵のライセンスは [ENGINE]。`mods/base/` の行（`[ENGINE] mods/base/`）が最長一致で当たり、LICENSE の表の変更は要らない — 生成器は自作のコードの出力で、`mods/base` は「標準ブロック」としてエンジン側と決まっている。自作の生成物なのでゲーム固有の内容（[GAME]）には当たらない — 費用: 将来、base の見た目をゲーム固有の内容として分けたくなったら、表の行を足す（最長一致で優先される）。`tools/license-check/check.sh` が 0 で終わることを毎回確かめる。

## File Map

| ファイル | 役割 |
|---|---|
| `src/Core/Blocks/BlockFace.cs`（新） | `BlockFace`、`BlockFaceTextures` |
| `src/Core/Blocks/BlockDefinition.cs` | `Faces`、`TextureFor`、`IsArtFor`、`ArtNamesUsed` |
| `src/Core/Mods/BlockJson.cs` | `textures` の読込と形の検証 |
| `src/Core/Blocks/BlockRegistry.cs` | 全面の絵の名前を名前表へ。満杯は全か無か |
| `src/Core/Mods/ModLoader.cs` | 面ごとの絵・模様の解決と警告 |
| `src/Core/Rendering/ChunkMesher.cs` | 面の向きで texture と色を選ぶ |
| `src/Core/Art/BaseBlockArt.cs`（新） | 3 枚の絵の生成 |
| `tools/ArtGen/`（新） | 絵を `mods/base/textures/` へ書く道具 |
| `mods/base/textures/*`（新、6 ファイル） | 生成された絵 |
| `mods/base/blocks/grass.json` | `textures` を足す |
| `tests/visual/scenarios/visual-grass.json`、`visual-grass-bottom.json`（新） | 見た目の台本 |

---

### Task 1: ブロック定義と JSON の `textures`

**モデル:** haiku（型と規則がすべて上に書いてある。テストの値も指定済み）。レビューは haiku。

**Files:**
- Create: `src/Core/Blocks/BlockFace.cs`
- Modify: `src/Core/Blocks/BlockDefinition.cs`、`src/Core/Mods/BlockJson.cs`
- Test: `tests/Core.Tests/BlockFacesJsonTests.cs`（新）、`tests/Core.Tests/BlockDefinitionFacesTests.cs`（新）

**Interfaces:** Global Constraints の「新しい公開の型・名前」のうち `BlockFace`、`BlockFaceTextures`、`BlockDefinition.Faces/TextureFor/IsArtFor/ArtNamesUsed`。`BlockJson.Parse` の `Allowed` に `"textures"` を足す。

- [ ] **Step 1: 失敗するテストを書く（`BlockFacesJsonTests`、`BlockJson.Parse` は `internal` なので既存の `BlockTextureJsonTests` と同じ書き方。JSON は `{"id":"t:b","color":[1,2,3], ...}`）**
  - `Textures_AllThreeFaces_AreParsed`: `"textures":{"top":"art:a","side":"art:b","bottom":"grain"}` → `def.Faces` は `("art:a","art:b","grain")`、`def.Texture` は null。
  - `Textures_Omitted_FacesIsNull`: `textures` なし → `def.Faces` が null。
  - `Textures_PartialAndTexture_KeepBoth`: `"texture":"grain","textures":{"top":"art:a"}` → `Faces.Top=="art:a"`、`Faces.Side` と `Bottom` は null、`Texture=="grain"`。
  - `Textures_UnknownFaceName_Rejected`: `"textures":{"front":"art:a"}` → `Parse` が null、`error` が `未知のキーです: front` を含む。
  - `Textures_NotObject_Rejected`: `"textures":"art:a"` → null、`error` が `textures` を含む。
  - `Textures_EmptyObject_Rejected`: `"textures":{}` → null。
  - `Textures_ValueNotString_Rejected`: `"textures":{"top":5}` → null。
  - `Textures_NullValue_TreatedAsOmitted`: `"textures":{"top":null,"side":"art:b"}` → `Faces.Top` が null、`Faces.Side=="art:b"`。
  - `Textures_WithLiquid_Rejected`: `"liquid":true,"textures":{"top":"art:a"}` → null、`error` が `liquid` と `textures` を含む。
  - `Textures_AllValuesNull_Rejected`: `"textures":{"top":null}` → null（空と同じ。何も指定していない）。
- [ ] **Step 2: 失敗するテストを書く（`BlockDefinitionFacesTests`）**
  - `TextureFor_NoFaces_UsesTextureThenDefault`: `Texture:"grain"` → 3 面とも `"grain"`。`Texture:null` → 3 面とも `TextureAtlasLayout.DefaultPattern`。
  - `TextureFor_Faces_OverridesPerFace`: `Faces=("art:a",null,"art:c")`、`Texture:"grain"` → Top `"art:a"`、Side `"grain"`、Bottom `"art:c"`。
  - `IsArtFor_PerFace`: 上の定義で Top true、Side false、Bottom true。不正な名前 `"art:Bad"` は false。
  - `ArtNamesUsed_DistinctInOrder`: `Faces=("art:a","art:b","art:a")`、`Texture:"art:z"` → `["a","b","z"]`。無効な名前（`art:Bad`）と模様名は含まない。
  - `IsArtTexture_StillMeansSingleTexture`: `Faces` のみで `Texture:null` → `IsArtTexture` は false（既存の意味を変えない）。
- [ ] **Step 3: 実行して赤を確かめる**
  Run: `dotnet test tests/Core.Tests --filter "FullyQualifiedName~BlockFacesJsonTests|FullyQualifiedName~BlockDefinitionFacesTests"`
  Expected: コンパイルエラー（`Faces` などが無い）。これを赤とする。
- [ ] **Step 4: 実装する。** `BlockFace.cs` に enum と record（`For` は switch）。`BlockDefinition` の末尾に `BlockFaceTextures? Faces = null` と 3 メンバ。`BlockJson` は `texture` の読込の直後に `textures` を読む（オブジェクトでなければエラー、`JsonKeys.TryFindUnknown(el, {"top","side","bottom"}, ...)`、各値は文字列か null、全部 null か空ならエラー、`liquid` ならエラー）。`new BlockDefinition(..., movable, liquid, faces)` の引数順に注意（`Faces` は最後）。
- [ ] **Step 5: 緑を確かめる。** Step 3 と同じコマンド。Expected: 追加した全テストが成功。続けて `dotnet test tests/Core.Tests`（全体。基準 + 追加件数、失敗 0）。
- [ ] **Step 6: コミット。** `git add -A && git commit -m "ブロック定義に面ごとの texture（textures）を追加"`

---

### Task 2: 登録簿の名前表（全面の絵、全か無か）

**モデル:** haiku（規則は指定済み）。レビューは sonnet 不要、haiku。

**Files:**
- Modify: `src/Core/Blocks/BlockRegistry.cs`
- Test: `tests/Core.Tests/BlockRegistryFacesTests.cs`（新）

**Interfaces:** `BlockRegistry.Register` は `def.ArtNamesUsed()` の全名を名前表へ入れる（最初に登録された順、重複なし）。`ArtNameOf` は `ArtNamesUsed` を使う形に置き換える（`IsArtTexture` の挙動は変えない）。

- [ ] **Step 1: 失敗するテストを書く（既存の `BlockRegistryArtTests` と同じ書き方）**
  - `ArtTextureNames_FaceNames_ListedInFirstRegistrationOrder`: `Faces=("art:t","art:s","art:d")` を登録 → `["t","s","d"]`。続けて `Texture:"art:s"` のブロックを登録しても増えない。
  - `ArtTextureNames_FacesAndTexture_Combined`: `Texture:"art:z", Faces=("art:a",null,null)` → `["a","z"]`（Top → Side → Bottom → Texture の順）。
  - `Register_FacesExceedCapacity_ThrowsAndRegistersNothing`: 先に 10 個の別名を登録し、`Faces=("art:n1","art:n2","art:n3")`（新規 3 つ）のブロックを登録 → `InvalidOperationException`、`reg.Count` と `reg.ArtTextureNames`（10 個のまま）が変わらず、`TryIdOf` が false。
  - `Register_FacesExactlyFillCapacity_Succeeds`: 8 個登録済みに新規 3 つを足すと 11 個で成功（`ArtTextureNames.Count == 11`）。
  - `Register_FacesReusingExistingNames_DoesNotCountTwice`: 11 個満杯の状態で、既存名だけを使う `Faces` のブロックは成功する。
- [ ] **Step 2: 赤を確かめる。** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~BlockRegistryFacesTests"` — Expected: 失敗（面の名前が名前表に入らない）。
- [ ] **Step 3: 実装する。** 満杯の判定は「`ArtNamesUsed()` のうち名前表に無いものの数 + 現在の数 > `ArtCapacity`」なら、何も変えずに例外（メッセージは既存と同じ書式）。通れば未登録の名前を順に追加する。
- [ ] **Step 4: 緑を確かめる。** 上の絞り込み実行と、`dotnet test tests/Core.Tests`（全体、失敗 0）。既存の `BlockRegistryArtTests` が無修正で通ること。
- [ ] **Step 5: コミット。** `git commit -am "登録簿が面ごとの絵の名前を名前表へ入れる（満杯は全か無か）"`

---

### Task 3: ModLoader の面ごとの解決

**モデル:** sonnet（面ごとに戻す / 全部捨てる / 警告の文言という判断が入る）。レビューは haiku。

**Files:**
- Modify: `src/Core/Mods/ModLoader.cs`（`LoadBlocks` 内の `texture` 解決の直後。`FindArtTexture` は再利用）
- Test: `tests/Core.Tests/ModLoaderFacesTests.cs`（新。`ModLoaderArtTextureTests` の `Put` / `PutPng` / `Load` の書き方を写す）

**Interfaces:** `ModLoader.ArtTexturePaths` に面で使う絵の名前 → パスが入る（`texture` と同じ辞書）。警告の文言は `{file}: textures.{top|side|bottom} ...` で始める。

規則（Ruling のとおり）:
1. 各面の値について `texture` と同じ判定: `art:` で有効な名前なら PNG を `FindArtTexture` で探す。無ければ警告 `textures.<面> の絵が見つかりません（textures/<name>.png）: <値>` してその面だけ null。模様名で未知なら警告 `textures.<面> が未知のパターンです: <値>` してその面だけ null。`art:` で始まるが名前が無効（例 `art:Bad`）の場合は、`texture` と同じ扱い（`IsKnown` に当たらず「未知のパターン」の警告、その面は null）。
2. 残った面の新規の絵の名前（名前表に無いもの）の数が、空きを超えるなら、警告 `絵の升は最大 11 個です` を 1 回出して `Faces` を丸ごと null にする（`Texture` は別に判定済みのまま）。
3. 面がすべて null になったら `Faces` を null にする。
4. 解決できた絵の名前 → パスを `_artTexturePaths` へ入れるのは `Register` が成功した後（既存の `texture` と同じ順序）。

- [ ] **Step 1: 失敗するテストを書く**
  - `Faces_AllArtFound_RegisteredAndPathsRecorded`: `textures/ft.png`、`fs.png`、`fd.png`（16 × 16、`PutPng`）を置き `"textures":{"top":"art:ft","side":"art:fs","bottom":"art:fd"}` → 警告 0、`blocks.Get(id).Faces` が 3 つとも設定、`blocks.ArtTextureNames == ["ft","fs","fd"]`、`loader.ArtTexturePaths` に 3 つとも入る。
  - `Faces_MissingPng_OnlyThatFaceFallsBack`: `fs.png` だけ無い → 警告 1 件（`textures.side` を含む）、`Faces.Side` が null で `Top` と `Bottom` は残る、`ArtTextureNames == ["ft","fd"]`。
  - `Faces_UnknownPattern_OnlyThatFaceFallsBack`: `"bottom":"marble"` → 警告に `textures.bottom` と `marble`、`Faces.Bottom` が null。
  - `Faces_ExceedCapacity_DropsAllFaces`: 先に 10 個の `art:` を使うブロックを置き、新規 3 つの `textures` のブロック → 警告に `絵の升は最大 11 個です`、`Faces` が null、ブロックは登録される、`ArtTextureNames.Count == 10`。
  - `Faces_AllFacesFail_FacesIsNull`: 全面 PNG なし → 警告 3 件、`Faces` が null、ブロックは登録される。
  - `Faces_UnknownFaceKey_BlockRejectedWithWarning`: `"textures":{"front":"art:ft"}` → ブロックは登録されず、警告に `未知のキーです: front`。
  - `Faces_SinglePngReusedAcrossBlocks_CountedOnce`: 2 つのブロックが同じ `art:ft` を使う → `ArtTextureNames` に 1 回だけ。
- [ ] **Step 2: 赤を確かめる。** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~ModLoaderFacesTests"` — Expected: 失敗。
- [ ] **Step 3: 実装する。** 面の解決は小さな private メソッドに切り出す（`ResolveFaces(file, def, mods, out paths)`）。`texture` の既存コードは変えない。
- [ ] **Step 4: 緑を確かめる。** 上の絞り込みと `dotnet test tests/Core.Tests` 全体（失敗 0。特に `ModLoaderArtTextureTests`、`ModLoaderRealDataTests` が無修正で通る）。
- [ ] **Step 5: コミット。** `git commit -am "ModLoader が面ごとの絵と模様を解決し、不正な面は既定へ戻す"`

---

### Task 4: メッシャーが面の向きで絵を選ぶ

**モデル:** sonnet（頂点・UV・色・AO の経路を壊さないための判断が要る。形ありブロックの箱も含む）。レビューは sonnet（頂点に関わる変更で差分が大きくなりうるため。CLAUDE.md §2 の「注意が要る場合」）。

**Files:**
- Modify: `src/Core/Rendering/ChunkMesher.cs`
- Test: `tests/Core.Tests/ChunkMesherFacesTests.cs`（新。`ChunkMesherArtTests` の `Setup / Build / Quad / AssertInCell` を写す）

**Interfaces:** `ChunkMesher` の公開 API は変えない。内部: `private static BlockFace FaceOf(int dy)`。`Build` の面のループで `var texture = def.TextureFor(FaceOf(dy)); bool art = def.IsArtFor(FaceOf(dy));` を面ごとに求め、`texture` は UV に、`art` は色（白 or `def.Color`）に使う。`EmitBox` は `color`/`texture` の代わりに `BlockDefinition def` を受け、同じ規則を使う。ループの外の `var texture = def.Texture ?? DefaultPattern` は削除する（形ありの呼び出しも `def` を渡す）。

- [ ] **Step 1: 失敗するテストを書く（孤立した 1 ブロック = 24 頂点。面は法線 `Normals` で識別する: 上 `(0,1,0)`、下 `(0,-1,0)`、側面はそれ以外の 4 つ）**
  - `Faces_EachDirectionUsesItsOwnCell`: `Faces=("art:t","art:s","art:d")`（登録順で名前表は `[t,s,d]`）。上の 4 頂点の UV は `t` の升の範囲、下は `d`、側面 16 頂点は `s`（`AssertInCell`）。3 つの升が互いに異なること（`CellIndexFor` が 3 つとも違う）。
  - `Faces_ArtFaces_AreWhiteTimesAo`: 孤立ブロックなので全頂点の色が `(255,255,255)`。
  - `Faces_MixedArtAndPattern_ColorPerFace`: `Faces=("art:t",null,null)`、`Texture:null`、`Color=(200,100,50)` → 上の 4 頂点は白、側面と下の 20 頂点は `(200,100,50)`（AO なしの孤立ブロック）。側面と下の UV は `speckle` の升。
  - `Faces_MissingFaceFallsBackToTexture`: `Faces=("art:t",null,null)`、`Texture:"grain"` → 側面と下は `grain` の升。
  - `Faces_OnlyTopVisible_StackedBlocks`: 同じ草を 2 段に積むと、下のブロックの上面と上のブロックの下面は出ない（既存のカリング）。上のブロックの上面だけが `t`、4 側面が `s`、下のブロックの下面だけが `d`。頂点数は 2 × 24 − 2 × 4 = 40。
  - `SingleTexture_Unchanged`: `Texture:"art:a"`（`Faces` なし）の孤立ブロックと、`Texture:"grain"` の孤立ブロックで、24 頂点すべてが同じ升（それぞれ `a`、`grain`）。さらに、`Faces` なしの定義と「`Faces` が 3 面とも同じ `art:a`」の定義が、`Vertices`・`Normals`・`Uvs`・`Colors`・`Indices` の全部で等しい（`SequenceEqual`）。
  - `SingleTexture_AoStillApplied`: 既存の `ChunkMesherArtTests` / `ChunkMesherAoTests` が無修正で通る（実行して確かめる。新規のテストは足さない）。
  - `Faces_ShapedBlock_BoxFacesUseDirection`: 形ありのブロック（`ChunkMesherShapeTests` が使う形の定義を写し、`Faces` を足す）で、箱の上面が `t`、下面が `d`、側面が `s`。
  - `Faces_LiquidIgnored`: `Liquid` のブロックは `Faces` を持たない（`BlockJson` が拒否するため）。テストは書かない。この行は既存の `ChunkMesherWaterTests` が通ることの確認だけ。
- [ ] **Step 2: 赤を確かめる。** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~ChunkMesherFacesTests"` — Expected: `Faces_EachDirectionUsesItsOwnCell` などが失敗（全面が同じ升になる）。`SingleTexture_Unchanged` の前半は今も緑。
- [ ] **Step 3: 実装する。** 上の Interfaces のとおり。`Covers` / `VertexLevel` / AO / インデックスの並びは触らない。
- [ ] **Step 4: 緑を確かめる。** 上の絞り込みと `dotnet test tests/Core.Tests` 全体（失敗 0）。`dotnet build SandBoxGame.csproj`（警告 0・エラー 0。`MeshConverter` / `ChunkNode` が無修正でビルドできること）。
- [ ] **Step 5: コミット。** `git commit -am "メッシャーが面の向き（上・側・下）で絵と色を選ぶ"`

---

### Task 5: 絵の生成器（Core）

**モデル:** sonnet（絵の設計。パレット、葉先の凹凸、粒の置き方の判断が入る。下の規則はテストで縛るが、見た目の良し悪しは Task 9 で画像を見て決める）。レビューは haiku。

**Files:**
- Create: `src/Core/Art/BaseBlockArt.cs`
- Test: `tests/Core.Tests/Art/BaseBlockArtTests.cs`（新）

**Interfaces:** `BaseBlockArt.Names`、`ArtCanvas Create(string name)`（未知の名前は `ArgumentException`）。キャンバスは 32 × 32（`ArtCanvas.DefaultSize`）、レイヤー 1 枚、全画素不透明。乱数は使わず `ProceduralTile.Hash(seed, x, y)` だけ（`seed` は名前ごとの定数）。色は `ArtColor`。

設計の規則（`2026-12-15-block-look-references.md` §3 A）:
- 草のパレット（4 色 + 根元）: 明 `#8FD14F`、中 `#6BBF45`、中暗 `#4FA23A`、暗 `#3B8330`、根元の帯 `#2F6B28`。土のパレット（4 色）: `#8B5A2B`、`#7A4C22`、`#6B4220`、`#9A6A38`。
- `grass_top`: 地は中の緑。2 × 2 の房（`Hash(seed, x/2, y/2)` で明 / 中 / 中暗 / 暗 を選ぶ。中が約半分）で葉の房を作る。全画素が緑優勢（G が R と B の両方より大きい）。
- `grass_side`: 列 x ごとの草の深さ `d(x) = 4 + Hash(seed, x, 0) % 3`（4〜6）。行 `y < d(x)` は草（`grass_top` と同じ規則の 4 色）、行 `y == d(x) - 1` は根元の帯（暗い緑）で葉先のギザギザを作る。行 `y >= d(x)` は土のパレット（粒は 1 × 1 で選ぶ）。
- `dirt`: 土のパレットだけ（1 × 1 の粒。緑の画素なし）。

- [ ] **Step 1: 失敗するテストを書く（`CompositeRgba()` を読む。32 × 32 × 4 バイト）**
  - `Create_AllNames_Are32x32Opaque`: 3 名とも `Size==32`、`LayerCount==1`、全画素の A が 255。
  - `Create_UnknownName_Throws`: `Create("marble")` が `ArgumentException`。
  - `Create_IsDeterministic`: 同じ名前を 2 回作ると `CompositeRgba()` が `SequenceEqual`。`ArtProjectJson.Save` の文字列も等しい。
  - `Create_NamesProduceDifferentImages`: 3 枚の `CompositeRgba()` が互いに異なる。
  - `GrassTop_EveryPixelGreenDominant`: 全画素で `G > R` かつ `G > B`。使われる色が 4 色以上、すべて上のパレットのどれか。
  - `GrassSide_TopBandIsGrass_BottomIsDirt`: 各列で、行 0〜3 は緑優勢。行 6 以降は `R > G > B`（土）。行 31 も土。
  - `GrassSide_EdgeDepthVariesWithinFourToSix`: 各列の「最初の土の行」`d(x)` が 4〜6 の範囲にあり、32 列で 3 通りすべてが現れる（ギザギザ）。
  - `GrassSide_RootBandIsDarkestGreen`: 各列の行 `d(x) - 1` の色が根元の帯 `#2F6B28`。
  - `Dirt_NoGreenDominantPixel_AndFourColors`: 全画素で `R > G > B`（`G > R` の画素なし）。色が 4 色すべて現れる。
  - `GrassSide_DirtPartMatchesDirtPalette`: 土の行の色はすべて土のパレットのどれか。
- [ ] **Step 2: 赤を確かめる。** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~BaseBlockArtTests"` — Expected: コンパイルエラー。
- [ ] **Step 3: 実装する。** 画素は `ArtCanvas.Paint(x, y, color)`（レイヤーへの書き込み。`Paint` が履歴に積む場合は書き終えた後に履歴を持たない状態でよい。`ArtCanvas` に履歴を空にする API があれば使う。無ければそのまま）。
- [ ] **Step 4: 緑を確かめる。** 上の絞り込みと `dotnet test tests/Core.Tests` 全体（失敗 0）。
- [ ] **Step 5: コミット。** `git commit -am "草の上面・側面・土の絵の生成器を追加"`

---

### Task 6: `tools/ArtGen` と生成した絵のコミット

**モデル:** haiku（`ArtFileStore.Save` を呼ぶだけの薄い道具。コマンドと検証が指定済み）。レビューは haiku。

**Files:**
- Create: `tools/ArtGen/ArtGen.csproj`（`tools/ModCheck/ModCheck.csproj` と同じ形。net8.0、Exe、Core への ProjectReference）、`tools/ArtGen/Program.cs`
- Create（生成物）: `mods/base/textures/grass_top.png`、`grass_top.art.json`、`grass_side.png`、`grass_side.art.json`、`dirt.png`、`dirt.art.json`
- Test: `tests/Core.Tests/BaseBlockArtFilesTests.cs`（新）

**Interfaces:** `dotnet run --project tools/ArtGen -- <リポジトリのルート>`。ルートの `mods/base/textures/` へ、`BaseBlockArt.Names` の各名前を `new ArtFileStore(root).Save(name, BaseBlockArt.Create(name))` で書く。1 つでも `Ok == false` なら終了コード 1 と理由を標準エラーへ。引数なしは使い方を出して終了コード 2。`SandBoxGame.csproj` の `Compile Remove="tools/**"` が効くので Godot 側のビルドには入らない（確かめる）。

- [ ] **Step 1: 失敗するテストを書く（`BaseBlockArtFilesTests`。リポジトリ直下は `ModLoaderRealDataTests` と同じ方法で探す）**
  - `CommittedPngs_MatchGenerator`: 3 名それぞれ、`mods/base/textures/<name>.png` のバイト列が `PngEncoder.Encode(BaseBlockArt.Create(name))` と等しい。
  - `CommittedJsons_MatchGenerator`: `<name>.art.json` の文字列が `ArtProjectJson.Save(BaseBlockArt.Create(name))` と等しい。
  - `CommittedJsons_LoadBackAsSandboxArtV1_32x32`: `ArtFileStore(root).TryLoad(name, ...)` が true、`Size == 32`。JSON の `format` が `sandbox-art`、`version` が 1、`width` と `height` が 32（`ArtProjectJson` のキー名）。
  - `ArtGen_WritesIdenticalFilesToTempRoot`: 一時フォルダを引数に `ArtGen` の `Main` 相当（`Program` が公開する `Run(string root)`）を呼ぶと、同じ 6 ファイルが同じバイトで出る。
- [ ] **Step 2: 赤を確かめる。** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~BaseBlockArtFilesTests"` — Expected: 失敗（ファイルが無い、`ArtGen` が無い）。`Core.Tests.csproj` に `tools/ArtGen` の ProjectReference を足す（`tools/ModCheck` と同様）。
- [ ] **Step 3: 実装して生成する。** `export DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH; dotnet run --project tools/ArtGen -- "$(pwd)"` を実行し、`git status` で 6 ファイルが増えたことを確かめる。2 回走らせて `git status` と `git diff` が変わらない（決定的）ことを確かめる。
- [ ] **Step 4: 緑を確かめる。** 上の絞り込みと `dotnet test tests/Core.Tests` 全体（失敗 0）。`dotnet build SandBoxGame.csproj`（警告 0・エラー 0）。`bash tools/license-check/check.sh` が終了コード 0（`mods/base/` と `tools/` が [ENGINE]）。
- [ ] **Step 5: コミット。** `git add -A && git commit -m "tools/ArtGen と草・土の絵（32 画素）を追加"`

---

### Task 7: 草ブロックへ `textures` を足す

**モデル:** haiku（1 ファイルとテスト。値はすべて指定済み）。レビューは haiku。

**Files:**
- Modify: `mods/base/blocks/grass.json`
- Test: `tests/Core.Tests/ModLoaderRealDataTests.cs`（テストを足す。既存は変えない）

`grass.json` の中身: `{ "id": "base:grass", "opaque": true, "color": [60, 170, 60], "textures": { "top": "art:grass_top", "side": "art:grass_side", "bottom": "art:dirt" } }`

- [ ] **Step 1: 失敗するテストを書く（`ModLoaderRealDataTests` の `Load()` を使う）**
  - `RealMods_GrassHasPerFaceArt`: `report.Warnings` が空。`blocks.Get(grassId).Faces` が `("art:grass_top","art:grass_side","art:dirt")`、`Texture` が null、`Color` が `(60,170,60)`。
  - `RealMods_GrassArtNamesAreRegisteredInOrder`: `blocks.ArtTextureNames` が `["grass_top","grass_side","dirt"]`（base の他のブロックは絵を使わないので、この 3 つだけ。他の絵を使うブロックが増えたら、先頭 3 つを見る形へ直す）。
  - `RealMods_GrassArtPathsPointToCommittedPngs`: `loader.ArtTexturePaths` の 3 つのパスのファイルが存在する（`Load()` が loader を返さないなら、`ModLoader` を直接組み立てる小さなヘルパーを足す）。
  - `RealMods_ArtUsesLeaveRoomForEditor`: `ArtTextureNames.Count <= TextureAtlasLayout.ArtCapacity - 8`（3 以下。アートエディタ用の空きを守る）。
- [ ] **Step 2: 赤を確かめる。** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~ModLoaderRealDataTests"` — Expected: 新しい 3 件が失敗。
- [ ] **Step 3: `grass.json` を書き換える。**
- [ ] **Step 4: 緑を確かめる。** 上の絞り込み、`dotnet test tests/Core.Tests` 全体（失敗 0）。`dotnet run --project tools/ModCheck -- mods` が終了コード 0（引数は `ModCheckTests` と `tools/ModCheck/Program.cs` の使い方に合わせる）。`bash tools/license-check/check.sh` が 0。
- [ ] **Step 5: コミット。** `git commit -am "草ブロックに上・側・下の絵を指定"`

---

### Task 8: 見た目の台本（visual-check）

**モデル:** haiku（台本の書式は既存の `visual-art-texture.json` / `visual-water.json` を写す）。レビューは haiku。撮影した画像の判断は **コントローラー自身**が行う（Task 9）。

**Files:**
- Create: `tests/visual/scenarios/visual-grass.json`、`tests/visual/scenarios/visual-grass-bottom.json`

内容:
- `visual-grass.json`: 草を 3 × 2 に並べ（y を 1 段ずらして側面が見える段差を作る）、斜め上から（`pitch_degrees` 約 -30）上面と手前の側面が同時に映るカメラにする。撮影は 2 枚: `01-grass-overview`（全体）、`02-grass-close`（プレイヤーを寄せ、側面の草の縁と上面の房が大きく映る）。期待値: `block_at`（草が置けている）、上面の `region_variation`（`min_stddev` はまず 1.0 から。実測して決める）、側面の `region_variation`（同）、可能なら `point_color_distance`（上面の点と側面の下の土の点の色が離れていること。書式は `ScenarioJson` の `point_color_distance` を読んで合わせ、`min` は実測の半分程度）。
- `visual-grass-bottom.json`: 空中に草を置き（地面から数ブロック上）、プレイヤーを真下から見上げる向き（`pitch_degrees` 約 +50、`setup.pitch_degrees` は -89〜89）にして底面を映す。撮影 `01-grass-bottom`。期待値: `block_at`、底面の `region_variation`。

- [ ] **Step 1: 台本を書く。** `ScenarioJson` の検証に通ること（`dotnet test tests/Core.Tests --filter "FullyQualifiedName~ScenarioJson"` は既存の台本を読むので、新しい台本の書式チェックは次のステップの実行で行う）。
- [ ] **Step 2: 実行する。** `export DOTNET_ROOT=/opt/dotnet PATH=/opt/dotnet:$PATH; bash tools/visual-check/run.sh tests/visual/scenarios/visual-grass.json /tmp/claude-0/s/809550902584/scratchpad/vg1`、同じく `visual-grass-bottom.json` を `.../vg2` へ。Expected: 終了コード 0。実際に出た終了コードと各期待値の結果を台帳へ書く。画像は `git add` しない（出力先は repo の外）。
- [ ] **Step 3: 既存の台本の回帰を実行する。** `visual-texture.json`、`visual-art-texture.json`、`visual-ao-corner.json`、`visual-water.json` を同じ方法で実行し、終了コードを台帳へ（0 でなければ報告して止まる）。
- [ ] **Step 4: コミット。** `git add tests/visual/scenarios && git commit -m "草の見た目の台本（上面・側面・底面）を追加"`

---

### Task 9: 見た目の判断と最終確認（コントローラー）

**モデル:** コントローラー自身（サブエージェントに任せない。CLAUDE.md §8）。絵の手直しが必要なら Task 5 の修正ラウンド（sonnet → 必要なら opus。ただし枠の上限に注意）へ戻す。

- [ ] **Step 1: Task 8 が保存した画像を開いて見る。** 見る点: (a) 上面が草の房に見えるか、(b) 側面の上端に草の縁とギザギザの葉先、その下に土があるか、(c) 底面が土か、(d) 距離を取った `01-grass-overview` で草原として単調すぎないか（タイルの繰り返しが目立たないか）、(e) AO・霧・明暗で絵が潰れていないか。見た内容を、どの画像のどこがどうだったかで台帳へ書く（見ていない項目は「未実施（NOT RUN）」）。
- [ ] **Step 2: 通常のゲーム画面（地形の草）を撮る。** 既存の台本（例: `visual-light.json`）を実行し、保存画像で、地形の草が単色でなく絵になっていることを開いて確かめる。
- [ ] **Step 3: 絵が不満なら**、Task 5 の規則（パレットと房の大きさ）を直す修正ラウンドを回す。直したら `tools/ArtGen` を再実行して Task 6 のテストが通ることを確かめ、撮り直す。
- [ ] **Step 4: 最終確認。** 実行して結果を書く: `dotnet test tests/Core.Tests`（件数と失敗 0）、`dotnet build SandBoxGame.csproj`（警告 0・エラー 0）、`bash tools/license-check/check.sh`（0）、`dotnet run --project tools/ModCheck -- mods`（0）。
- [ ] **Step 5: 台帳と報告。** Rulings を最終メッセージにまとめる。ユーザーに見せるのは、完成した草の `01-grass-overview` と `02-grass-close` の画像だけ。動き（アニメーション）は無いので動画は不要。エンジン上の確認でヘッドレスの Godot では確かめていないもの（ある場合）は「未実施（NOT RUN）」と書く。

## 未決定として残るもの（リポジトリから決められなかった）

- 4 側面を別の絵にする要望、`all` / `sides` のような別名は設計していない（上の Ruling）。
- 絵の最終的な見た目（パレットの色、房の大きさ）は、画像を見るまで決められない（Task 9 で判断）。
- 手持ちのアイテム、ホットバー、ブロックのアイコンが `color` だけで描かれているかどうかは未調査。絵を使う草のアイコンが単色のままでよいかは、この計画の範囲外とした（`base:grass` に対応するアイテムは現在ない）。
