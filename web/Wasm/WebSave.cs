using SandBox.Core;

namespace SandBox.Web;

/// <summary>
/// ワールドの保存（#532）。ファイルの形式と保存の決まりは Godot 版と同じ Core のものを使う。
/// ファイルはブラウザのメモリ上のフォルダに書き、画面側（worker.js）が IndexedDB に写す。
/// </summary>
internal sealed class WebSave
{
    public const string Root = "/save";
    public static readonly string WorldDir = Path.Combine(Root, "world");

    public WorldSaveService Chunks { get; } = new(WorldDir);
    public string InfoPath { get; } = Path.Combine(WorldDir, "world.json");
    public string ContainersPath { get; } = Path.Combine(WorldDir, ContainerFile.FileName);
    public WorldInfoLoadResult Loaded { get; }
    public ContainerFile.LoadResult Containers { get; }

    // 前に IndexedDB へ写した内容（相対パス → 内容のハッシュ）
    private static readonly Dictionary<string, ulong> Synced = new();
    private static readonly Dictionary<string, ulong> Pending = new();

    public WebSave()
    {
        Directory.CreateDirectory(WorldDir);
        Loaded = WorldInfoStore.Load(InfoPath);
        Chunks.SaveRefusedReason = Loaded.ChunkSaveRefusedReason;
        Containers = ContainerFile.Load(ContainersPath);
    }

    /// <summary>IndexedDB から読んだファイルを、読み込みの前に置く。</summary>
    public static void Restore(string relativePath, byte[] data)
    {
        var full = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, data);
        Synced[relativePath] = Hash(data);
    }

    /// <summary>前に写してから中身が変わったファイル（相対パス）。写せたら <see cref="Commit"/> を呼ぶ。</summary>
    public static string[] Changed()
    {
        Pending.Clear();
        if (!Directory.Exists(Root)) return Array.Empty<string>();
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".tmp", StringComparison.Ordinal)) continue;
            var relative = Path.GetRelativePath(Root, file);
            var hash = Hash(File.ReadAllBytes(file));
            if (!Synced.TryGetValue(relative, out var old) || old != hash) Pending[relative] = hash;
        }
        return Pending.Keys.ToArray();
    }

    public static byte[] Read(string relativePath) => File.ReadAllBytes(Path.Combine(Root, relativePath));

    public static void Commit()
    {
        foreach (var (path, hash) in Pending) Synced[path] = hash;
        Pending.Clear();
    }

    // FNV-1a
    private static ulong Hash(byte[] data)
    {
        ulong h = 0xCBF29CE484222325UL;
        foreach (var b in data) h = unchecked((h ^ b) * 0x100000001B3UL);
        return h;
    }
}
