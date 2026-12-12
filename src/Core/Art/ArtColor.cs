namespace SandBox.Core.Art;

// アートエディタの 1 画素の色（RGBA、各 0〜255）。
// Godot の型は使わない。アルファ 0 は「透明」を表す。
public readonly record struct ArtColor(byte R, byte G, byte B, byte A = 255)
{
    // 透明（RGB も 0 にそろえた値）。
    public static readonly ArtColor Transparent = new(0, 0, 0, 0);

    // アルファが 0 なら透明。
    public bool IsTransparent => A == 0;
}
