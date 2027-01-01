namespace SandBox.Core;

/// <summary>Core 独自の3次元ベクトル。Godot の Vector3 に依存しない。</summary>
public readonly record struct Vec3(float X, float Y, float Z);

/// <summary>光る面。Colors は「面の色 × 光の色 × 明るさ」で、元の面に加算して描く。</summary>
public sealed class GlowMeshData
{
    public List<Vec3> Vertices { get; } = new();
    public List<Color32> Colors { get; } = new();
    public List<Vec2> Uvs { get; } = new();
    public List<int> Indices { get; } = new();
}

/// <summary>チャンクのメッシュ化結果。Godot 層がこれを ArrayMesh に変換する。</summary>
public sealed class MeshData
{
    public List<Vec3> Vertices { get; } = new();
    public List<Color32> Colors { get; } = new();
    /// <summary>頂点ごとの法線（面の外向き方向）。Vertices と同じ数だけ入る。</summary>
    public List<Vec3> Normals { get; } = new();
    /// <summary>頂点ごとの atlas UV。Vertices と同じ数だけ入る。</summary>
    public List<Vec2> Uvs { get; } = new();
    public List<int> Indices { get; } = new();
    /// <summary>半透明の面のインデックス（頂点は上のリストを共有）。固体とは別のサーフェスになる（#158）。</summary>
    public List<int> TranslucentIndices { get; } = new();
    /// <summary>光が当たる面の、明るさを足すメッシュ（加算で重ねる）。固体とは別のサーフェスになる（#70）。</summary>
    public GlowMeshData Glow { get; } = new();
    /// <summary>水のメッシュ（液体ブロックの面）。固体の Vertices とは別のサーフェスになる。</summary>
    public WaterMeshData Water { get; } = new();
    /// <summary>メッシュを作るときに出た警告（向きの記録が無い形のブロックなど）。描画には使わない。</summary>
    public List<string> Warnings { get; } = new();
}
