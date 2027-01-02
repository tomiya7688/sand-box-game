using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.Web;

/// <summary>JS から呼ぶ入口（#532 の試作）。描画と入力は JS、規則は src/Core。</summary>
[SupportedOSPlatform("browser")]
public static partial class Exports
{
    private const string ModsRoot = "/mods";
    private static Scenario _scenario = null!;
    private static World _world = null!;
    private static readonly List<MeshData> Meshes = new();
    private static readonly Dictionary<string, ArtTile> Arts = new();

    [JSExport]
    public static void WriteFile(string path, byte[] data)
    {
        var full = Path.Combine(ModsRoot, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, data);
    }

    [JSExport]
    public static int Load()
    {
        _scenario = new Scenario(ModsRoot);
        return _scenario.Blocks.Count;
    }

    [JSExport]
    public static string Bench(int radius, int rounds) => _scenario.Bench(radius, rounds);

    /// <summary>world.json の保存と読み込みが、トリミング後のブラウザでも動くかを確かめる。</summary>
    [JSExport]
    public static string SaveRoundTrip()
    {
        try
        {
            var path = "/save/world.json";
            Directory.CreateDirectory("/save");
            var saved = WorldInfoStore.Save(path, new WorldInfo(Scenario.Seed, 1, 2, 3, 4, WorldGenSelection.Terrain2));
            if (!saved.Ok) return "save: " + saved.Error;
            var load = WorldInfoStore.Load(path);
            return load.Info is { Seed: Scenario.Seed } info && info.Generator == WorldGenSelection.Terrain2
                ? "ok" : $"load: {load.Status} {load.Error}";
        }
        catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
    }

    // PNG の復号はブラウザに任せる（Godot 版が Godot の Image に任せているのと同じ役割分担）
    [JSExport]
    public static string[] ArtNames() => _scenario.Blocks.ArtTextureNames.ToArray();

    [JSExport]
    public static string ArtPath(string name) =>
        _scenario.Loader.ArtTexturePaths.TryGetValue(name, out var p) ? Path.GetRelativePath(ModsRoot, p) : "";

    [JSExport]
    public static void AddArt(string name, byte[] rgba, int size) => Arts[name] = new ArtTile(name, rgba, size);

    [JSExport]
    public static byte[] Atlas() =>
        TextureAtlasLayout.BuildRgba(_scenario.Blocks.ArtTextureNames.Select(n => Arts[n]).ToList());

    /// <summary>(2r+1)^2 チャンクを描けるようにする。戻り値はメッシュの数。</summary>
    [JSExport]
    public static int BuildWorld(int radius)
    {
        var spawn = _scenario.Terrain.Spawn;
        var center = new WorldPos(spawn.X, spawn.Y, spawn.Z).Chunk;
        _world = new World(_scenario.Blocks);
        for (int cz = -radius - 1; cz <= radius + 1; cz++)
        for (int cx = -radius - 1; cx <= radius + 1; cx++)
            _world.AddChunk(_scenario.Terrain.Generator.Generate(new ChunkPos(center.CX + cx, center.CZ + cz), Scenario.Seed));
        var mesher = new ChunkMesher();
        Meshes.Clear();
        for (int cz = -radius; cz <= radius; cz++)
        for (int cx = -radius; cx <= radius; cx++)
            Meshes.Add(mesher.Build(_world, new ChunkPos(center.CX + cx, center.CZ + cz), _scenario.Blocks));
        _x = spawn.X + 0.5;
        _y = spawn.Y + 1;
        _z = spawn.Z + 0.5;
        return Meshes.Count;
    }

    /// <summary>1 頂点 = float 11 個（位置 3、色 3、UV 2、法線 3）。水は不透明の青で続けて足す。</summary>
    [JSExport]
    public static byte[] Vertices(int i)
    {
        var m = Meshes[i];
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

    [JSExport]
    public static int[] Indices(int i)
    {
        var m = Meshes[i];
        var result = new List<int>(m.Indices);
        result.AddRange(m.TranslucentIndices);
        result.AddRange(m.Water.Indices.Select(x => x + m.Vertices.Count));
        return result.ToArray();
    }

    // ここから下の歩行は試作用。今の移動と当たり判定は Godot 層にあり、Core には無い
    private static double _x, _y, _z, _vy;
    private static bool _onGround;
    private const double Half = 0.3, BodyHeight = 1.8;

    private static bool Solid(int x, int y, int z)
    {
        var id = _world.GetBlock(new WorldPos(x, y, z));
        return id != 0 && !_scenario.Blocks.GetOrMissing(id).Liquid;
    }

    private static bool Blocked(double x, double y, double z)
    {
        for (int bx = (int)Math.Floor(x - Half); bx <= (int)Math.Floor(x + Half); bx++)
        for (int by = (int)Math.Floor(y); by <= (int)Math.Floor(y + BodyHeight); by++)
        for (int bz = (int)Math.Floor(z - Half); bz <= (int)Math.Floor(z + Half); bz++)
            if (Solid(bx, by, bz)) return true;
        return false;
    }

    /// <summary>dx, dz は水平の移動量（ブロック）。戻り値は足元の位置。</summary>
    [JSExport]
    public static double[] Step(double dt, double dx, double dz, bool jump)
    {
        if (jump && _onGround) _vy = 8.5;
        _vy -= 25 * dt;
        double nx = _x + dx;
        if (!Blocked(nx, _y, _z)) _x = nx;
        else if (_onGround && !Blocked(nx, _y + 1.01, _z)) { _x = nx; _y += 1.01; } // 1 段は登る
        double nz = _z + dz;
        if (!Blocked(_x, _y, nz)) _z = nz;
        else if (_onGround && !Blocked(_x, _y + 1.01, nz)) { _z = nz; _y += 1.01; }
        double ny = _y + _vy * dt;
        _onGround = false;
        if (!Blocked(_x, ny, _z)) _y = ny;
        else
        {
            if (_vy < 0) { _onGround = true; _y = Math.Floor(_y); }
            _vy = 0;
        }
        return new[] { _x, _y, _z };
    }
}
