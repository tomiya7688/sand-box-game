using System.Runtime.InteropServices;
using SandBox.Core;

namespace SandBox.Web;

/// <summary>Core のメッシュを、画面側（WebGL）に渡す配列にする。</summary>
internal static class MeshBytes
{
    /// <summary>1 頂点 = float 11 個（位置 3、色 3、UV 2、法線 3）。水は不透明の青で続けて足す。</summary>
    public static byte[] Vertices(MeshData m)
    {
        var f = new List<float>((m.Vertices.Count + m.Water.Vertices.Count) * 11);
        for (int v = 0; v < m.Vertices.Count; v++)
        {
            var p = m.Vertices[v];
            var c = m.Colors[v];
            var uv = m.Uvs[v];
            var n = m.Normals[v];
            f.AddRange(new[] { p.X, p.Y, p.Z, c.R / 255f, c.G / 255f, c.B / 255f, uv.X, uv.Y, n.X, n.Y, n.Z });
        }
        for (int v = 0; v < m.Water.Vertices.Count; v++)
        {
            var p = m.Water.Vertices[v];
            var n = m.Water.Normals[v];
            f.AddRange(new[] { p.X, p.Y, p.Z, 0.15f, 0.35f, 0.7f, -1f, -1f, n.X, n.Y, n.Z });
        }
        return MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(f)).ToArray();
    }

    /// <summary>動くブロックの形。絵は無く単色（Godot 版の AnimatedBlockNode と同じ）。</summary>
    public static byte[] Vertices(AnimatedBlockMesh m)
    {
        var f = new List<float>(m.Vertices.Count * 11);
        for (int v = 0; v < m.Vertices.Count; v++)
        {
            var p = m.Vertices[v];
            var c = m.Colors[v];
            var n = m.Normals[v];
            f.AddRange(new[] { p.X, p.Y, p.Z, c.R / 255f, c.G / 255f, c.B / 255f, -1f, -1f, n.X, n.Y, n.Z });
        }
        return MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(f)).ToArray();
    }

    public static int[] Indices(MeshData m)
    {
        var result = new List<int>(m.Indices);
        result.AddRange(m.TranslucentIndices);
        result.AddRange(m.Water.Indices.Select(x => x + m.Vertices.Count));
        return result.ToArray();
    }
}
