namespace SandBox.Core.Art;

// base ブロック（草・土・石）の 32 画素の絵を決定的に生成する。
// 乱数は使わず ProceduralTile.Hash だけを使うので、同じ名前は何度作っても同じ絵になる。
// 出典の設計: docs/superpowers/specs/2026-12-15-block-look-references.md §3 A。
public static class BaseBlockArt
{
    // 作れる絵の名前（mods/base/textures/<name>.png / .art.json と同じ）。
    public static readonly string[] Names = { "grass_top", "grass_side", "dirt", "stone" };

    // 名前ごとのハッシュの種。
    private const int TopSeed = 101;
    private const int SideSeed = 202;
    private const int SideDepthSeed = 303;
    private const int DirtSeed = 404;

    // 石の種（設計案 B: 塊の位置、塊の端のゆらぎ、2x2 の粒）。
    private const int StoneBlotchSeed = 505;
    private const int StoneWarpSeed = 606;
    private const int StoneGrainSeed = 707;

    // 石のパレット（灰 4 段。輝度 92, 112, 130, 154）。Crack はひびだけに使う。
    // 明暗の差を広げ（旧: 98〜146）、塊の見分けを付けた。平均輝度は 130 のまま。
    private static readonly ArtColor StoneCrack = new(0x5C, 0x5C, 0x5C);
    private static readonly ArtColor StoneShade = new(0x70, 0x70, 0x70);
    private static readonly ArtColor StoneMid = new(0x82, 0x82, 0x82);
    private static readonly ArtColor StoneLight = new(0x9A, 0x9A, 0x9A);

    // 石のひびの固定座標（23 px）。ひびの下の縁は Light で塗る。
    private static readonly (int X, int Y)[] StoneCracks =
    {
        (4, 7), (5, 7), (6, 8), (7, 8), (8, 9), (9, 9), (10, 10),
        (19, 16), (20, 16), (21, 17), (21, 18), (22, 19), (23, 19), (24, 20), (25, 20), (23, 15), (22, 16),
        (9, 23), (10, 23), (11, 24), (12, 24), (13, 24), (14, 25),
    };

    // 草の葉先から根元までの深さの範囲（4〜6 行）。
    private const int MinGrassDepth = 4;
    private const int GrassDepthVariants = 3;

    // 草のパレット（明、中、中暗、暗）と根元の帯。
    private static readonly ArtColor GrassLight = new(0x55, 0x7B, 0x2F);
    private static readonly ArtColor GrassMid = new(0x3F, 0x71, 0x29);
    private static readonly ArtColor GrassMidDark = new(0x2F, 0x5E, 0x22);
    private static readonly ArtColor GrassDark = new(0x22, 0x4D, 0x1C);
    private static readonly ArtColor GrassRoot = new(0x1C, 0x3F, 0x17);

    // 上面と側面の草の明るさ。各成分にこの係数を掛けて四捨五入する（根元の帯は変えない）。
    private const double GrassTopScale = 0.80;

    // 上面と側面の草の HSL の明度（L）にかける係数。色相と彩度は変えず、L だけを 10% 下げる（根元の帯は変えない）。
    private const double GrassTopLightnessScale = 0.90;

    // 土のパレット（4 色）。参照（約 151,107,75）に寄せ、明るさと彩度（橙の強さ）を合わせた（#217）。
    private static readonly ArtColor[] DirtPalette =
    {
        new(0x97, 0x6D, 0x4D),
        new(0x87, 0x60, 0x3F),
        new(0x78, 0x54, 0x37),
        new(0xA6, 0x7B, 0x58),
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
                        ArtColor color = y < depth - 1 ? GrassSideTuft(SideSeed, x, y)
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
            case "stone":
                for (int y = 0; y < canvas.Size; y++)
                {
                    for (int x = 0; x < canvas.Size; x++)
                    {
                        canvas.Paint(x, y, StoneBase(x, y));
                    }
                }

                PaintStoneCracks(canvas);
                break;
            default:
                throw new ArgumentException($"未知の絵の名前です: {name}", nameof(name));
        }

        return canvas;
    }

    // 2 x 2 の房ごとに草の 4 色から選ぶ（中が半分、中暗が 2/8、明と暗が 1/8 ずつ）。側面で使う（#57 で上面だけ変えた）。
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

    // 上面の草の房（#57 案 B）。中間色を基調にし、暗い斑（旧: 中暗 4/16・暗 2/16 → 新: 中暗 2/16・暗 1/16）と明るい斑（旧 2/16 → 新 1/16）を約半分にする。
    // 4 色は残す（全色が出ることを既存のテストが見る）。2 x 2 の単位、側面、根元の帯は変えない。
    // 16 通りの選び方で、中 12/16（0〜10 と 15）、中暗 2/16（11, 12）、明 1/16（13）、暗 1/16（14）。
    private static ArtColor GrassTopTuft(int seed, int x, int y)
    {
        uint pick = (ProceduralTile.Hash(seed, x / 2, y / 2) >> 8) % 16;
        ArtColor color = pick switch
        {
            < 11 => GrassMid,
            < 13 => GrassMidDark,
            13 => GrassLight,
            14 => GrassDark,
            _ => GrassMid,
        };
        return ShadeGrassTop(color);
    }

    // 側面の草の房。上面と同じ明るさに揃える（#231: 側面が上面より明るく見えたため）。根元の帯は変えない。
    private static ArtColor GrassSideTuft(int seed, int x, int y)
    {
        return ShadeGrassTop(GrassTuft(seed, x, y));
    }

    // 草の 1 色を上面の明るさに落とす（GrassTopScale 倍して四捨五入し、HSL の L を GrassTopLightnessScale 倍する）。
    private static ArtColor ShadeGrassTop(ArtColor c)
    {
        ArtColor scaled = new(ScaleChannel(c.R), ScaleChannel(c.G), ScaleChannel(c.B));
        return ScaleLightness(scaled, GrassTopLightnessScale);
    }

    // 1 成分を GrassTopScale 倍して四捨五入する。
    private static byte ScaleChannel(byte value)
    {
        return (byte)Math.Round(value * GrassTopScale, MidpointRounding.AwayFromZero);
    }

    // RGB を HSL に直し、色相と彩度を保ったまま L に係数を掛けて RGB に戻す（各成分は四捨五入）。
    private static ArtColor ScaleLightness(ArtColor c, double scale)
    {
        double r = c.R / 255.0;
        double g = c.G / 255.0;
        double b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;
        double l = (max + min) / 2.0;
        double s = 0;
        double h = 0;
        if (delta > 0)
        {
            s = l <= 0.5 ? delta / (max + min) : delta / (2.0 - max - min);
            if (max == r) h = (g - b) / delta + (g < b ? 6.0 : 0.0);
            else if (max == g) h = (b - r) / delta + 2.0;
            else h = (r - g) / delta + 4.0;
            h /= 6.0;
        }

        double newL = l * scale;
        if (s == 0)
        {
            return GrayFromLightness(newL);
        }

        double q = newL <= 0.5 ? newL * (1.0 + s) : newL + s - newL * s;
        double p = 2.0 * newL - q;
        return new ArtColor(
            ToByte(HueToChannel(p, q, h + 1.0 / 3.0)),
            ToByte(HueToChannel(p, q, h)),
            ToByte(HueToChannel(p, q, h - 1.0 / 3.0)));
    }

    private static ArtColor GrayFromLightness(double l)
    {
        byte v = ToByte(l);
        return new ArtColor(v, v, v);
    }

    private static double HueToChannel(double p, double q, double t)
    {
        if (t < 0) t += 1.0;
        if (t > 1) t -= 1.0;
        if (t < 1.0 / 6.0) return p + (q - p) * 6.0 * t;
        if (t < 0.5) return q;
        if (t < 2.0 / 3.0) return p + (q - p) * (2.0 / 3.0 - t) * 6.0;
        return p;
    }

    // 0〜1 の値を 0〜255 の成分に直して四捨五入する（範囲外は端に寄せる）。
    private static byte ToByte(double unit)
    {
        double v = Math.Round(Math.Clamp(unit, 0.0, 1.0) * 255.0, MidpointRounding.AwayFromZero);
        return (byte)v;
    }

    // 1 x 1 の粒ごとに土の 4 色から選ぶ。
    private static ArtColor DirtGrain(int seed, int x, int y)
    {
        uint pick = (ProceduralTile.Hash(seed, x, y) >> 8) % (uint)DirtPalette.Length;
        return DirtPalette[pick];
    }

    // 石の地の色。大きな塊（8x8 の明暗）を先に決め、その中で 2x2 の粒の色を選ぶ。
    private static ArtColor StoneBase(int x, int y)
    {
        // 塊の境界を崩すため、座標を 0〜2 px ずらす。
        int wx = (x + (int)(StoneNoise(StoneWarpSeed, 0, y / 2) % 3)) % 32;
        int wy = (y + (int)(StoneNoise(StoneWarpSeed, 1, x / 2) % 3)) % 32;
        uint blotch = StoneNoise(StoneBlotchSeed, wx / 8, wy / 8) % 16;
        uint grain = StoneNoise(StoneGrainSeed, x / 2, y / 2) % 20;

        if (blotch <= 4)
        {
            // 暗い塊。
            return grain <= 9 ? StoneShade : grain <= 18 ? StoneMid : StoneLight;
        }

        if (blotch <= 10)
        {
            // 中間。
            return grain <= 3 ? StoneShade : grain <= 16 ? StoneMid : StoneLight;
        }

        // 明るい塊。
        return grain == 0 ? StoneShade : grain <= 9 ? StoneMid : StoneLight;
    }

    // 石のひび（Crack の 23 px）と、その下の縁（Light）を塗る。縁はひび以外の画素だけに塗る。
    private static void PaintStoneCracks(ArtCanvas canvas)
    {
        HashSet<(int X, int Y)> cracks = new(StoneCracks);
        foreach (var (x, y) in StoneCracks)
        {
            canvas.Paint(x, y, StoneCrack);
        }

        foreach (var (x, y) in StoneCracks)
        {
            int below = y + 1;
            if (below < canvas.Size && !cracks.Contains((x, below)))
            {
                canvas.Paint(x, below, StoneLight);
            }
        }
    }

    // 石の乱数（ProceduralTile.Hash の上位ビット）。
    private static uint StoneNoise(int seed, int a, int b)
    {
        return ProceduralTile.Hash(seed, a, b) >> 8;
    }
}
