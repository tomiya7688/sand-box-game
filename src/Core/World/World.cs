namespace SandBox.Core;

/// <summary>読み込み済みチャンクを管理し、ブロックの読み書きを提供する。</summary>
public sealed class World
{
    private readonly Dictionary<ChunkPos, Chunk> _chunks = new();

    public World(BlockRegistry registry) => Registry = registry;

    public BlockRegistry Registry { get; }

    /// <summary>元に戻す記録。null なら記録しない。単位が開いている間の SetBlock だけが記録される。</summary>
    public UndoJournal? Journal { get; set; }

    /// <summary>
    /// 底（y=0）の保護。有効なら、空気でない y=0 のマスは SetBlock と MoveBlocks から動かせない。既定は無効。
    /// 取り消しとやり直し（RestoreCell）だけはこの保護を飛ばす。
    /// </summary>
    public bool ProtectFloor { get; set; }

    /// <summary>底の保護が有効で、p が y=0 の空気でないマスなら true。</summary>
    public bool IsFloorLocked(WorldPos p) => ProtectFloor && p.Y == 0 && GetBlock(p) != 0;

    /// <summary>p にある空気でないブロックが unbreakable（壊せない）なら true。壊す操作はここで拒否される（Issue #68）。</summary>
    public bool IsUnbreakable(WorldPos p)
    {
        ushort id = GetBlock(p);
        return id != 0 && Registry.GetOrMissing(id).Unbreakable;
    }

    private IReadOnlyDictionary<ushort, BehaviorDefinition>? _behaviorByBlock;
    private ActiveBehaviorSet? _active;

    /// <summary>
    /// 動きの定義と有効位置の集合を World の外から渡す。以後 SetBlock が登録と状態の初期化・破棄を行う。
    /// SetBlock が唯一の編集経路なので、ここで一元管理する。
    /// </summary>
    public void BindBehaviors(IReadOnlyDictionary<ushort, BehaviorDefinition> behaviorByBlock, ActiveBehaviorSet active)
    {
        _behaviorByBlock = behaviorByBlock ?? throw new ArgumentNullException(nameof(behaviorByBlock));
        _active = active ?? throw new ArgumentNullException(nameof(active));
        Watch(active);
        _capacityById = behaviorByBlock
            .Where(kv => kv.Value.ContainerCapacity is not null)
            .ToDictionary(kv => kv.Key, kv => kv.Value.ContainerCapacity!.Value);
    }

    // 容器のブロック ID → 容量（行動定義の container.capacity）。BindBehaviors で作る
    private IReadOnlyDictionary<ushort, int> _capacityById = new Dictionary<ushort, int>();

    /// <summary>容器の中身（世界ごと。chests.json に保存する）。読み込み時に差し替えてよい。</summary>
    public ContainerStore Containers { get; set; } = new();

    /// <summary>その位置のブロックが容器なら、その容量。容器でなければ null。</summary>
    public int? ContainerCapacityAt(WorldPos p) =>
        _capacityById.TryGetValue(GetBlock(p), out var c) ? c : null;

    // 光るブロックの位置（チャンクごと）。メモリだけに持つ索引で、保存形式には含めない（#70）
    private readonly Dictionary<ChunkPos, HashSet<WorldPos>> _lights = new();

    /// <summary>pos とその周り 8 チャンクにある、光るブロックの位置。光は 15 マスまでなので、pos の面に届くのはこの範囲だけ。</summary>
    public IEnumerable<WorldPos> LightSourcesAround(ChunkPos pos)
    {
        for (int dx = -1; dx <= 1; dx++)
        for (int dz = -1; dz <= 1; dz++)
        {
            if (!_lights.TryGetValue(new ChunkPos(pos.CX + dx, pos.CZ + dz), out var set)) continue;
            foreach (var p in set) yield return p;
        }
    }

    public IEnumerable<Chunk> LoadedChunks => _chunks.Values;

    public Chunk? GetChunk(ChunkPos pos)
    {
        // 同じチャンクを続けて引くことが多い（当たり判定・メッシュ・動き）ので、直前の 1 つを覚える
        if (_last is { } last && last.Pos.CX == pos.CX && last.Pos.CZ == pos.CZ) return last;
        if (!_chunks.TryGetValue(pos, out var c)) return null;
        return _last = c;
    }

    private Chunk? _last;

    /// <summary>
    /// p を含むチャンクの面（メッシュ）が作り直し済みか。読み込まれていないチャンクは作り直す対象が無いので済みとする。
    /// 動くブロックの描画ノードは、静的メッシュが追いつくまで生成・解放を待つ（#197）。
    /// </summary>
    public bool IsMeshSettledAt(WorldPos p) => GetChunk(p.Chunk) is not { MeshDirty: true };

    public void AddChunk(Chunk chunk)
    {
        // 既存のチャンクを黙って置き換えると、保存されていない変更と動きの登録が失われる（#277）
        if (_chunks.ContainsKey(chunk.Pos))
            throw new InvalidOperationException($"チャンク ({chunk.Pos.CX}, {chunk.Pos.CZ}) は既に読み込まれている。");
        _chunks[chunk.Pos] = chunk;
        RegisterBehaviors(chunk);
        RegisterLights(chunk);
        chunk.Changed = WakeAround;
        chunk.SelfChanged = WakeSelf;
        WakeBorders(chunk.Pos);
        // 隣のチャンクの接続（塀の腕など）は、このチャンクの中身で変わりうるので再メッシュ対象にする
        var pos = chunk.Pos;
        MarkMeshDirty(new ChunkPos(pos.CX - 1, pos.CZ));
        MarkMeshDirty(new ChunkPos(pos.CX + 1, pos.CZ));
        MarkMeshDirty(new ChunkPos(pos.CX, pos.CZ - 1));
        MarkMeshDirty(new ChunkPos(pos.CX, pos.CZ + 1));
        // AO は斜めの隣のブロックも読むので、斜めの 4 つも対象にする
        MarkMeshDirty(new ChunkPos(pos.CX - 1, pos.CZ - 1));
        MarkMeshDirty(new ChunkPos(pos.CX + 1, pos.CZ - 1));
        MarkMeshDirty(new ChunkPos(pos.CX - 1, pos.CZ + 1));
        MarkMeshDirty(new ChunkPos(pos.CX + 1, pos.CZ + 1));
    }

    /// <summary>
    /// 追加されたチャンク内の動きを持つブロックを有効集合に登録する。
    /// 保存済みの状態があれば保持し、無い位置だけ初期状態を作る。生成経路と読み込み経路の両方がここを通る。
    /// </summary>
    private void RegisterBehaviors(Chunk chunk)
    {
        if (_active is null || _behaviorByBlock is null) return;
        var origin = chunk.Pos.ToWorldOrigin();
        // 動きを持たないブロックの位置に残った保存済み状態（mod の削除など）は捨てる
        List<int>? orphans = null;
        foreach (var index in chunk.BehaviorStates.Keys)
        {
            // 添字は (y * SizeXZ + z) * SizeXZ + x の並び（Chunk.Index と同じ）
            int x = index % Chunk.SizeXZ, z = index / Chunk.SizeXZ % Chunk.SizeXZ, y = index / (Chunk.SizeXZ * Chunk.SizeXZ);
            if (!_behaviorByBlock.ContainsKey(chunk.Get(x, y, z))) (orphans ??= new()).Add(index);
        }
        if (orphans is not null)
        {
            foreach (var index in orphans) chunk.BehaviorStates.Remove(index);
            chunk.SaveDirty = true;
        }
        if (_behaviorByBlock.Count == 0) return;
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            if (!_behaviorByBlock.TryGetValue(chunk.Get(x, y, z), out var def)) continue;
            if (chunk.GetBehaviorState(x, y, z) is null)
                chunk.SetInitialBehaviorState(x, y, z, new BlockBehaviorState(def.Initial, 0, false, 0));
            _active.Add(new WorldPos(origin.X + x, y, origin.Z + z));
        }
    }

    // 変化を知らせる相手（エンジンが調べる位置の集合）。眠っている位置を、周りが変わったら起こす
    private readonly List<ActiveBehaviorSet> _watchers = new();

    internal void Watch(ActiveBehaviorSet active)
    {
        if (!_watchers.Contains(active)) _watchers.Add(active);
    }

    // 変わったマスと、その 6 面の隣を起こす。動きの条件（neighbor と受信信号）が読むのはこの範囲だけ
    private void WakeAround(Chunk chunk, int index)
    {
        var p = PosOf(chunk, index);
        foreach (var active in _watchers)
        {
            active.Wake(p);
            active.Wake(p with { X = p.X + 1 });
            active.Wake(p with { X = p.X - 1 });
            active.Wake(p with { Y = p.Y + 1 });
            active.Wake(p with { Y = p.Y - 1 });
            active.Wake(p with { Z = p.Z + 1 });
            active.Wake(p with { Z = p.Z - 1 });
        }
    }

    private void WakeSelf(Chunk chunk, int index)
    {
        var p = PosOf(chunk, index);
        foreach (var active in _watchers) active.Wake(p);
    }

    private static WorldPos PosOf(Chunk chunk, int index)
    {
        var origin = chunk.Pos.ToWorldOrigin();
        return new WorldPos(origin.X + index % Chunk.SizeXZ, index / (Chunk.SizeXZ * Chunk.SizeXZ),
            origin.Z + index / Chunk.SizeXZ % Chunk.SizeXZ);
    }

    // チャンクが増減すると、接する 4 チャンクの端のマスから見える隣が変わる
    private void WakeBorders(ChunkPos pos)
    {
        var o = pos.ToWorldOrigin();
        foreach (var active in _watchers)
        {
            if (active.Positions.Count == 0) continue;
            for (int y = 0; y < Chunk.Height; y++)
            for (int i = 0; i < Chunk.SizeXZ; i++)
            {
                active.Wake(new WorldPos(o.X - 1, y, o.Z + i));
                active.Wake(new WorldPos(o.X + Chunk.SizeXZ, y, o.Z + i));
                active.Wake(new WorldPos(o.X + i, y, o.Z - 1));
                active.Wake(new WorldPos(o.X + i, y, o.Z + Chunk.SizeXZ));
            }
        }
    }

    private void RegisterLights(Chunk chunk)
    {
        if (!Registry.HasLightSources) return;
        var origin = chunk.Pos.ToWorldOrigin();
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            if (Registry.GetOrMissing(chunk.Get(x, y, z)).Light > 0)
                SetLightSource(new WorldPos(origin.X + x, y, origin.Z + z), true);
    }

    private void SetLightSource(WorldPos p, bool emits)
    {
        var cp = p.Chunk;
        if (emits)
        {
            if (!_lights.TryGetValue(cp, out var set)) _lights[cp] = set = new HashSet<WorldPos>();
            set.Add(p);
        }
        else if (_lights.TryGetValue(cp, out var set) && set.Remove(p) && set.Count == 0)
        {
            _lights.Remove(cp);
        }
    }

    /// <summary>
    /// p が previous から id に変わったとき、光の索引を直し、明るさが変わりうる周りのチャンクを作り直し対象にする。
    /// 光源そのものが変わったか、光をさえぎるかどうかが変わって光が届く範囲にあるときだけ。
    /// </summary>
    private void UpdateLight(WorldPos p, ushort previous, ushort id)
    {
        if (!Registry.HasLightSources || previous == id) return;
        var before = Registry.GetOrMissing(previous);
        var after = Registry.Get(id);
        SetLightSource(p, after.Light > 0);
        var cp = p.Chunk;
        bool changed = before.Light != after.Light ||
            (BlockLight.Blocks(before) != BlockLight.Blocks(after) && LightSourcesAround(cp).Any(s =>
                Math.Abs(s.X - p.X) + Math.Abs(s.Y - p.Y) + Math.Abs(s.Z - p.Z) <= BlockLight.Max));
        if (!changed) return;
        for (int dx = -1; dx <= 1; dx++)
        for (int dz = -1; dz <= 1; dz++)
            MarkMeshDirty(new ChunkPos(cp.CX + dx, cp.CZ + dz));
    }

    public bool RemoveChunk(ChunkPos pos)
    {
        if (!_chunks.TryGetValue(pos, out var removed)) return false;
        removed.Changed = null;
        removed.SelfChanged = null;
        _chunks.Remove(pos);
        _last = null;
        WakeBorders(pos);
        _lights.Remove(pos);
        // 外したチャンクの位置を有効集合から外す。残ると次のティックで毎回複製される（#277）
        if (_active is not null)
            foreach (var p in _active.Positions.Where(p => p.Chunk == pos).ToList())
                _active.Remove(p);
        // 消えたチャンクを向きの計算に使っていた隣は、再メッシュ対象にする
        MarkMeshDirty(new ChunkPos(pos.CX - 1, pos.CZ));
        MarkMeshDirty(new ChunkPos(pos.CX + 1, pos.CZ));
        MarkMeshDirty(new ChunkPos(pos.CX, pos.CZ - 1));
        MarkMeshDirty(new ChunkPos(pos.CX, pos.CZ + 1));
        MarkMeshDirty(new ChunkPos(pos.CX - 1, pos.CZ - 1));
        MarkMeshDirty(new ChunkPos(pos.CX + 1, pos.CZ - 1));
        MarkMeshDirty(new ChunkPos(pos.CX - 1, pos.CZ + 1));
        MarkMeshDirty(new ChunkPos(pos.CX + 1, pos.CZ + 1));
        return true;
    }

    /// <summary>読み込み済みで、編集を拒否するチャンクなら true。</summary>
    public bool IsReadOnly(ChunkPos pos) => GetChunk(pos)?.ReadOnly == true;

    /// <summary>未読み込みチャンクや高さ範囲外は Air(0) を返す。</summary>
    public ushort GetBlock(WorldPos p)
    {
        if (p.Y < 0 || p.Y >= Chunk.Height) return 0;
        var chunk = GetChunk(p.Chunk);
        return chunk is null ? (ushort)0 : chunk.Get(p.LocalX, p.Y, p.LocalZ);
    }

    /// <summary>
    /// 向きを返す。未読み込み・範囲外・向き無しは null。
    /// 形が向き無し（HasFacing でない）なら、チャンクに向きが残っていても null（残した向きは保存と移動だけが引き継ぐ）。
    /// </summary>
    public Facing? GetFacing(WorldPos p)
    {
        if (p.Y < 0 || p.Y >= Chunk.Height) return null;
        var chunk = GetChunk(p.Chunk);
        if (chunk?.GetFacing(p.LocalX, p.Y, p.LocalZ) is not { } facing) return null;
        return Registry.GetOrMissing(chunk.Get(p.LocalX, p.Y, p.LocalZ)).Shape?.HasFacing == true ? facing : null;
    }

    public void SetBlock(WorldPos p, ushort id) => SetBlock(p, id, Facing.North);

    /// <summary>
    /// 向きを持つ形のブロックだけ向きを保存し、それ以外では向きを消す。
    /// ReadOnly のチャンクと、底の保護が有効な固定マスへの書き込みは拒否する（何も変えない）。
    /// </summary>
    public void SetBlock(WorldPos p, ushort id, Facing facing) => SetBlockCore(p, id, facing, guard: true);

    private void SetBlockCore(WorldPos p, ushort id, Facing facing, bool guard)
    {
        if (p.Y < 0 || p.Y >= Chunk.Height)
            throw new ArgumentOutOfRangeException(nameof(p), "Y は 0〜255 の範囲で指定する。");
        if ((int)facing < 0 || (int)facing > 3)
            throw new ArgumentOutOfRangeException(nameof(facing), facing, "向きは 0〜3 の範囲で指定する。");
        var cp = p.Chunk;
        var chunk = GetChunk(cp)
            ?? throw new InvalidOperationException($"チャンク {cp} は読み込まれていない。");

        // 未登録の ID は、チャンクに書く前に弾く（書いてから落ちると、チャンクだけ壊れた状態が残る）。
        if (id >= Registry.Count)
            throw new ArgumentOutOfRangeException(nameof(id), id, "未登録のブロック ID です。");
        var definition = Registry.Get(id);

        if (chunk.ReadOnly) return;
        if (guard && IsFloorLocked(p)) return;
        // 壊せないブロックを空気にする書き込みは拒否する（唯一の破壊経路。Issue #68）
        if (guard && id == 0 && IsUnbreakable(p)) return;

        int lx = p.LocalX, lz = p.LocalZ;
        var previous = chunk.Get(lx, p.Y, lz);
        // 中身のある容器は、別のブロックに変えたり壊したりできない（中身が消えるため）。同じ ID の書き込みは中身に触れない
        if (previous != id && _capacityById.ContainsKey(previous) && !Containers.IsEmpty(p)) return;
        var previousFacing = chunk.GetFacing(lx, p.Y, lz);
        var previousState = chunk.GetBehaviorState(lx, p.Y, lz);
        chunk.Set(lx, p.Y, lz, id);
        // 形が変わる場所の古い中身は消す（空の場所に置いた容器が、前の中身を引き継がないように）
        if (previous != id) Containers.Clear(p);
        Facing? storedFacing = definition.Shape?.HasFacing == true ? facing : null;
        if (storedFacing is { } sf) chunk.SetFacing(lx, p.Y, lz, sf);
        else chunk.ClearFacing(lx, p.Y, lz);
        Journal?.Record(p, previous, previousFacing, id, storedFacing, previousState);
        if (previous != id) UpdateBehavior(chunk, p, id);
        UpdateLight(p, previous, id);
        chunk.MeshDirty = true;
        chunk.SaveDirty = true;

        MarkBoundaryNeighborsDirty(cp, lx, lz);
    }

    /// <summary>
    /// 取り消しとやり直し用。記録した変更前の値に戻し、動きの状態と経過 tick も戻す（SetBlock は初期状態を作るため）。
    /// 底の保護と壊せない（unbreakable）の拒否は飛ばす（置いた操作を取り消せるように）。
    /// </summary>
    internal void RestoreCell(CellChange c)
    {
        SetBlockCore(c.Pos, c.BeforeId, c.BeforeFacing ?? Facing.North, guard: false);
        // 形が向き無しのとき SetBlockCore は向きを消すので、変更前に保存されていた向きを戻す（GetFacing は null のまま）。
        if (c.BeforeFacing is { } beforeFacing)
            GetChunk(c.Pos.Chunk)!.SetFacing(c.Pos.LocalX, c.Pos.Y, c.Pos.LocalZ, beforeFacing);
        if (c.BeforeState is { } state)
            GetChunk(c.Pos.Chunk)!.SetBehaviorState(c.Pos.LocalX, c.Pos.Y, c.Pos.LocalZ, state);
    }

    /// <summary>
    /// 1 セルの見た目が変わったとき、そのセルのチャンクと、境界なら読み込み済みの隣接チャンクを再メッシュ対象にする。
    /// ブロックの移動（MoveBlocks）と、移動記録の期限切れの両方がこれを使う。保存フラグは触らない。
    /// </summary>
    public void MarkCellMeshDirty(WorldPos p)
    {
        if (p.Y < 0 || p.Y >= Chunk.Height) return;
        MarkMeshDirty(p.Chunk);
        MarkBoundaryNeighborsDirty(p.Chunk, p.LocalX, p.LocalZ);
    }

    /// <summary>
    /// 境界のブロックなら、読み込み済みの隣接チャンク（辺と、AO のための角）も再メッシュ対象にする。
    /// </summary>
    private void MarkBoundaryNeighborsDirty(ChunkPos cp, int lx, int lz)
    {
        if (lx == 0) MarkMeshDirty(new ChunkPos(cp.CX - 1, cp.CZ));
        if (lx == Chunk.SizeXZ - 1) MarkMeshDirty(new ChunkPos(cp.CX + 1, cp.CZ));
        if (lz == 0) MarkMeshDirty(new ChunkPos(cp.CX, cp.CZ - 1));
        if (lz == Chunk.SizeXZ - 1) MarkMeshDirty(new ChunkPos(cp.CX, cp.CZ + 1));
        // 角のブロックなら斜めの隣も（AO が斜めのブロックを読むため）
        if (lx == 0 || lx == Chunk.SizeXZ - 1)
        {
            int dx = lx == 0 ? -1 : 1;
            if (lz == 0) MarkMeshDirty(new ChunkPos(cp.CX + dx, cp.CZ - 1));
            if (lz == Chunk.SizeXZ - 1) MarkMeshDirty(new ChunkPos(cp.CX + dx, cp.CZ + 1));
        }
    }

    /// <summary>
    /// ブロックを ID・向き・動きの状態ごと移す。列の順に 1 組ずつ適用する。
    /// 先に全体を検証し、違反があれば何も変えずに例外を投げる（この呼び出しで先の移動が空けた位置は空きとして扱う）。
    /// SetBlock の初期化経路は通らず、状態は作り直さない。空の列は何もしない。
    /// </summary>
    public void MoveBlocks(IReadOnlyList<(WorldPos From, WorldPos To)> moves)
    {
        ArgumentNullException.ThrowIfNull(moves);
        if (moves.Count == 0) return;

        foreach (var (from, to) in moves)
        {
            if (from.Y < 0 || from.Y >= Chunk.Height)
                throw new ArgumentOutOfRangeException(nameof(moves), "Y は 0〜255 の範囲で指定する。");
            if (to.Y < 0 || to.Y >= Chunk.Height)
                throw new ArgumentOutOfRangeException(nameof(moves), "Y は 0〜255 の範囲で指定する。");
        }
        foreach (var (from, to) in moves)
        {
            if (GetChunk(from.Chunk) is null)
                throw new InvalidOperationException($"チャンク {from.Chunk} は読み込まれていない。");
            if (GetChunk(to.Chunk) is null)
                throw new InvalidOperationException($"チャンク {to.Chunk} は読み込まれていない。");
            if (IsReadOnly(from.Chunk) || IsReadOnly(to.Chunk))
                throw new InvalidOperationException($"移動 {from} -> {to} は読み取り専用のチャンクを含む。");
        }

        // 順に模擬する。ここまでの移動で変わった位置の「ブロックがあるか」だけを覚える。
        // 底の固定マスの判定も、この模擬した状態で行う（バッチ前の状態では見えない、途中で入った石を含む）。
        var occupied = new Dictionary<WorldPos, bool>();
        bool IsOccupied(WorldPos p) => occupied.TryGetValue(p, out var o) ? o : GetBlock(p) != 0;
        foreach (var (from, to) in moves)
        {
            if (!IsOccupied(from))
                throw new InvalidOperationException($"移動元 {from} にブロックが無い。");
            // IsOccupied(from) が真なので、ProtectFloor のもとで y=0 なら IsFloorLocked と同じ（模擬した状態版）。
            if (ProtectFloor && from.Y == 0)
                throw new InvalidOperationException($"移動元 {from} は底の固定マスで動かせない。");
            // 同じマスへの移動は、自分がそのマスを占めているので埋まり扱いにしない（何もしない）。
            if (!from.Equals(to) && IsOccupied(to))
                throw new InvalidOperationException($"移動先 {to} が埋まっている。");
            occupied[from] = false;
            occupied[to] = true;
        }

        foreach (var (from, to) in moves)
        {
            // 同じマスへの移動は変化なし。空気にして戻すと動きの状態が失われるので飛ばす。
            if (from.Equals(to)) continue;
            var src = GetChunk(from.Chunk)!;
            var dst = GetChunk(to.Chunk)!;
            int sx = from.LocalX, sz = from.LocalZ, dx = to.LocalX, dz = to.LocalZ;

            var id = src.Get(sx, from.Y, sz);
            var facing = src.GetFacing(sx, from.Y, sz);
            var state = src.GetBehaviorState(sx, from.Y, sz);
            // 動く前の先の値も、単位の差分に入れるために覚える（動いた後の値を「動く前」にしない）。
            var dstBeforeId = dst.Get(dx, to.Y, dz);
            var dstBeforeFacing = dst.GetFacing(dx, to.Y, dz);
            var dstBeforeState = dst.GetBehaviorState(dx, to.Y, dz);

            src.Set(sx, from.Y, sz, 0);
            src.ClearFacing(sx, from.Y, sz);
            src.ClearBehaviorState(sx, from.Y, sz);
            _active?.Remove(from);

            dst.Set(dx, to.Y, dz, id);
            // 容器なら中身も一緒に動く（移動先は空なので、古い中身があれば Move が消す）
            Containers.Move(from, to);
            if (facing is { } f) dst.SetFacing(dx, to.Y, dz, f);
            if (state is { } s) dst.SetBehaviorState(dx, to.Y, dz, s);
            if (_active is not null && _behaviorByBlock is not null && _behaviorByBlock.TryGetValue(id, out var def))
            {
                if (state is null) dst.SetBehaviorState(dx, to.Y, dz, new BlockBehaviorState(def.Initial, 0, false, 0));
                _active.Add(to);
            }

            UpdateLight(from, id, 0);
            UpdateLight(to, dstBeforeId, id);

            src.MeshDirty = true; src.SaveDirty = true;
            dst.MeshDirty = true; dst.SaveDirty = true;
            Journal?.NoteMovedSource(from, id, facing, state);
            Journal?.NoteMovedDestination(to, dstBeforeId, dstBeforeFacing, dstBeforeState, id, GetFacing(to));
            MarkCellMeshDirty(from);
            MarkCellMeshDirty(to);
        }
    }

    /// <summary>
    /// ブロックが別のものに変わったとき、古い動きの状態と登録を消し、
    /// 新しいブロックが動きを持つなら初期状態を作って登録する。
    /// </summary>
    private void UpdateBehavior(Chunk chunk, WorldPos p, ushort id)
    {
        if (_active is null || _behaviorByBlock is null) return;
        chunk.ClearBehaviorState(p.LocalX, p.Y, p.LocalZ);
        _active.Remove(p);
        if (_behaviorByBlock.TryGetValue(id, out var def))
        {
            chunk.SetBehaviorState(p.LocalX, p.Y, p.LocalZ, new BlockBehaviorState(def.Initial, 0, false, 0));
            _active.Add(p);
        }
    }

    private void MarkMeshDirty(ChunkPos pos)
    {
        if (_chunks.TryGetValue(pos, out var n)) n.MeshDirty = true;
    }
}
