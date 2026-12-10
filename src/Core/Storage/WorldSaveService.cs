namespace SandBox.Core;

/// <summary>チャンクをファイルへ保存・読込する。保存は一時ファイル経由で原子的に行う。</summary>
public class WorldSaveService
{
    private readonly string _rootDir;
    private readonly ChunkSerializer _serializer = new();
    // テスト用: 一時ファイルを開いて全バイトを書いた後、移動の前に呼ばれる。例外を投げて書込失敗を再現できる
    private readonly Action<Stream>? _writeHook;

    public WorldSaveService(string rootDir) => _rootDir = rootDir;

    internal WorldSaveService(string rootDir, Action<Stream> writeHook) : this(rootDir) =>
        _writeHook = writeHook;

    private string PathOf(ChunkPos pos) => Path.Combine(_rootDir, $"chunk_{pos.CX}_{pos.CZ}.sbch");

    public void SaveChunk(Chunk chunk, BlockRegistry registry)
    {
        Directory.CreateDirectory(_rootDir);
        var path = PathOf(chunk.Pos);
        var tmp = path + ".tmp";
        var bytes = _serializer.Serialize(chunk, registry);
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes);
                _writeHook?.Invoke(fs);
                fs.Flush(true);
            }
            File.Move(tmp, path, overwrite: true);
            chunk.SaveDirty = false;
        }
        catch
        {
            // 失敗時は一時ファイルを消し、元のファイルには触れない
            try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>ファイルが無ければ Chunk は null（Corrupt ではない）。破損ファイルは削除しない。読込時の IO 例外も Corrupt として返す。</summary>
    public LoadResult LoadChunk(ChunkPos pos, BlockRegistry registry)
    {
        var path = PathOf(pos);
        if (!File.Exists(path)) return new LoadResult(null, Array.Empty<string>(), false);
        try
        {
            return _serializer.Deserialize(File.ReadAllBytes(path), pos, registry);
        }
        catch (IOException) { return new LoadResult(null, Array.Empty<string>(), true); }
        catch (UnauthorizedAccessException) { return new LoadResult(null, Array.Empty<string>(), true); }
    }
}
