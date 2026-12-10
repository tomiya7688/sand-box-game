namespace SandBox.Core;

/// <summary>Core 独自の3次元ベクトル。Godot の Vector3 に依存しない。</summary>
public readonly record struct Vec3(float X, float Y, float Z);

/// <summary>チャンクのメッシュ化結果。Godot 層がこれを ArrayMesh に変換する。</summary>
public sealed class MeshData
{
    public List<Vec3> Vertices { get; } = new();
    public List<Color32> Colors { get; } = new();
    public List<int> Indices { get; } = new();
}
