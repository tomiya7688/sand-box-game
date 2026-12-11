namespace SandBox.Core;

/// <summary>
/// 頂点 AO（環境遮蔽）の level と明るさ曲線。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 4.a 節（AO_CURVE）。
/// level は 0（最も暗い）..3（遮蔽なし）。両側面が塞がれていれば角の有無によらず 0 になる。
/// </summary>
public static class AmbientOcclusion
{
    /// <summary>level 0..3 に対応する明るさ係数（AO_CURVE）。</summary>
    public static readonly double[] Curve = { 0.55, 0.72, 0.86, 1.00 };

    /// <summary>
    /// 頂点の遮蔽 level。両側面が塞がれていれば 0、
    /// そうでなければ 3 から「塞がっている側面の数」と「角の塞がり」を引いた値。
    /// </summary>
    public static int Level(bool side1, bool side2, bool corner)
    {
        if (side1 && side2)
        {
            return 0;
        }

        int level = 3;
        if (side1)
        {
            level--;
        }

        if (side2)
        {
            level--;
        }

        if (corner)
        {
            level--;
        }

        return level;
    }

    /// <summary>level に対応する明るさ係数。0..3 の外は <see cref="ArgumentOutOfRangeException"/>。</summary>
    public static double Brightness(int level)
    {
        if (level < 0 || level > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "AO level は 0..3 の範囲で指定する。");
        }

        return Curve[level];
    }

    /// <summary>
    /// 色の各チャンネルに <see cref="Brightness"/> を掛け、Math.Round(AwayFromZero) で丸める。
    /// </summary>
    public static Color32 Apply(Color32 c, int level)
    {
        double brightness = Brightness(level);
        return new Color32(
            ScaleChannel(c.R, brightness),
            ScaleChannel(c.G, brightness),
            ScaleChannel(c.B, brightness));
    }

    /// <summary>
    /// 四角形の対角線の選び方。(0,1,2)(0,2,3) の分割（現状の分割）なら true。
    /// 規則は a0 + a2 >= a1 + a3（同値は現状の分割）。引数は 0..3 の範囲で指定する。
    /// </summary>
    public static bool UseDefaultSplit(int a0, int a1, int a2, int a3)
    {
        ValidateLevel(a0, nameof(a0));
        ValidateLevel(a1, nameof(a1));
        ValidateLevel(a2, nameof(a2));
        ValidateLevel(a3, nameof(a3));

        return a0 + a2 >= a1 + a3;
    }

    private static void ValidateLevel(int value, string paramName)
    {
        if (value < 0 || value > 3)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "AO level は 0..3 の範囲で指定する。");
        }
    }

    private static byte ScaleChannel(byte channel, double brightness)
    {
        return (byte)Math.Round(channel * brightness, MidpointRounding.AwayFromZero);
    }
}
