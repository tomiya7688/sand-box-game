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
    // 開いたドアなどの動き（Godot 版の Main と同じ組み立て。#534）
    private static readonly Dictionary<ushort, BehaviorDefinition> BehaviorByBlock = new();
    private static readonly ActiveBehaviorSet Active = new();
    private static BehaviorEngine _engine = null!;
    private static BlockCollision _collision = null!;
    private static double _tickSeconds;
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
        for (int id = 0; id < _scenario.Blocks.Count; id++)
        {
            var def = _scenario.Blocks.Get((ushort)id);
            if (def.Behavior is { } bh && _scenario.Behaviors.TryGet(bh, out var bd)) BehaviorByBlock[(ushort)id] = bd;
        }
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
        // チャンクを足す前に動きを結び付ける（Godot 版の Main と同じ順）
        _world.BindBehaviors(BehaviorByBlock, Active);
        _engine = new BehaviorEngine(_world, BehaviorByBlock, Active, Scenario.Seed, _scenario.Items, _scenario.Loader.Recipes);
        _collision = new BlockCollision(_world, PoseAt);
        for (int cz = -radius - 1; cz <= radius + 1; cz++)
        for (int cx = -radius - 1; cx <= radius + 1; cx++)
            _world.AddChunk(_scenario.Terrain.Generator.Generate(new ChunkPos(center.CX + cx, center.CZ + cz), Scenario.Seed));
        var mesher = new ChunkMesher();
        Meshes.Clear();
        for (int cz = -radius; cz <= radius; cz++)
        for (int cx = -radius; cx <= radius; cx++)
            Meshes.Add(mesher.Build(_world, new ChunkPos(center.CX + cx, center.CZ + cz), _scenario.Blocks));
        // 開始位置は Godot 版の新しいワールド（Main）と同じ
        _position = new Vec3(spawn.X + 0.5f, spawn.Y + 3, spawn.Z + 0.5f);
        _tickSeconds = 0;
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

    // 移動は Godot 版と同じ Core の規則（PlayerMotion）。位置は目の位置
    private static Vec3 _position;
    private static readonly MovementKeys Keys = new();
    private static readonly PlayerMotion Motion = new();

    /// <summary>移動キーが押された瞬間。key は MoveKey の順番（ジャンプと 2 回押しの判定に使う）。</summary>
    [JSExport]
    public static void Press(int key) => Motion.Press((MoveKey)key);

    /// <summary>yaw はラジアン。残りは移動キーが押されているか。戻り値は目の位置。</summary>
    [JSExport]
    public static double[] Step(double dt, double yaw,
        bool forward, bool back, bool left, bool right, bool up, bool down, bool sprint)
    {
        Keys.Set(MoveKey.Forward, forward);
        Keys.Set(MoveKey.Back, back);
        Keys.Set(MoveKey.Left, left);
        Keys.Set(MoveKey.Right, right);
        Keys.Set(MoveKey.Up, up);
        Keys.Set(MoveKey.Down, down);
        Keys.Set(MoveKey.Sprint, sprint);
        // 動きの定義（開いたドアなど）は 1/20 秒の刻みで進める（Godot 版の TickScheduler と同じ速さ）
        _tickSeconds += dt;
        while (_tickSeconds >= PlayerMotion.TickSeconds) { _tickSeconds -= PlayerMotion.TickSeconds; _engine.Tick(); }
        _position = Motion.Update(_collision, _position, dt, (float)yaw, Keys);
        return new double[] { _position.X, _position.Y, _position.Z };
    }

    [JSExport]
    public static bool Flying() => Motion.Flying;

    /// <summary>前回の呼び出し以降の着地で受けた落下ダメージ（#479。ブラウザ版の体力の表示はまだ無い）。</summary>
    [JSExport]
    public static int TakeFallDamage() => Motion.TakeFallDamage();

    // 開いたドアの姿勢（Godot 版の PlayerController.AnimationPoseAt と同じ）
    private static (AnimationDefinition, float)? PoseAt(WorldPos p) =>
        _engine.CurrentPlayback(p) is { } playback && _scenario.Animations.TryGet(playback.AnimationId, out var def)
            ? (def, playback.StartSeconds) : null;

    /// <summary>
    /// 見ている方向（yaw・pitch はラジアン）で手の届く最初のブロックを右クリックと同じく操作する（ドアの開閉など）。
    /// 操作できたら true。最初のブロックが操作できなければ、その先は見ない。
    /// </summary>
    [JSExport]
    public static bool InteractLooked(double yaw, double pitch)
    {
        double cp = Math.Cos(pitch);
        double dx = -Math.Sin(yaw) * cp, dy = Math.Sin(pitch), dz = -Math.Cos(yaw) * cp;
        for (double t = 0; t <= PlayerMotion.Reach; t += 0.05)
        {
            var p = new WorldPos((int)Math.Floor(_position.X + dx * t), (int)Math.Floor(_position.Y + dy * t), (int)Math.Floor(_position.Z + dz * t));
            if (_world.GetChunk(p.Chunk) is null) return false;
            var id = _world.GetBlock(p);
            if (id == PlaceableSlots.AirId) continue;
            if (!_engine.AcceptsInteract(id)) return false;
            _engine.Interact(p);
            return true;
        }
        return false;
    }
}
