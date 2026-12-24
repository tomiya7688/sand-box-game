namespace SandBox.Core.Art;

// base ブロック（草・土）の 32 画素の絵を決定的に生成する。
// 乱数は使わず ProceduralTile.Hash だけを使うので、同じ名前は何度作っても同じ絵になる。
// 出典の設計: docs/superpowers/specs/2026-12-15-block-look-references.md §3 A。
public static class BaseBlockArt
{
    // 作れる絵の名前（mods/base/textures/<name>.png / .art.json と同じ）。
    public static readonly string[] Names = { "grass_top", "grass_side", "dirt" };

    // 名前ごとのハッシュの種。
    private const int TopSeed = 101;
    private const int SideSeed = 202;
    private const int SideDepthSeed = 303;
    private const int DirtSeed = 404;

    // 草の葉先から根元までの深さの範囲（4〜6 行）。
    private const int MinGrassDepth = 4;
    private const int GrassDepthVariants = 3;

    // 草のパレット（明、中、中暗、暗）と根元の帯。
    private static readonly ArtColor GrassLight = new(0x70, 0xA3, 0x3E);
    private static readonly ArtColor GrassMid = new(0x53, 0x95, 0x36);
    private static readonly ArtColor GrassMidDark = new(0x3E, 0x7E, 0x2D);
    private static readonly ArtColor GrassDark = new(0x2E, 0x66, 0x25);
    private static readonly ArtColor GrassRoot = new(0x25, 0x53, 0x1F);

    // 上面の草の明るさ。上面の各成分にこの係数を掛けて四捨五入する（側面と根元は変えない）。
    private const double GrassTopScale = 0.90;

    // 土のパレット（4 色）。
    private static readonly ArtColor[] DirtPalette =
    {
        new(0x8B, 0x5A, 0x2B),
        new(0x7A, 0x4C, 0x22),
        new(0x6B, 0x42, 0x20),
        new(0x9A, 0x6A, 0x38),
    };

    // 名前から絵を作る。未知の名前は ArgumentException。
    public static ArtCanvas Create(string name)
    {
        ArtCanvas canvas = new(ArtCanvas.DefaultSize);
        switch (name)
        {
            case "grass_top":
                for (int y = 0; y < canvas.Size; y++)
                {
                    for (int x = 0; x < canvas.Size; x++)
                    {
                        canvas.Paint(x, y, GrassTopTuft(TopSeed, x, y));
                    }
                }

                break;
            case "grass_side":
                for (int x = 0; x < canvas.Size; x++)
                {
                    // 深さは 2 列（x/2 のセル）ごとに決める。隣の 2 列が同じ深さになり、縁が塊に見える。
                    int depth = MinGrassDepth + (int)(ProceduralTile.Hash(SideDepthSeed, x / 2, 0) % GrassDepthVariants);
                    for (int y = 0; y < canvas.Size; y++)
                    {
                        ArtColor color = y < depth - 1 ? GrassTuft(SideSeed, x, y)
                            : y == depth - 1 ? GrassRoot
                            : DirtGrain(SideSeed, x, y);
                        canvas.Paint(x, y, color);
                    }
                }

                break;
            case "dirt":
                for (int y = 0; y < canvas.Size; y++)
                {
                    for (int x = 0; x < canvas.Size; x++)
                    {
                        canvas.Paint(x, y, DirtGrain(DirtSeed, x, y));
                    }
                }

                break;
            default:
                throw new ArgumentException($"未知の絵の名前です: {name}", nameof(name));
        }

        return canvas;
    }

    // 2 x 2 の房ごとに草の 4 色から選ぶ（中が半分、中暗が 2/8、明と暗が 1/8 ずつ）。
    private static ArtColor GrassTuft(int seed, int x, int y)
    {
        uint pick = (ProceduralTile.Hash(seed, x / 2, y / 2) >> 8) % 8;
        return pick switch
        {
            < 4 => GrassMid,
            < 6 => GrassMidDark,
            6 => GrassLight,
            _ => GrassDark,
        };
    }

    // 上面の草の房。GrassTuft の色を GrassTopScale 倍する（側面の GrassTuft は変えない）。
    private static ArtColor GrassTopTuft(int seed, int x, int y)
    {
        ArtColor c = GrassTuft(seed, x, y);
        return new ArtColor(ScaleChannel(c.R), ScaleChannel(c.G), ScaleChannel(c.B));
    }

    // 1 成分を GrassTopScale 倍して四捨五入する。
    private static byte ScaleChannel(byte value)
    {
        return (byte)Math.Round(value * GrassTopScale, MidpointRounding.AwayFromZero);
    }

    // 1 x 1 の粒ごとに土の 4 色から選ぶ。
    private static ArtColor DirtGrain(int seed, int x, int y)
    {
        uint pick = (ProceduralTile.Hash(seed, x, y) >> 8) % (uint)DirtPalette.Length;
        return DirtPalette[pick];
    }
}
