using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>Core の MeshData を Godot の ArrayMesh に変換する。</summary>
public static class MeshConverter
{
    public static ArrayMesh ToArrayMesh(MeshData data)
    {
        var mesh = new ArrayMesh();
        if (data.Indices.Count == 0) return mesh;

        var vertices = new Vector3[data.Vertices.Count];
        for (int i = 0; i < vertices.Length; i++)
        {
            var v = data.Vertices[i];
            vertices[i] = new Vector3(v.X, v.Y, v.Z);
        }

        // 法線は面の外向き方向。巻き順の入れ替え（下記）とは無関係にそのまま渡す
        var normals = new Vector3[data.Normals.Count];
        for (int i = 0; i < normals.Length; i++)
        {
            var n = data.Normals[i];
            normals[i] = new Vector3(n.X, n.Y, n.Z);
        }

        var colors = new Color[data.Colors.Count];
        for (int i = 0; i < colors.Length; i++)
        {
            var c = data.Colors[i];
            colors[i] = new Color(c.R / 255f, c.G / 255f, c.B / 255f);
        }

        // Core は外側から見て反時計回りの三角形を出すが、Godot は時計回りを表面とみなす。
        // そのため各三角形の頂点順を (0,1,2) から (0,2,1) に入れ替える（ここで1回だけ行う）。
        var indices = new int[data.Indices.Count];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            indices[i] = data.Indices[i];
            indices[i + 1] = data.Indices[i + 2];
            indices[i + 2] = data.Indices[i + 1];
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        // UV は頂点数と一致するときだけ渡す（不一致なら UV なしで進む）。V は反転しない。
        if (data.Uvs.Count == data.Vertices.Count)
        {
            var uvs = new Vector2[data.Uvs.Count];
            for (int i = 0; i < uvs.Length; i++)
            {
                var uv = data.Uvs[i];
                uvs[i] = new Vector2(uv.X, uv.Y);
            }
            arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        }
        arrays[(int)Mesh.ArrayType.Index] = indices;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
