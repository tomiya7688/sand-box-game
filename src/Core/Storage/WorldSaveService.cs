using System.Globalization;
using System.Text.RegularExpressions;

namespace SandBox.Core;

/// <summary>チャンクをファイルへ保存・読み込みする。保存は一時ファイル経由で原子的に行う。保存と読み込みは 1 つずつ実行する。</summary>
public class WorldSaveService
{
    private readonly string _rootDir;
    // 下の記録（_backupBytes・_unreadableChunks）とファイルの操作を、保存と読み込みで 1 つずつにする（#71）
    private readonly object _gate = new();
    private readonly ChunkSerializer _serializer = new();
    // テスト用: 一時ファイルを開いて全バイトを書いた後、移動の前に呼ばれる。例外を投げて書込失敗を再現できる
    private readonly Action<Stream>? _writeHook;
    // テスト用: 読み込みでファイルの全バイトを取り出す処理。既定は File.ReadAllBytes
    private readonly Func<string, byte[]> _readFile;
    // テスト用: 退避名に使う時刻。既定は現在時刻
    private readonly Func<DateTime> _now;

    // 上書きの前に退避が必要なチャンクと、退避する元のバイト列。
    // 正式な名前への移動（置き換え）が成功すると元のファイルは消えるため、読み込み時のバイト列を覚えておき、移動の後で書き出す
    private readonly Dictionary<ChunkPos, byte[]> _backupBytes = new();

    // 読み込みで IO 例外が出て、まだ一度も読めていないチャンク。健全なファイルかもしれないので上書きしない（退避もしない）
    private readonly HashSet<ChunkPos> _unreadableChunks = new();

    // この保存が作る一時ファイルの名前（chunk_X_Z.sbch.<32 桁の16進>.tmp）
    private static readonly Regex TempFileName = new(@"^chunk_-?[0-9]+_-?[0-9]+\.sbch\.[0-9a-f]{32}\.tmp\z", RegexOptions.Compiled);
    private bool _staleTempsRemoved;

    public WorldSaveService(string rootDir) : this(rootDir, null, File.ReadAllBytes) { }

    internal WorldSaveService(string rootDir, Action<Stream>? writeHook) : this(rootDir, writeHook, File.ReadAllBytes) { }

    internal WorldSaveService(string rootDir, Action<Stream>? writeHook, Func<string, byte[]> readFile)
        : this(rootDir, writeHook, readFile, () => DateTime.Now) { }

    internal WorldSaveService(string rootDir, Action<Stream>? writeHook, Func<string, byte[]> readFile, Func<DateTime> now)
    {
        _rootDir = rootDir;
        _writeHook = writeHook;
        _readFile = readFile;
        _now = now;
    }

    /// <summary>null でなければ、このサービスはチャンクを一切書かない。値は画面に出す理由（#396）。</summary>
    public string? SaveRefusedReason { get; set; }

    private string PathOf(ChunkPos pos) => Path.Combine(_rootDir, $"chunk_{pos.CX}_{pos.CZ}.sbch");

    /// <summary>チャンクのファイルのパス（保存の失敗を画面に出すときに使う。#228）。</summary>
    public string FilePathOf(ChunkPos pos) => PathOf(pos);

    /// <summary>
    /// チャンクを保存する。返り値は、保存できずに捨てた状態の警告（無ければ空）。保存の失敗は例外で知らせる。
    /// </summary>
    public IReadOnlyList<string> SaveChunk(Chunk chunk, BlockRegistry registry)
    {
        lock (_gate) return SaveChunkLocked(chunk, registry);
    }

    private IReadOnlyList<string> SaveChunkLocked(Chunk chunk, BlockRegistry registry)
    {
        if (SaveRefusedReason != null) throw new IOException(SaveRefusedReason);
        var path = PathOf(chunk.Pos);
        if (chunk.ReadOnly)
            throw new IOException($"チャンク {chunk.Pos} はファイルを読めなかったため読み取り専用。保存しない（ファイルは変更していない）。");
        if (_unreadableChunks.Contains(chunk.Pos))
        {
            // 読めなかったチャンクは、保存の前に読み直す。まだ読めなければ IOException のまま中止する（記録は残り、上書きしない）
            try
            {
                var loaded = LoadChunkCore(chunk.Pos, registry, out var raw);
                // 読めた健全なファイルは、メモリ上の（生成地形の）チャンクとは別物。保存済みの編集が入っているので、
                // 上書きも退避もせず中止する。記録は残し、次の保存でも同じ判定を行う（#143 / #330）
                if (raw != null && !loaded.Corrupt)
                {
                    _unreadableChunks.Add(chunk.Pos);
                    throw new IOException($"チャンク {chunk.Pos} は読み込みに失敗していたが、ファイルは健全に読めるようになったため、上書きを中止した（ファイルは変更していない）。");
                }
                // 破損（LoadChunkCore が退避用のバイト列を覚えている）またはファイル無し（上書きする元が無い）の場合は、そのまま保存する
            }
            catch (UnauthorizedAccessException e)
            {
                throw new IOException($"チャンク {chunk.Pos} は読めていないため、上書きを中止した。", e);
            }
        }
        Directory.CreateDirectory(_rootDir);
        RemoveStaleTemps();
        // 一時ファイル名は保存ごとに一意にする（同じチャンクの同時保存が互いの一時ファイルを壊さないように）。正式な名前は変えない
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var warnings = new List<string>();
        var bytes = _serializer.Serialize(chunk, registry, warnings);
        // 退避の順序: 元のバイト列の退避を、正式な名前を上書きする移動より前に確実に書き終える。
        // 退避が書けなければ正式なファイルには触れず、保存を中止する。
        string? backupPath = null;
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes);
                _writeHook?.Invoke(fs);
                fs.Flush(true);
            }
            if (_backupBytes.TryGetValue(chunk.Pos, out var old) && File.Exists(path))
            {
                backupPath = WriteBackup(path, old, _now());
                if (backupPath == null)
                    throw new IOException($"破損したチャンク {chunk.Pos} の退避に失敗したため、上書きを中止した。正式なファイルは変更していない。");
                warnings.Add($"破損したチャンク {chunk.Pos} の元のファイルを {backupPath} に退避してから上書きした。");
            }
            // 退避が済んでから、新しいファイルを正式な名前へ移す（置き換え）
            try
            {
                File.Move(tmp, path, overwrite: true);
            }
            catch
            {
                // 移動に失敗したら、書いた退避ファイルの残りは消す（正式なファイルは残す）
                if (backupPath != null) TryDeleteQuietly(backupPath);
                throw;
            }
            chunk.SaveDirty = false;
            _backupBytes.Remove(chunk.Pos);
            return warnings;
        }
        catch
        {
            // 失敗時は一時ファイルを消し、元のファイルには触れない
            TryDeleteQuietly(tmp);
            throw;
        }
    }

    // 前の起動が保存の途中で止まって残した一時ファイルを消す（#93）。保存のたびにフォルダを列挙しないよう、最初の保存で 1 回だけ。
    // このサービスはまだ一時ファイルを作っていないので、作成中のものは消さない。掃除の失敗は保存を止めない。
    private void RemoveStaleTemps()
    {
        if (_staleTempsRemoved) return;
        _staleTempsRemoved = true;
        try
        {
            foreach (var file in Directory.EnumerateFiles(_rootDir))
                if (TempFileName.IsMatch(Path.GetFileName(file))) TryDeleteQuietly(file);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void TryDeleteQuietly(string file)
    {
        try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>
    /// ファイルが無ければ Chunk は null（Corrupt ではない）。破損ファイルは削除しない。
    /// 内容が解析できない場合だけ Corrupt = true。読み込み時の IO 例外（一時的なロックなど）は破損扱いにせず、そのまま投げる。
    /// </summary>
    public LoadResult LoadChunk(ChunkPos pos, BlockRegistry registry)
    {
        lock (_gate) return LoadChunkCore(pos, registry, out _);
    }

    // raw には読んだバイト列を入れる（ファイルが無い・読めない場合は null）
    private LoadResult LoadChunkCore(ChunkPos pos, BlockRegistry registry, out byte[]? raw)
    {
        raw = null;
        var path = PathOf(pos);
        if (!File.Exists(path))
        {
            _unreadableChunks.Remove(pos);
            return new LoadResult(null, Array.Empty<string>(), false);
        }
        LoadResult result;
        try
        {
            raw = _readFile(path);
            result = _serializer.Deserialize(raw, pos, registry);
        }
        catch (IOException) { _unreadableChunks.Add(pos); throw; }
        catch (UnauthorizedAccessException) { _unreadableChunks.Add(pos); throw; }
        // 読めた（内容が健全かどうかに関係なく）ので、読めない記録は外す
        _unreadableChunks.Remove(pos);
        if (result.Corrupt && raw != null) _backupBytes[pos] = raw;
        return result;
    }

    // path.corrupt-yyyyMMddHHmmss（重複時は -n）へ bytes を書く。失敗したら null。
    // 書きかけの退避ファイルは消す（#142 項目 3）。作れなかったときは、ほかの退避ファイルに触れないよう消さない。
    private string? WriteBackup(string path, byte[] bytes, DateTime now)
    {
        var baseName = path + ".corrupt-" + now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        string? target = null;
        bool created = false;
        try
        {
            target = baseName;
            for (int n = 1; File.Exists(target); n++) target = $"{baseName}-{n}";
            using (var fs = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                fs.Write(bytes);
                _writeHook?.Invoke(fs);
                fs.Flush(true);
            }
            return target;
        }
        catch (IOException)
        {
            if (created) TryDeleteQuietly(target!);
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            if (created) TryDeleteQuietly(target!);
            return null;
        }
    }
}
