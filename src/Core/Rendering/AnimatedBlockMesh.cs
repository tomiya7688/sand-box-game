namespace SandBox.Core;

/// <summary>
/// 静的メッシュから外した動くブロック（ドアなど）の形。Godot 版の AnimatedBlockNode と同じく、固定のパーツを単色の箱で描く。
/// 頂点はワールド座標。ブラウザ版が使う（#534）。
/// </summary>
public sealed class AnimatedBlockMesh
{
    public List<Vec3> Vertices { get; } = new();
    public List<Vec3> Normals { get; } = new();
    public List<Color32> Colors { get; } = new();
    public List<int> Indices { get; } = new();

    // 面ごとの法線と 4 頂点（0/1 は箱の min/max）。反時計回り（外側が表）
    private static readonly (int X, int Y, int Z, (int, int, int)[] Corners)[] Faces =
    {
        (1, 0, 0, new[] { (1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1) }),
        (-1, 0, 0, new[] { (0, 0, 1), (0, 1, 1), (0, 1, 0), (0, 0, 0) }),
        (0, 1, 0, new[] { (0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0) }),
        (0, -1, 0, new[] { (0, 0, 1), (0, 0, 0), (1, 0, 0), (1, 0, 1) }),
        (0, 0, 1, new[] { (1, 0, 1), (1, 1, 1), (0, 1, 1), (0, 0, 1) }),
        (0, 0, -1, new[] { (0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0) }),
    };

    /// <summary>マス pos の parts を pose で動かして足す。parts が空なら 1×1×1 の箱 1 つ。</summary>
    public void Add(WorldPos pos, IReadOnlyList<Box> parts, in AnimationPose pose, Color32 color)
    {
        if (parts.Count == 0) parts = new[] { new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)) };
        foreach (var part in parts)
        foreach (var face in Faces)
        {
            int first = Vertices.Count;
            var n = PoseTransform.Direction(pose, face.X, face.Y, face.Z);
            foreach (var (cx, cy, cz) in face.Corners)
            {
                var p = PoseTransform.Point(pose, cx == 0 ? part.Min.X : part.Max.X,
                    cy == 0 ? part.Min.Y : part.Max.Y, cz == 0 ? part.Min.Z : part.Max.Z);
                Vertices.Add(new Vec3((float)(pos.X + p.X), (float)(pos.Y + p.Y), (float)(pos.Z + p.Z)));
                Normals.Add(new Vec3((float)n.X, (float)n.Y, (float)n.Z));
                Colors.Add(color);
            }
            foreach (var i in new[] { 0, 1, 2, 0, 2, 3 }) Indices.Add(first + i);
        }
    }
}
