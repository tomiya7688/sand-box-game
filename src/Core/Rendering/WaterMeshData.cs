namespace SandBox.Core;

/// <summary>水の頂点ごとの付加データ。Godot 層が色（R=深さ, G=岸, B=波の振幅, A=1）へ詰める。</summary>
/// <param name="Depth01">深さ。連なる水の数 / 8（0..1）。</param>
/// <param name="Shore01">岸の度合い。頂点を囲む水平 4 ブロックのうち固体の数 / 4。</param>
/// <param name="Amp01">波の振幅の倍率。1 - 0.6 * Shore01。</param>
public readonly record struct WaterVertex(float Depth01, float Shore01, float Amp01);

/// <summary>
/// 水のメッシュ。固体の MeshData とは別に持つ（水は半透明で、別のサーフェスとして描く）。
/// Vertices・Normals・Data の個数は常に一致する。
/// </summary>
public sealed class WaterMeshData
{
    public List<Vec3> Vertices { get; } = new();
    /// <summary>頂点ごとの法線（面の外向き方向）。Vertices と同じ数だけ入る。</summary>
    public List<Vec3> Normals { get; } = new();
    /// <summary>頂点ごとの水の付加データ。Vertices と同じ数だけ入る。</summary>
    public List<WaterVertex> Data { get; } = new();
    public List<int> Indices { get; } = new();
}
