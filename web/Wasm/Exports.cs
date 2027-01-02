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

    /// <summary>IndexedDB から読んだ保存のファイルを、<see cref="Start"/> の前に置く。</summary>
    [JSExport]
    public static void RestoreSave(string path, byte[] data) => WebSave.Restore(path, data);

    /// <summary>
    /// 保存を進める。mode は 0 = 1 チャンクだけ（毎フレーム）、1 = 触ったチャンクをすぐ、2 = 全部。
    /// 戻り値は IndexedDB に写すファイル（中身は <see cref="ReadSave"/>）。写せたら <see cref="CommitSave"/> を呼ぶ。
    /// </summary>
    [JSExport]
    public static string[] Save(int mode)
    {
        if (mode == 0 && !_game.SaveStep()) return Array.Empty<string>();
        if (mode == 1) _game.SaveEdited();
        if (mode == 2) _game.SaveAll();
        return WebSave.Changed();
    }

    [JSExport]
    public static byte[] ReadSave(string path) => WebSave.Read(path);

    [JSExport]
    public static void CommitSave() => WebSave.Commit();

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

    /// <summary>左クリック（place = false）と右クリック。yaw・pitch はラジアン。</summary>
    [JSExport]
    public static void Click(bool place, double yaw, double pitch) => _game.Click(place, yaw, pitch);

    [JSExport]
    public static void Pick(double yaw, double pitch) => _game.Pick(yaw, pitch);

    [JSExport]
    public static void Digit(int digit, bool keypad, bool ctrl, bool meta, bool shift, bool alt) =>
        _game.Digit(digit, keypad, ctrl, meta, shift, alt);

    [JSExport]
    public static void Cycle(int delta) => _game.Cycle(delta);

    [JSExport]
    public static void Undo(bool redo) => _game.Undo(redo);

    [JSExport]
    public static string[] TakeMessages() => _game.TakeMessages();

    [JSExport]
    public static string StatLine() => _game.StatLine;

    [JSExport]
    public static int SelectedSlot() => _game.SelectedSlot;

    /// <summary>画面下の枠の名前。</summary>
    [JSExport]
    public static string[] HotbarNames() =>
        _game.HotbarBlocks.Select(id => ItemBarSlots.DisplayName(_scenario.Blocks.Get(id).Name)).ToArray();

    /// <summary>画面下の枠 i の絵（Godot 版のアイテムバーと同じ Core の BlockIcon。64×64 の RGBA）。</summary>
    [JSExport]
    public static byte[] HotbarIcon(int i) =>
        BlockIcon.Rgba(Atlas(), _scenario.Blocks.Get(_game.HotbarBlocks[i]), _scenario.Blocks.ArtTextureNames.ToList());

    /// <summary>動くブロック（ドアなど）の形。1 頂点の並びは <see cref="Vertices"/> と同じ。</summary>
    [JSExport]
    public static byte[] AnimatedVertices()
    {
        var m = _game.BuildAnimated();
        _animatedIndices = m.Indices.ToArray();
        return MeshBytes.Vertices(m);
    }

    private static int[] _animatedIndices = Array.Empty<int>();

    /// <summary>直前の <see cref="AnimatedVertices"/> の添字。</summary>
    [JSExport]
    public static int[] AnimatedIndices() => _animatedIndices;
}
