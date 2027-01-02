using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#534: ブラウザ版が開いたドアを描く形。当たり判定（BlockCollision）と同じ姿勢の変換を使う。</summary>
public class AnimatedBlockMeshTests
{
    // 北向きのドア（南の面の板）を、南西の角の縦軸で 90 度開く（base:door_open の終わりと同じ）
    private static readonly Box Panel = new(new Vec3(0, 0, 0.875f), new Vec3(1, 1, 1));
    private static readonly AnimationDefinition Open = new("test:open", 0.25f, false,
        new[] { new Keyframe(0, new Vec3(0, 0, 0), new Vec3(0, 0, 0), new Vec3(1, 1, 1)),
                new Keyframe(0.25f, new Vec3(0, 0, 0), new Vec3(0, 90, 0), new Vec3(1, 1, 1)) },
        new Vec3(0, 0.5f, 0.875f));

    private static (float MinX, float MaxX, float MinZ, float MaxZ) Bounds(AnimatedBlockMesh m) =>
        (m.Vertices.Min(v => v.X), m.Vertices.Max(v => v.X), m.Vertices.Min(v => v.Z), m.Vertices.Max(v => v.Z));

    [Fact]
    public void ClosedDoor_IsThePanelItself()
    {
        var m = new AnimatedBlockMesh();
        m.Add(new WorldPos(10, 5, 20), new[] { Panel }, KeyframeSampler.Sample(Open, 0, Facing.North), new Color32(1, 2, 3));
        Assert.Equal(24, m.Vertices.Count);
        Assert.Equal(36, m.Indices.Count);
        var b = Bounds(m);
        Assert.Equal((10f, 11f, 20.875f, 21f), (b.MinX, b.MaxX, b.MinZ, b.MaxZ));
    }

    [Fact]
    public void OpenDoor_SwingsAsideLikeTheCollisionBox()
    {
        var m = new AnimatedBlockMesh();
        m.Add(new WorldPos(0, 0, 0), new[] { Panel }, KeyframeSampler.Sample(Open, 1, Facing.North), new Color32(1, 2, 3));
        var b = Bounds(m);
        // 開くと板は端に寄り、マスの中央（x=0.2〜0.8）が空く
        Assert.True(b.MaxX - b.MinX < 0.2f, $"x {b.MinX}..{b.MaxX}");
        Assert.True(b.MaxX <= 0.2f || b.MinX >= 0.8f, $"x {b.MinX}..{b.MaxX}");
        Assert.True(b.MaxZ - b.MinZ > 0.9f, $"z {b.MinZ}..{b.MaxZ}");
    }

    [Fact]
    public void Triangles_FaceOutward()
    {
        var m = new AnimatedBlockMesh();
        m.Add(new WorldPos(0, 0, 0), new[] { Panel }, KeyframeSampler.Sample(Open, 0, Facing.East), new Color32(1, 2, 3));
        var center = new Vec3(m.Vertices.Average(v => v.X), m.Vertices.Average(v => v.Y), m.Vertices.Average(v => v.Z));
        for (int i = 0; i < m.Vertices.Count; i++)
        {
            var v = m.Vertices[i];
            var n = m.Normals[i];
            Assert.True((v.X - center.X) * n.X + (v.Y - center.Y) * n.Y + (v.Z - center.Z) * n.Z > 0);
        }
    }
}
