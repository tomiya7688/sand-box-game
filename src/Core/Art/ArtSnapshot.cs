namespace SandBox.Core.Art;

// キャンバス全体の状態を写した不変のスナップショット。
// 全レイヤーの（名前、表示、画素の複製）を下から上の順に持ち、選択中レイヤーの添字も持つ。
internal sealed class ArtSnapshot
{
    // 1 枚のレイヤーの写し。画素は複製した配列。
    private readonly record struct LayerState(string Name, bool Visible, ArtColor[] Pixels);

    private readonly LayerState[] _layers;

    // 写したレイヤーの辺。
    private readonly int _size;

    // レイヤーが空、または辺が揃っていなければ ArgumentException。
    internal ArtSnapshot(IReadOnlyList<ArtLayer> layers, int activeIndex)
    {
        if (layers.Count == 0)
        {
            throw new ArgumentException("スナップショットには 1 枚以上のレイヤーが必要です。", nameof(layers));
        }

        _size = layers[0].Size;
        if (layers.Any(layer => layer.Size != _size))
        {
            throw new ArgumentException("スナップショットの全レイヤーは同じ辺でなければなりません。", nameof(layers));
        }

        _layers = layers
            .Select(layer => new LayerState(layer.Name, layer.Visible, (ArtColor[])layer.Pixels.Clone()))
            .ToArray();
        ActiveIndex = activeIndex;
    }

    // 写したレイヤーの辺（全レイヤー共通）。
    internal int Size => _size;

    // 復元時の選択中レイヤーの添字。
    internal int ActiveIndex { get; }

    // 写したレイヤーから新しいレイヤーを作る。画素も複製するので、スナップショットは変わらない。
    internal List<ArtLayer> CreateLayers()
    {
        var result = new List<ArtLayer>(_layers.Length);
        foreach (LayerState state in _layers)
        {
            var layer = new ArtLayer(state.Name, _size) { Visible = state.Visible };
            Array.Copy(state.Pixels, layer.Pixels, state.Pixels.Length);
            result.Add(layer);
        }
        return result;
    }
}
