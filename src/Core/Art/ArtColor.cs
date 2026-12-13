namespace SandBox.Core.Art;

// アートエディタの 1 画素の色（RGBA、各 0〜255）。
// Godot の型は使わない。アルファ 0 は「透明」を表す。
public readonly record struct ArtColor(byte R, byte G, byte B, byte A = 255)
{
    // 透明（RGB も 0 にそろえた値）。
    public static readonly ArtColor Transparent = new(0, 0, 0, 0);

    // アルファが 0 なら透明。
    public bool IsTransparent => A == 0;

    // 固定小数の精度ビット（移植元 alpha_composite.rs と同じ 7）。
    private const int PrecisionBits = 7;

    // 上の色 source を下の色 destination へ重ねる（非乗算済みの Over）。
    // 整数式は移植元の blend_over（Pillow の alpha_composite と同じ丸め）。
    public static ArtColor Over(ArtColor source, ArtColor destination)
    {
        // 上が完全に透明なら下をそのまま返す。
        if (source.A == 0)
        {
            return destination;
        }

        uint sourceAlpha = source.A;
        uint destinationAlpha = destination.A;
        uint outAlpha255 = sourceAlpha * 255 + destinationAlpha * (255 - sourceAlpha);
        uint sourceWeight = sourceAlpha * 255 * 255 * (1u << PrecisionBits) / outAlpha255;
        uint destinationWeight = 255 * (1u << PrecisionBits) - sourceWeight;
        return new ArtColor(
            BlendChannel(source.R, destination.R, sourceWeight, destinationWeight),
            BlendChannel(source.G, destination.G, sourceWeight, destinationWeight),
            BlendChannel(source.B, destination.B, sourceWeight, destinationWeight),
            (byte)Div255(outAlpha255 + 0x80));
    }

    // 丸め付きで 255 で割った近似値。
    private static uint Div255(uint value)
    {
        return ((value >> 8) + value) >> 8;
    }

    // 1 成分を重みで混ぜて 8 ビットへ戻す。
    private static byte BlendChannel(byte source, byte destination, uint sourceWeight, uint destinationWeight)
    {
        uint weighted = source * sourceWeight + destination * destinationWeight;
        return (byte)(Div255(weighted + (0x80u << PrecisionBits)) >> PrecisionBits);
    }
}
