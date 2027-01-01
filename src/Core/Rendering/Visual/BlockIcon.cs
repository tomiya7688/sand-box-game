using System;
using System.Collections.Generic;

namespace SandBox.Core;

/// <summary>
/// アイテムバーの枠に出すブロックの絵（Godot 非依存）。atlas の 1 セルを取り出し、メッシュと同じ色の掛け方で色を付ける（#263）。
/// 模様は頂点色（Color）×乗数（Gain 付き）、絵は頂点色が白なので絵の色のまま。
/// </summary>
public static class BlockIcon
{
    /// <summary>絵の辺（画素）。atlas の 1 セルと同じ大きさ。</summary>
    public const int Size = TextureAtlasLayout.TileSize;

    /// <summary>枠に出す面。側面を出す（斜めの見た目の無い枠で、一番ブロックらしく見える面）。</summary>
    public static string TextureOf(BlockDefinition def) => def.TextureFor(BlockFace.Side);

    /// <summary>
    /// atlas（<see cref="TextureAtlasLayout.BuildRgba"/> の結果。Gain を掛ける前）から、def の絵の RGBA（Size × Size × 4）を作る。
    /// atlasRgba の長さが AtlasSize × AtlasSize × 4 でなければ ArgumentException。
    /// </summary>
    public static byte[] Rgba(byte[] atlasRgba, BlockDefinition def, IReadOnlyList<string> artNames)
    {
        int atlasBytes = TextureAtlasLayout.AtlasSize * TextureAtlasLayout.AtlasSize * 4;
        if (atlasRgba is null || atlasRgba.Length != atlasBytes)
            throw new ArgumentException($"atlas の RGBA は {atlasBytes} バイトです", nameof(atlasRgba));

        string texture = TextureOf(def);
        int cell = TextureAtlasLayout.CellIndexFor(texture, artNames);
        int col = cell % TextureAtlasLayout.Columns;
        int row = cell / TextureAtlasLayout.Columns;
        bool art = TextureAtlasLayout.IsArt(texture);

        var icon = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
        {
            int src = ((row * Size + y) * TextureAtlasLayout.AtlasSize + col * Size) * 4;
            for (int x = 0; x < Size; x++)
            {
                int s = src + x * 4;
                int d = (y * Size + x) * 4;
                if (art)
                {
                    icon[d] = atlasRgba[s]; icon[d + 1] = atlasRgba[s + 1]; icon[d + 2] = atlasRgba[s + 2]; icon[d + 3] = atlasRgba[s + 3];
                    continue;
                }
                // 模様は 1 画素 1 バイトの乗数（R に入る）。m = b / 255 × Gain、色 = 頂点色 × m
                double m = ProceduralTile.Decode(atlasRgba[s]);
                icon[d] = Clamp(def.Color.R * m);
                icon[d + 1] = Clamp(def.Color.G * m);
                icon[d + 2] = Clamp(def.Color.B * m);
                icon[d + 3] = 255;
            }
        }
        return icon;
    }

    private static byte Clamp(double v) => (byte)Math.Round(Math.Clamp(v, 0.0, 255.0), MidpointRounding.AwayFromZero);
}
