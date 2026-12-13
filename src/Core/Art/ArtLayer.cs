namespace SandBox.Core.Art;

// キャンバスの 1 枚のレイヤー。辺 size の正方形の画素を持つ。
public sealed class ArtLayer
{
    internal ArtLayer(string name, int size)
    {
        Name = name;
        Size = size;
        Visible = true;
        Pixels = new ArtColor[size * size];
        Array.Fill(Pixels, ArtColor.Transparent);
    }

    // 画素の一辺の長さ（ArtCanvas.Size と同じ）。
    public int Size { get; }

    // レイヤー名。
    public string Name { get; }

    // 表示するかどうか。合成時に使う。
    public bool Visible { get; internal set; }

    // 画素の並び。長さ Size * Size、行優先（添字は y * Size + x）。
    internal ArtColor[] Pixels { get; }
}
