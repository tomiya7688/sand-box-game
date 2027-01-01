using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>チャンクのメッシュ。固体・水・半透明を別のサーフェスにし、それぞれが何番目かを持つ（無ければ -1）。</summary>
public readonly record struct ChunkMeshSurfaces(ArrayMesh Mesh, int SolidSurface, int WaterSurface, int TranslucentSurface, int GlowSurface);

/// <summary>Core の MeshData を Godot の ArrayMesh に変換する。</summary>
public static class MeshConverter
{
    /// <summary>
    /// 固体と水を別のサーフェスとして持つ ArrayMesh を作る。固体、水、半透明の順に、面があるものだけ足す。
    /// </summary>
    public static ChunkMeshSurfaces ToChunkMesh(MeshData data)
    {
        var mesh = new ArrayMesh();
        int solid = -1;
        int water = -1;
        if (data.Indices.Count > 0)
        {
            AddSolidSurface(mesh, data, data.Indices);
            solid = mesh.GetSurfaceCount() - 1;
        }
        if (data.Water.Indices.Count > 0)
        {
            AddWaterSurface(mesh, data.Water);
            water = mesh.GetSurfaceCount() - 1;
        }
        int translucent = -1;
        if (data.TranslucentIndices.Count > 0)
        {
            AddSolidSurface(mesh, data, data.TranslucentIndices);
            translucent = mesh.GetSurfaceCount() - 1;
        }
        int glow = -1;
        if (data.Glow.Indices.Count > 0)
        {
            AddGlowSurface(mesh, data.Glow);
            glow = mesh.GetSurfaceCount() - 1;
        }
        return new ChunkMeshSurfaces(mesh, solid, water, translucent, glow);
    }

    private static void AddSolidSurface(ArrayMesh mesh, MeshData data, System.Collections.Generic.IReadOnlyList<int> source)
    {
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
        var indices = SwapWinding(source);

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
    }

    /// <summary>光る面のサーフェス。頂点色は加算する色で、BlockMaterialFactory.CreateGlow の材質が読む。</summary>
    private static void AddGlowSurface(ArrayMesh mesh, GlowMeshData glow)
    {
        var vertices = new Vector3[glow.Vertices.Count];
        var colors = new Color[glow.Colors.Count];
        var uvs = new Vector2[glow.Uvs.Count];
        for (int i = 0; i < vertices.Length; i++)
        {
            var v = glow.Vertices[i];
            var c = glow.Colors[i];
            var uv = glow.Uvs[i];
            vertices[i] = new Vector3(v.X, v.Y, v.Z);
            colors[i] = new Color(c.R / 255f, c.G / 255f, c.B / 255f);
            uvs[i] = new Vector2(uv.X, uv.Y);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = SwapWinding(glow.Indices);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    /// <summary>
    /// 水のサーフェス。頂点色は (Depth01, Shore01, Amp01, EdgeMask / 15) で、水の材質（water.gdshader）が読む。
    /// UV は面の中の座標（LocalX, LocalZ）。泡の線の距離に使う（#62）。
    /// A は上面の固体に接する辺のビット（WaterEdge の和）を 0〜1 に割ったもの。8 ビットの色でも 15 段は割り切れる（#62）。
    /// 巻き順は固体と同じく (0,2,1) に入れ替える。
    /// </summary>
    private static void AddWaterSurface(ArrayMesh mesh, WaterMeshData water)
    {
        var vertices = new Vector3[water.Vertices.Count];
        for (int i = 0; i < vertices.Length; i++)
        {
            var v = water.Vertices[i];
            vertices[i] = new Vector3(v.X, v.Y, v.Z);
        }

        var normals = new Vector3[water.Normals.Count];
        for (int i = 0; i < normals.Length; i++)
        {
            var n = water.Normals[i];
            normals[i] = new Vector3(n.X, n.Y, n.Z);
        }

        var colors = new Color[water.Data.Count];
        for (int i = 0; i < colors.Length; i++)
        {
            var w = water.Data[i];
            colors[i] = new Color(w.Depth01, w.Shore01, w.Amp01, w.EdgeMask / 15f);
        }

        var uvs = new Vector2[water.Data.Count];
        for (int i = 0; i < uvs.Length; i++)
        {
            var w = water.Data[i];
            uvs[i] = new Vector2(w.LocalX, w.LocalZ);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = SwapWinding(water.Indices);
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    /// <summary>三角形ごとに頂点順を (0,1,2) から (0,2,1) へ入れ替えたインデックスを作る。</summary>
    private static int[] SwapWinding(System.Collections.Generic.IReadOnlyList<int> source)
    {
        var indices = new int[source.Count];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            indices[i] = source[i];
            indices[i + 1] = source[i + 2];
            indices[i + 2] = source[i + 1];
        }
        return indices;
    }
}
