# ブロックの見た目の参考資料と草ブロックの案

日付: 2026-12-15 / 状態: 参考メモ + 提案（オーナーが変えてよい）

オーナーの依頼: 「色んなゲームの見た目を参考にしながらブロックの見た目作りな？」。この文書はコードを変えない。
確認の水準: 出典は Web 検索の結果（検索結果の要約）で確認した。ページ本体を開いて読めたものはない（取得が 402 / 404 で失敗した）。したがって下の「確認」は「検索結果に載っていた」であり、公式仕様の確認ではない。見た目の評価は画像を見ていないので NOT RUN。

## 1. 出典

| 出典 | 内容 | 状態 |
|---|---|---|
| https://huggingface.co/datasets/James-A/Minecraft-16x-Dataset | Minecraft 風ブロックのテクスチャを 16x16 として列挙したデータセット | 検索結果で確認（非公式） |
| https://itch.io/post/5209160 | Minecraft 風のブロックは 16x16 の絵を拡大表示する、というコミュニティの回答 | 検索結果で確認（非公式の投稿） |
| https://minecraft-archive.fandom.com/wiki/Grass_Block | 草ブロック: 上面は生態系で色付け、下は土、側面は上端に草の縁のある土。初期は全面に上面の絵を使っていた | 検索結果で確認（ページ未取得）。1 画素単位の寸法は未確認 |
| https://www.curseforge.com/minecraft/texture-packs/fast-better-grass | 側面を土でなく上面の草の絵にする資源パック | 検索結果で確認（非公式） |
| https://nevesb.github.io/hytale-modding-docs/reference/models-and-visuals/block-textures | Hytale の通常ブロックは 1 面 32 画素（2 倍版は 64）とするコミュニティ資料 | 検索結果で確認。資料自身が正確さに注記あり。公式仕様は未確認 |
| https://www.hytale.com/news/2019/2/exploring-hytale-s-block-tech | Hytale の美術の方針: 低解像度のドット絵と手描き 3D の中間、PBR を使わない | 検索結果で確認（ページ未取得） |
| https://opengameart.org/content/chapter-8-a-world-of-tiles | 草は葉を 1 本ずつ描かず房で描く、コントラストを抑える、変種を複数作る | 検索結果で確認（要約） |
| https://opengameart.org/node/5496 | 草を 4 色（ハイライト、影、中間 2 色）で描いた例 | 検索結果で確認（要約） |
| https://itch.io/t/1865993/pixel-tutorial-dirtgrass-side-view | 草と土の側面の描き方のチュートリアル | 題名のみ確認。内容は未確認 |
| https://80.lv/articles/teardown-creator-is-working-on-a-new-voxel-engine | Teardown の作者の新エンジンの記事 | 題名のみ。ボクセル寸法は未確認 |
| https://lab.rosebud.ai/blog/20-ways-make-voxel-world-unique | Teardown のボクセルは約 10cm とする | 広告記事のため未確認として扱う |

未確認のまま残した項目（出典が取れていない）:
- Cube Life: Island Survival の水・ブロックの見た目。検索では水の描き方を述べた資料が出なかった。Steam ページ（https://store.steampowered.com/app/760800）は大きな画素の塊でできた見た目と PC 版のシェーダー強化を述べるが、水の描写は未確認。
- Terraria / Starbound の草。検索に該当資料が出なかった。
- Cube World のボクセル寸法。出なかった。
- Cottage Core / 癒やし系ボクセルの具体資料。一般論（簡素さと遊び心）以外は出なかった。

## 2. 読み取れること

- 解像度: Minecraft は 16、Hytale は 32 が一般に挙げられる（どちらも非公式の資料）。16 より上の例があり、細かい描き込みを狙うなら 32 が現実的な基準。
- 草が草に見る要素（出典の一般論と Minecraft の構成から。1 つずつ画像では確かめていない）: 上端の葉の凹凸（輪郭）、色相のばらつき（黄緑から青緑）、根元の暗い帯、上面と側面の色の差、側面に土を見せるか。
- 草ブロックは「上面は草、側面は上端だけ草の縁をもつ土、底は土」が基本構成。側面を全部草にする案もある（資源パック）。

## 3. 提案: 草ブロックの描き方（オーナーが変えてよい）

提案 A（推奨）: 3 種類の面を使う。
- 上面 `grass_top`: 明るい黄緑を地に、葉の房を 3〜4 色で。一辺は 32。
- 側面 `grass_side`: 下は土の粒、上端 4〜6 画素に草の縁。縁の下端はギザギザにして葉先を見せ、根元は暗い緑。一辺は 32。
- 底面 `dirt`。
必要なもの: 現在 1 ブロック = 1 つの `texture` なので、面ごとの `texture`（上 / 側 / 下）が要る。これはブロック定義の拡張で、別の設計が必要（未設計）。絵の升は 3 つ（ArtCapacity 11 のうち）使う。
> 注記（#259）: 面別の `textures`（top / side / bottom）は実装済み（`src/Core/Mods/BlockJson.cs`）。3 面のうち書いた面だけ絵になり、書かなかった面は `texture`、それも無ければ既定の模様になる。`liquid` とは併用できない。書式は `docs/modding.md` §3.3。

提案 B（最小の変更）: 全面に 1 つの絵（上面の草）。面ごとの `texture` が不要で、今の仕組みでそのまま使える。草の縁の見分けがつかなくなる代わりに、実装の手間は無い。

どちらも 32 を既定とし、細かい葉先を描きたいなら 64 を選ぶ。16 では縁の凹凸が 1〜2 画素になり、草と判別しにくくなる見込み（未検証）。
