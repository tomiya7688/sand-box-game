namespace SandBox.Core.Art;

// キャンバスの 1 枚のレイヤー。16x16 の画素を持つ。
public sealed class ArtLayer
{
    // 画素の一辺の長さ（ArtCanvas.Size と同じ）。
    private const int PixelCount = ArtCanvas.Size * ArtCanvas.Size;

    internal ArtLayer(string name)
    {
        Name = name;
        Visible = true;
        Pixels = new ArtColor[PixelCount];
        Array.Fill(Pixels, ArtColor.Transparent);
    }

    // レイヤー名。
    public string Name { get; }

    // 表示するかどうか。合成時に使う。
    public bool Visible { get; internal set; }

    // 画素の並び。長さ 256、行優先（添字は y * 16 + x）。
    internal ArtColor[] Pixels { get; }
}
