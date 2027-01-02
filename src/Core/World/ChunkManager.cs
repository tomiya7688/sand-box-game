namespace SandBox.Core;

/// <summary>中心チャンク周辺を読み込み、遠いチャンクを解放する。</summary>
public sealed class ChunkManager
{
    private readonly World _world;
    private readonly IWorldGenerator _generator;
    private readonly long _seed;
    private int _loadRadius;
    private readonly WorldSaveService? _save;
    private readonly BlockRegistry _registry;
    // 前回の SaveDirtyChunks が最後に扱ったチャンク（次回はその次から巡回する。#327）
    private ChunkPos? _saveCursor;
    // 生成に失敗して空にした位置。このセッションでは生成をやり直さない（#230）
    private readonly HashSet<ChunkPos> _generateFailed = new();
    // 保存の失敗を通知済みの位置（#371）
    private readonly HashSet<ChunkPos> _saveFailureReported = new();
    // 解放前の保存が連続で失敗した回数（位置ごと）。上限に達したら保存を試さず、読み込んだまま残す
    private readonly Dictionary<ChunkPos, int> _unloadSaveStreak = new();

    /// <summary>
    /// save を渡すと、解放する前に SaveDirty のチャンクを保存する（R36）。
    /// registry を省略した場合は world.Registry を使う。save を省略した場合は保存せずに解放する。
    /// </summary>
    public ChunkManager(World world, IWorldGenerator generator, long seed, int loadRadius = 8,
        WorldSaveService? save = null, BlockRegistry? registry = null)
    {
        if (loadRadius < 0) throw new ArgumentOutOfRangeException(nameof(loadRadius));
        _world = world;
        _generator = generator;
        _seed = seed;
        _loadRadius = loadRadius;
        _save = save;
        _registry = registry ?? world.Registry;
    }

    /// <summary>
    /// 読み込み半径（チャンク数）。変更は次の Update から反映される。縮めた場合は、新しい半径の外にある
    /// チャンクが次の Update で解放される（編集済みなら従来どおり解放前に保存する）。負の値は設定できない。
    /// </summary>
    public int LoadRadius
    {
        get => _loadRadius;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            _loadRadius = value;
        }
    }

    /// <summary>
    /// チャンクを World から外す直前に呼ばれる。保存に失敗して読み込みを続けるチャンクについては呼ばれない。
    /// </summary>
    public event Action<Chunk>? OnUnloading;

    /// <summary>
    /// 生成器が例外を投げ、そのチャンクを空にしたときに一度だけ呼ばれる。呼び出し側が警告をログへ出す。
    /// </summary>
    public event Action<ChunkPos, Exception>? OnGenerateFailed;

    /// <summary>
    /// 保存はできたが、形式で保存できない状態を捨てたときに警告 1 件ごとに呼ばれる。呼び出し側がログへ出す（#142）。
    /// </summary>
    public event Action<string>? OnSaveWarning;

    /// <summary>
    /// チャンクの保存が例外で失敗したときに呼ばれる（#371）。解放前の保存は毎フレーム再試行されるため、
    /// 同じ位置の通知は最初の1回だけで、保存に成功するまで重ねない。戻り値の位置一覧だけでは原因が分からないため、
    /// 位置と例外を渡す。呼び出し側が原因を画面かログへ出す。
    /// </summary>
    public event Action<ChunkPos, Exception>? OnSaveFailed;

    /// <summary>
    /// 中心の半径内のチャンクが全部読み込まれ、メッシュも作り終えたか（操作できる状態。起動の警告を消す時期。#228）。
    /// </summary>
    public bool IsAreaReady(ChunkPos center)
    {
        for (int dz = -LoadRadius; dz <= LoadRadius; dz++)
        for (int dx = -LoadRadius; dx <= LoadRadius; dx++)
        {
            var chunk = _world.GetChunk(new ChunkPos(center.CX + dx, center.CZ + dz));
            if (chunk is null || chunk.MeshDirty) return false;
        }
        return true;
    }

    /// <summary>
    /// 半径内のチャンクを読み込み、半径外のチャンクを解放する。
    /// 解放前の保存で I/O 例外が起きたチャンクは、データを失わないよう
    /// 読み込んだまま残し（SaveDirty も残る）、その位置を一覧で返す（空なら全て成功）。次回の Update で再試行する。
    /// </summary>
    public IReadOnlyList<ChunkPos> Update(ChunkPos center, int maxGeneratePerFrame)
    {
        ForgetUnloadedSaveFailures();
        // 半径内の未読み込みチャンクを、中心に近い順に予算の範囲で生成する
        var missing = new List<ChunkPos>();
        for (int dz = -LoadRadius; dz <= LoadRadius; dz++)
        for (int dx = -LoadRadius; dx <= LoadRadius; dx++)
        {
            var p = new ChunkPos(center.CX + dx, center.CZ + dz);
            if (_world.GetChunk(p) is null) missing.Add(p);
        }
        missing.Sort((a, b) => DistSq(a, center).CompareTo(DistSq(b, center)));

        int budget = Math.Max(0, maxGeneratePerFrame);
        for (int i = 0; i < missing.Count && i < budget; i++)
            _world.AddChunk(GenerateOrEmpty(missing[i]));

        // 半径外のチャンクを解放する（走査中に変更しないよう先に集める）
        var toUnload = new List<Chunk>();
        foreach (var c in _world.LoadedChunks)
            if (Math.Abs(c.Pos.CX - center.CX) > LoadRadius || Math.Abs(c.Pos.CZ - center.CZ) > LoadRadius)
                toUnload.Add(c);
        var failed = new List<ChunkPos>();
        foreach (var c in toUnload)
        {
            // 編集済みのチャンクは解放前に保存する。失敗したら解放しない
            if (_save != null && c.SaveDirty)
            {
                // 連続失敗が上限に達したチャンクは、もう保存を試さない（毎フレーム無制限に再試行しない）。読み込んだまま残す
                if (_unloadSaveStreak.TryGetValue(c.Pos, out int streak) && streak >= AutosaveRunner.DefaultMaxConsecutiveFailures)
                {
                    failed.Add(c.Pos);
                    continue;
                }
                // 保存の I/O 例外だけ、そのチャンクを失敗として扱う（SaveDirty は残る）。それ以外はバグなので伝える（#371）
                IReadOnlyList<string> warnings;
                try { warnings = _save.SaveChunk(c, _registry); }
                catch (Exception e) when (IsSaveIoException(e))
                {
                    failed.Add(c.Pos);
                    _unloadSaveStreak[c.Pos] = streak + 1;
                    ReportSaveFailure(c.Pos, e);
                    continue;
                }
                foreach (var w in warnings) OnSaveWarning?.Invoke(w);
                // 保存できたら、次の読み込みはファイルから行えるので生成器を呼んでよい
                _generateFailed.Remove(c.Pos);
                _saveFailureReported.Remove(c.Pos);
                _unloadSaveStreak.Remove(c.Pos);
            }
            OnUnloading?.Invoke(c);
            _world.RemoveChunk(c.Pos);
        }
        return failed;
    }

    /// <summary>
    /// SaveDirty のチャンクを保存する。成功したチャンクだけ SaveDirty が下りる。
    /// 保存で IOException / UnauthorizedAccessException が起きたチャンクは SaveDirty を残したまま
    /// 次のチャンクへ進み、失敗したチャンクの位置を一覧で返す（空なら全て成功）。ゲームは落とさない。
    /// maxChunks で1回の保存数を制限できる（残りは次回に持ち越す）。省略時は全件。
    /// </summary>
    public IReadOnlyList<ChunkPos> SaveDirtyChunks(WorldSaveService save, BlockRegistry registry, int maxChunks = int.MaxValue)
    {
        var failed = new List<ChunkPos>();
        ForgetUnloadedSaveFailures();
        // 走査中の変更を避けるため、対象を先に集める。並びは座標順に固定し、前回の保存が最後に扱った
        // チャンクの次から巡回する（先頭だけを毎回保存すると、常に dirty なチャンクが後ろを飢えさせる。#327）
        var dirty = _world.LoadedChunks.Where(c => c.SaveDirty)
            .OrderBy(c => c.Pos.CZ).ThenBy(c => c.Pos.CX).ToList();
        int start = 0;
        if (_saveCursor is ChunkPos last)
        {
            int next = dirty.FindIndex(c => c.Pos.CZ > last.CZ || (c.Pos.CZ == last.CZ && c.Pos.CX > last.CX));
            start = next < 0 ? 0 : next;
        }
        var targets = new List<Chunk>();
        for (int i = 0; i < dirty.Count && targets.Count < maxChunks; i++)
            targets.Add(dirty[(start + i) % dirty.Count]);
        if (targets.Count > 0) _saveCursor = targets[^1].Pos;
        foreach (var c in targets)
        {
            // I/O 例外だけ、そのチャンクを失敗として次へ進む（SaveDirty は残る）。それ以外はバグなので伝える（#371）
            IReadOnlyList<string> warnings;
            try { warnings = save.SaveChunk(c, registry); }
            catch (Exception e) when (IsSaveIoException(e)) { failed.Add(c.Pos); ReportSaveFailure(c.Pos, e); continue; }
            _generateFailed.Remove(c.Pos);
            _saveFailureReported.Remove(c.Pos);
            _unloadSaveStreak.Remove(c.Pos);
            foreach (var w in warnings) OnSaveWarning?.Invoke(w);
        }
        return failed;
    }

    // 保存で想定される失敗だけを、チャンク単位の失敗として扱う（#371）。
    // ディスクや権限の I/O 例外と、ChunkSerializer が形式で保存できない内容を拒否する ChunkNotSavableException（#445, #491）。
    // それ以外（ArgumentOutOfRange、ArgumentNull、InvalidOperation、NullReference など）はバグなので握りつぶさず呼び出し側へ伝える。
    internal static bool IsSaveIoException(Exception e) =>
        e is IOException or UnauthorizedAccessException or ChunkNotSavableException;

    private void ReportSaveFailure(ChunkPos pos, Exception e)
    {
        if (_saveFailureReported.Add(pos)) OnSaveFailed?.Invoke(pos, e);
    }

    // World から外れた位置の通知記録を捨てる。残すと、同じ位置を読み直して次に起きた本物の失敗が通知されない（#371）。
    // 連続失敗の記録は、外れた位置と、もう保存すべきものが無い（清潔な）チャンクから消す。
    // 清潔なチャンクは AutosaveRunner などで保存されていることがあり、残すと次の編集の解放前保存を飛ばしてしまう
    private void ForgetUnloadedSaveFailures()
    {
        _saveFailureReported.RemoveWhere(p => _world.GetChunk(p) is null);
        if (_unloadSaveStreak.Count == 0) return;
        foreach (var p in _unloadSaveStreak.Keys.ToList())
            if (_world.GetChunk(p) is not { } c || !c.SaveDirty)
                _unloadSaveStreak.Remove(p);
    }

    private Chunk GenerateOrEmpty(ChunkPos pos)
    {
        if (_generateFailed.Contains(pos)) return new Chunk(pos);
        try { return _generator.Generate(pos, _seed); }
        catch (Exception e)
        {
            // 毎フレーム同じ例外で読み込み全体が止まらないよう、空のチャンクにする（#230）
            _generateFailed.Add(pos);
            OnGenerateFailed?.Invoke(pos, e);
            return new Chunk(pos);
        }
    }

    private static long DistSq(ChunkPos a, ChunkPos b)
    {
        long dx = a.CX - b.CX, dz = a.CZ - b.CZ;
        return dx * dx + dz * dz;
    }
}
