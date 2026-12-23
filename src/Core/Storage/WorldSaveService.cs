namespace SandBox.Core;

/// <summary>チャンクをファイルへ保存・読込する。保存は一時ファイル経由で原子的に行う。</summary>
public class WorldSaveService
{
    private readonly string _rootDir;
    private readonly ChunkSerializer _serializer = new();
    // テスト用: 一時ファイルを開いて全バイトを書いた後、移動の前に呼ばれる。例外を投げて書込失敗を再現できる
    private readonly Action<Stream>? _writeHook;
    // テスト用: 読込でファイルの全バイトを取り出す処理。既定は File.ReadAllBytes
    private readonly Func<string, byte[]> _readFile;

    // 読込時に破損と判定したチャンク。最初の保存の前に元ファイルを退避するために覚えておく
    private readonly HashSet<ChunkPos> _corruptChunks = new();

    // 読込で IO 例外が出て、まだ一度も読めていないチャンク。健全なファイルかもしれないので上書きしない（退避もしない）
    private readonly HashSet<ChunkPos> _unreadableChunks = new();

    public WorldSaveService(string rootDir) : this(rootDir, null, File.ReadAllBytes) { }

    internal WorldSaveService(string rootDir, Action<Stream>? writeHook) : this(rootDir, writeHook, File.ReadAllBytes) { }

    internal WorldSaveService(string rootDir, Action<Stream>? writeHook, Func<string, byte[]> readFile)
    {
        _rootDir = rootDir;
        _writeHook = writeHook;
        _readFile = readFile;
    }

    private string PathOf(ChunkPos pos) => Path.Combine(_rootDir, $"chunk_{pos.CX}_{pos.CZ}.sbch");

    public void SaveChunk(Chunk chunk, BlockRegistry registry)
    {
        var path = PathOf(chunk.Pos);
        if (_unreadableChunks.Contains(chunk.Pos))
        {
            // 読めなかったチャンクは、保存の前に読み直す。まだ読めなければ IOException のまま中止する（記録は残り、上書きしない）
            try { LoadChunk(chunk.Pos, registry); }
            catch (UnauthorizedAccessException e)
            {
                throw new IOException($"チャンク {chunk.Pos} は読めていないため、上書きを中止した。", e);
            }
            // 読めた（健全でも破損でも）ので、上書きの前に元のファイルを退避する。破損なら LoadChunk が既に記録している
            if (File.Exists(path)) _corruptChunks.Add(chunk.Pos);
        }
        Directory.CreateDirectory(_rootDir);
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
            // 破損として読んだチャンクは、上書きの前に元のバイト列を退避する（失敗したら上書きせず中止）
            if (_corruptChunks.Contains(chunk.Pos))
            {
                if (File.Exists(path) && CorruptFileBackup.TryMove(path, DateTime.Now) == null)
                    throw new IOException($"破損したチャンク {chunk.Pos} の退避に失敗したため、上書きを中止した。");
                // ファイルが無くて退避するものが無い場合も、記録は消す（後の健全なファイルを退避しないため）
                _corruptChunks.Remove(chunk.Pos);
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

    /// <summary>
    /// ファイルが無ければ Chunk は null（Corrupt ではない）。破損ファイルは削除しない。
    /// 内容が解析できない場合だけ Corrupt = true。読込時の IO 例外（一時的なロックなど）は破損扱いにせず、そのまま投げる。
    /// </summary>
    public LoadResult LoadChunk(ChunkPos pos, BlockRegistry registry)
    {
        var path = PathOf(pos);
        if (!File.Exists(path))
        {
            _unreadableChunks.Remove(pos);
            return new LoadResult(null, Array.Empty<string>(), false);
        }
        LoadResult result;
        try
        {
            result = _serializer.Deserialize(_readFile(path), pos, registry);
        }
        catch (IOException) { _unreadableChunks.Add(pos); throw; }
        catch (UnauthorizedAccessException) { _unreadableChunks.Add(pos); throw; }
        // 読めた（内容が健全かどうかに関係なく）ので、読めない記録は外す
        _unreadableChunks.Remove(pos);
        if (result.Corrupt) _corruptChunks.Add(pos);
        return result;
    }
}
