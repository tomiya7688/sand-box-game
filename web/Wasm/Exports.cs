using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.Web;

/// <summary>
/// JS から呼ぶ入口（#532）。Web Worker（wwwroot/worker.js）が呼ぶ。描画と入力は画面側の JS、規則は src/Core。
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class Exports
{
    private const string ModsRoot = "/mods";
    private static Scenario _scenario = null!;
    private static WebGame _game = null!;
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
            var path = "/bench-save/world.json";
            Directory.CreateDirectory("/bench-save");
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

    /// <summary>ワールドを開く。meshRadius は描くチャンクの半径。</summary>
    [JSExport]
    public static void Start(int meshRadius) => _game = new WebGame(_scenario, meshRadius);

    /// <summary>移動キーが押された瞬間。key は MoveKey の順番（ジャンプと 2 回押しの判定に使う）。</summary>
    [JSExport]
    public static void Press(int key) => _game.Motion.Press((MoveKey)key);

    /// <summary>
    /// 時間を dt 秒進める。yaw はラジアン、keys は MoveKey の順のビット。
    /// 戻り値は目の位置 x, y, z と、飛行中なら 1。
    /// </summary>
    [JSExport]
    public static double[] Step(double dt, double yaw, int keys)
    {
        _game.Step(dt, yaw, keys);
        var p = _game.Position;
        return new double[] { p.X, p.Y, p.Z, _game.Motion.Flying ? 1 : 0 };
    }

    /// <summary>
    /// 生成かメッシュを 1 チャンクぶん進める。戻り値は 0 = することが無い、1 = 進めた、2 = メッシュができた
    /// （<see cref="MeshChunk"/>・<see cref="Vertices"/>・<see cref="Indices"/> で取り出す）。
    /// </summary>
    [JSExport]
    public static int Work() => _game.Work();

    [JSExport]
    public static int[] MeshChunk() => new[] { _game.LastMeshPos.CX, _game.LastMeshPos.CZ };

    /// <summary>1 頂点 = float 11 個（位置 3、色 3、UV 2、法線 3）。水は不透明の青で続けて足す。</summary>
    [JSExport]
    public static byte[] Vertices() => MeshBytes.Vertices(_game.LastMesh!);

    [JSExport]
    public static int[] Indices() => MeshBytes.Indices(_game.LastMesh!);

    /// <summary>描く範囲から出たチャンク（cx, cz の組）。画面側はそのメッシュを捨てる。</summary>
    [JSExport]
    public static int[] TakeDropped() => _game.TakeDropped();

    /// <summary>見ている方向（yaw・pitch はラジアン）の操作できるブロックを操作する（ドアの開閉など）。</summary>
    [JSExport]
    public static bool InteractLooked(double yaw, double pitch) => _game.InteractLooked(yaw, pitch);
}
