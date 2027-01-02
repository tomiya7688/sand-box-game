using System.Diagnostics;
using SandBox.Core;

namespace SandBox.Web;

/// <summary>ブラウザ版の 1 つのワールド（#532）。組み立ては Godot 版の Main と同じで、規則は src/Core。</summary>
internal sealed class WebGame
{
    private readonly Scenario _scenario;
    private readonly int _meshRadius;
    private readonly Dictionary<ushort, BehaviorDefinition> _behaviorByBlock = new();
    private readonly ActiveBehaviorSet _active = new();
    private readonly World _world;
    private readonly ChunkManager _manager;
    private readonly BehaviorEngine _engine;
    private readonly TickScheduler _ticks;
    private readonly BlockCollision _collision;
    private readonly ChunkMesher _mesher = new();
    private readonly HashSet<ChunkPos> _meshed = new();
    private readonly List<int> _dropped = new();
    private readonly MovementKeys _keys = new();
    private readonly PlayerState _player;
    private readonly DayCycle _day;
    private readonly WebSave _save = new();
    private readonly PersistentWorldGenerator _generator;
    private readonly long _seed = Scenario.Seed;
    private readonly string? _generatorName = WorldGenSelection.Terrain2;
    private readonly string? _generatorRaw;
    private readonly string? _fingerprint;
    private Vec3 _lastFinitePosition;
    private readonly List<ushort> _placeable;
    private ushort? _selected;
    private bool _sneaking;
    private readonly List<string> _messages = new();
    // 静的メッシュから外して描くブロック（開いたドアなど。Godot 版の AnimatedBlockNode と同じ範囲）
    private readonly HashSet<ushort> _animatedIds;
    // チャンクごとの動くブロックの位置（メッシュを作るときに拾う）と、それぞれの再生中のアニメーションと時刻
    private readonly Dictionary<ChunkPos, List<WorldPos>> _animated = new();
    private readonly Dictionary<WorldPos, (AnimationDefinition Def, float Time)> _playing = new();
    private readonly Stopwatch _sinceTick = Stopwatch.StartNew();
    private double _tickDebt, _tickRest;

    public PlayerMotion Motion { get; } = new();
    public Vec3 Position { get; private set; }
    public ChunkPos LastMeshPos { get; private set; }
    public MeshData? LastMesh { get; private set; }

    public WebGame(Scenario scenario, int meshRadius)
    {
        _scenario = scenario;
        _meshRadius = meshRadius;
        var blocks = scenario.Blocks;
        for (int id = 0; id < blocks.Count; id++)
            if (blocks.Get((ushort)id).Behavior is { } bh && scenario.Behaviors.TryGet(bh, out var bd)) _behaviorByBlock[(ushort)id] = bd;
        _world = new World(blocks) { ProtectFloor = true, Journal = new UndoJournal() };
        // チャンクを足す前に動きを結び付ける（Godot 版の Main と同じ順）
        _world.BindBehaviors(_behaviorByBlock, _active);
        // 保存があれば続きから。読み込みの決まりは Godot 版の Main と同じ
        var load = _save.Loaded;
        var info = load.Info;
        var terrain = scenario.Terrain;
        var generatorName = WorldGenSelection.Choose(load);
        if (info is not null)
        {
            _seed = info.Seed;
            _generatorName = info.Generator;
            _generatorRaw = info.GeneratorRawJson;
            var warnings = new List<string>();
            // ブラウザ版が作るのは terrain 系のワールドだけ。それ以外の保存は開けない
            if (generatorName is not (WorldGenSelection.Terrain1 or WorldGenSelection.Terrain2))
                throw new InvalidOperationException($"このワールドの生成器（{generatorName}）はブラウザ版では開けない。");
            terrain = TerrainOneStart.Create(blocks, scenario.Loader.Biomes, scenario.Loader.WorldGen, scenario.Loader.Ores,
                _seed, info.GeneratorFingerprint, warnings, generatorName);
            _messages.AddRange(warnings);
        }
        _messages.AddRange(load.Warnings);
        if (load.Status == WorldInfoLoadStatus.Unreadable) _messages.Add($"{load.ChunkSaveRefusedReason}\n理由: {load.Error}");
        if (_save.Containers.Warning is { } containersWarning) _messages.Add(containersWarning);
        _fingerprint = terrain.Fingerprint;
        _world.Containers = _save.Containers.Store;
        _generator = new PersistentWorldGenerator(_save.Chunks, blocks, terrain.Generator);
        _day = new DayCycle(info?.WorldTime ?? 0);
        // メッシュは隣の 8 チャンクがそろってから作るので、読み込みは 1 つ広くする
        _manager = new ChunkManager(_world, _generator, _seed, meshRadius + 1, _save.Chunks, blocks);
        _manager.OnSaveWarning += w => _messages.Add(w);
        _manager.OnSaveFailed += (pos, e) => _messages.Add($"チャンク {pos} の保存に失敗した: {e.Message}");
        _manager.OnUnloading += chunk => _engine!.Motions.RemoveChunk(chunk.Pos);
        _engine = new BehaviorEngine(_world, _behaviorByBlock, _active, _seed, scenario.Items, scenario.Loader.Recipes);
        _ticks = new TickScheduler(_world, blocks, startTick: info?.TickCount ?? 0, engine: _engine);
        _collision = new BlockCollision(_world, PoseAt);
        _animatedIds = AnimatedBlocks.Compute(_behaviorByBlock, scenario.Animations);
        var items = scenario.Items;
        _placeable = ItemBarSlots.FromItems(Enumerable.Range(0, items.Count).Select(i => items.Get((ushort)i).PlacesBlock));
        var initialName = scenario.Loader.WorldGen.TryGet(TerrainOneBuilder.WorldGenId, out var wg) ? wg.Stone : null;
        ushort? initialId = !string.IsNullOrEmpty(initialName) && blocks.TryIdOf(initialName, out var found) ? found : null;
        var choice = InitialBlockChoice.Choose(initialId, initialName, _placeable);
        _selected = choice.Id;
        if (choice.Warning is { } warning) _messages.Add(warning);
        // 開始位置は Godot 版の新しいワールドと同じ
        var spawn = terrain.Spawn;
        Position = info is not null
            ? new Vec3((float)info.PlayerX, (float)info.PlayerY, (float)info.PlayerZ)
            : new Vec3(spawn.X + 0.5f, spawn.Y + 3, spawn.Z + 0.5f);
        _lastFinitePosition = Position;
        Motion.Flying = info?.Flying == true;
        var startTile = new WorldPos((int)MathF.Floor(Position.X), (int)MathF.Floor(Position.Y), (int)MathF.Floor(Position.Z));
        _player = new PlayerState(startTile, info?.Inventory, statDefs: scenario.Loader.Stats, savedStats: info?.Stats,
            health: info?.Health, hunger: info?.Hunger, respawnCountdown: info?.RespawnCountdown);
        if (info?.Spawn is { } savedSpawn) _player.RespawnPosition = savedSpawn;
        _player.RespawnResolver = p => RespawnSpot.Resolve(_world, p);
        // 足元の周りは最初に作る（未読み込みの場所は当たり判定が立方体になる）
        var center = Center;
        for (int cz = -1; cz <= 1; cz++)
        for (int cx = -1; cx <= 1; cx++)
            _world.AddChunk(_generator.Generate(new ChunkPos(center.CX + cx, center.CZ + cz), _seed));
        // 新しいワールドは、最初の world.json をすぐ書く（Godot 版と同じ）
        if (load.Status == WorldInfoLoadStatus.Missing)
        {
            var created = WorldInfoStore.Save(_save.InfoPath, WorldInfo.ForNewWorld(spawn, _seed, Position.X, Position.Y, Position.Z,
                _generatorName, _fingerprint));
            if (!created.Ok) _messages.Add($"ワールド情報の保存に失敗した: {created.Error}");
        }
    }

    // 保存は少しずつ進める（ブラウザでは 1 チャンク数十 ms かかり、まとめて書くと数秒止まる）。
    // 触ったチャンクはすぐ書き、残りのダーティなチャンクは 1 周ぶんの一覧を作って 1 回に 1 つずつ書く
    private readonly Queue<ChunkPos> _round = new();
    private readonly HashSet<ChunkPos> _edited = new();
    private readonly Stopwatch _sinceRound = Stopwatch.StartNew();
    private bool _roundOpen, _roundFailed;
    private const double RoundIntervalSeconds = 5;

    /// <summary>
    /// 次のチャンクを 1 つ書く。1 周を書き終えたら容器の中身とワールド情報を書いて true（ファイルを IndexedDB に写す時）。
    /// </summary>
    public bool SaveStep()
    {
        if (!_roundOpen)
        {
            if (_sinceRound.Elapsed.TotalSeconds < RoundIntervalSeconds) return false;
            foreach (var chunk in _world.LoadedChunks)
                if (chunk.SaveDirty) _round.Enqueue(chunk.Pos);
            _roundOpen = true;
            _roundFailed = false;
        }
        if (_round.TryDequeue(out var pos))
        {
            if (!SaveChunk(pos)) _roundFailed = true;
            return false;
        }
        FinishRound();
        return true;
    }

    /// <summary>ブロックを触ったチャンクと、容器の中身・ワールド情報をすぐ書く。</summary>
    public void SaveEdited()
    {
        bool ok = true;
        foreach (var pos in _edited) ok &= SaveChunk(pos);
        _edited.Clear();
        if (ok) SaveInfo();
    }

    /// <summary>ダーティなチャンクを全部と、容器の中身・ワールド情報を書く（ポーズ・タブを隠すとき）。</summary>
    public void SaveAll()
    {
        _round.Clear();
        _edited.Clear();
        _roundFailed = false;
        foreach (var pos in _world.LoadedChunks.Where(c => c.SaveDirty).Select(c => c.Pos).ToList())
            if (!SaveChunk(pos)) _roundFailed = true;
        FinishRound();
    }

    private void FinishRound()
    {
        _roundOpen = false;
        _sinceRound.Restart();
        // 書けなかったチャンクがあれば、ワールド情報は前の状態を残す（#167）
        if (!_roundFailed) SaveInfo();
    }

    private bool SaveChunk(ChunkPos pos)
    {
        if (_save.Chunks.SaveRefusedReason is not null) return false;
        if (_world.GetChunk(pos) is not { SaveDirty: true } chunk) return true;
        try
        {
            _messages.AddRange(_save.Chunks.SaveChunk(chunk, _scenario.Blocks));
            return true;
        }
        catch (Exception e)
        {
            _messages.Add($"チャンク {pos} の保存に失敗した: {e.Message}");
            return false;
        }
    }

    // 容器の中身とワールド情報。条件と中身は Godot 版の Main.SaveWorldInfo と同じ
    private void SaveInfo()
    {
        if (_save.Chunks.SaveRefusedReason is not null) return;
        try
        {
            if (_world.Containers.IsDirty && ContainerFile.WritableWith(_save.Containers, _save.Loaded.Status))
                ContainerFile.Save(_save.ContainersPath, _world.Containers);
            // 有限でない座標は書かず、直前の有限な値を使う（#191）
            _lastFinitePosition = new Vec3(
                (float)FiniteCoordinate.Keep(Position.X, _lastFinitePosition.X),
                (float)FiniteCoordinate.Keep(Position.Y, _lastFinitePosition.Y),
                (float)FiniteCoordinate.Keep(Position.Z, _lastFinitePosition.Z));
            var p = _lastFinitePosition;
            var info = new WorldInfo(_seed, p.X, p.Y, p.Z, _ticks.TickCount, _generatorName, Inventory: _player.Inventory,
                GeneratorFingerprint: _fingerprint, Health: _player.HealthToSave, Hunger: _player.HungerToSave, Stats: _player.ExtraStatsToSave,
                SpawnX: _player.RespawnPosition.X, SpawnY: _player.RespawnPosition.Y, SpawnZ: _player.RespawnPosition.Z,
                RespawnCountdown: _player.IsDead ? _player.RespawnCountdown : null, WorldTime: _day.TimeOfDay, Flying: Motion.Flying)
                { GeneratorRawJson = _generatorRaw };
            var saved = _save.Loaded.Status == WorldInfoLoadStatus.Unreadable ? null : WorldInfoStore.Save(_save.InfoPath, info);
            if (saved is { Ok: false }) _messages.Add($"ワールド情報の保存に失敗した: {saved.Error}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _messages.Add($"保存に失敗した: {e.Message}");
        }
    }

    private ChunkPos Center => new WorldPos((int)MathF.Floor(Position.X), 0, (int)MathF.Floor(Position.Z)).Chunk;

    public void Step(double dt, double yaw, int keys)
    {
        for (int k = 0; k <= (int)MoveKey.Sprint; k++) _keys.Set((MoveKey)k, (keys & (1 << k)) != 0);
        _sneaking = !Motion.Flying && _keys.IsHeld(MoveKey.Down);
        AdvanceTicks(dt);
        _messages.AddRange(_engine.DrainWarnings());
        _messages.AddRange(_generator.DrainWarnings());
        // 移動先のチャンクがまだ無い間（瞬間移動の後など）は動かさない
        if (_world.GetChunk(Center) is not null)
        {
            bool canSprint = _player.Hunger > PlayerMotion.SprintHungerThreshold;
            Position = Motion.Update(_collision, Position, dt, (float)yaw, _keys, canSprint);
            // 着地の落下ダメージ（#479。規則は Core の FallDamage）
            _player.ReduceHealth(Motion.TakeFallDamage());
        }
        AdvanceAnimations((float)dt);
    }

    // 重いティック（土が一斉に草になる間など）が、移動とチャンクの生成を止めないようにする:
    // ティックにかかった時間の 3 倍が過ぎるまで次を進めず、1 回に進めるのは 2 ティックぶんまで（重いときは世界の時間が遅れる）
    private void AdvanceTicks(double dt)
    {
        _tickDebt = Math.Min(_tickDebt + dt, 2.0 / BehaviorEngine.TicksPerSecond);
        if (_sinceTick.Elapsed.TotalMilliseconds < _tickRest) return;
        var before = _ticks.TickCount;
        var started = Stopwatch.GetTimestamp();
        GameProgress.Advance(_ticks, _tickDebt, _player, _day);
        _tickDebt = 0;
        if (_ticks.TickCount == before) return;
        _tickRest = 3 * Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        _sinceTick.Restart();
    }

    public int Work()
    {
        var center = Center;
        foreach (var pos in _meshed.Where(p => Distance(p, center) > _meshRadius).ToList())
        {
            _meshed.Remove(pos);
            _animated.Remove(pos);
            _dropped.Add(pos.CX);
            _dropped.Add(pos.CZ);
        }
        ChunkPos? next = null;
        int best = int.MaxValue;
        bool missing = false;
        for (int dz = -_meshRadius - 1; dz <= _meshRadius + 1; dz++)
        for (int dx = -_meshRadius - 1; dx <= _meshRadius + 1; dx++)
        {
            var p = new ChunkPos(center.CX + dx, center.CZ + dz);
            var chunk = _world.GetChunk(p);
            if (chunk is null) { missing = true; continue; }
            if (Distance(p, center) > _meshRadius) continue;
            bool shown = _meshed.Contains(p);
            if (shown && !chunk.MeshDirty) continue;
            if (!NeighborsLoaded(p)) continue;
            // 出ているチャンクの作り直し（ブロックの編集）を先に、次に近い順
            int score = (shown ? 0 : 1000) + dx * dx + dz * dz;
            if (score < best) { best = score; next = p; }
        }
        if (next is { } target)
        {
            LastMesh = _mesher.Build(_world, target, _scenario.Blocks, _animatedIds);
            FindAnimated(_world.GetChunk(target)!);
            LastMeshPos = target;
            _world.GetChunk(target)!.MeshDirty = false;
            _meshed.Add(target);
            return 2;
        }
        if (!missing) return 0;
        _manager.Update(center, 1);
        return 1;
    }

    private static int Distance(ChunkPos a, ChunkPos b) => Math.Max(Math.Abs(a.CX - b.CX), Math.Abs(a.CZ - b.CZ));

    private bool NeighborsLoaded(ChunkPos p)
    {
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (_world.GetChunk(new ChunkPos(p.CX + dx, p.CZ + dz)) is null) return false;
        return true;
    }

    public int[] TakeDropped()
    {
        var result = _dropped.ToArray();
        _dropped.Clear();
        return result;
    }

    // 開いたドアの姿勢（Godot 版の PlayerController.AnimationPoseAt と同じ）
    private (AnimationDefinition, float)? PoseAt(WorldPos p) =>
        _engine.CurrentPlayback(p) is { } playback && _scenario.Animations.TryGet(playback.AnimationId, out var def)
            ? (def, playback.StartSeconds) : null;

    private void FindAnimated(Chunk chunk)
    {
        var origin = chunk.Pos.ToWorldOrigin();
        List<WorldPos>? found = null;
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            if (_animatedIds.Contains(chunk.Get(x, y, z))) (found ??= new()).Add(new WorldPos(origin.X + x, y, origin.Z + z));
        if (found is null) _animated.Remove(chunk.Pos);
        else _animated[chunk.Pos] = found;
    }

    // Godot 版の AnimatedBlockNode と同じ進め方: 定義が変わったら状態に入ってからの時間から再生し、同じなら続ける
    private void AdvanceAnimations(float dt)
    {
        foreach (var list in _animated.Values)
        foreach (var pos in list)
        {
            if (_engine.CurrentPlayback(pos) is { } playback && _scenario.Animations.TryGet(playback.AnimationId, out var def)
                && (!_playing.TryGetValue(pos, out var now) || !ReferenceEquals(now.Def, def)))
                _playing[pos] = (def, playback.StartSeconds);
            else if (_playing.TryGetValue(pos, out var p))
                _playing[pos] = (p.Def, KeyframeSampler.Advance(p.Def, p.Time, dt));
        }
    }

    /// <summary>描いているチャンクの動くブロックの形。</summary>
    public AnimatedBlockMesh BuildAnimated()
    {
        var mesh = new AnimatedBlockMesh();
        foreach (var list in _animated.Values)
        foreach (var pos in list)
        {
            var id = _world.GetBlock(pos);
            if (!_animatedIds.Contains(id)) continue;
            var block = _scenario.Blocks.Get(id);
            var facing = _world.GetFacing(pos) ?? Facing.North;
            var pose = _playing.TryGetValue(pos, out var p) ? KeyframeSampler.Sample(p.Def, p.Time, facing) : PoseTransform.Rest(facing);
            mesh.Add(pos, block.Shape is { } shape ? ShapeResolver.StaticParts(shape) : Array.Empty<Box>(), pose, block.Color);
        }
        return mesh;
    }

    private static Vec3 Look(double yaw, double pitch)
    {
        double cp = Math.Cos(pitch);
        return new Vec3((float)(-Math.Sin(yaw) * cp), (float)Math.Sin(pitch), (float)(-Math.Cos(yaw) * cp));
    }

    // Godot 版の PlayerController.RaycastLook と同じ（水などは狙えない）
    private RayHit? RaycastLook(Vec3 look) => VoxelRaycast.Cast(_world, Position, look, PlayerMotion.Reach,
        id => _scenario.Blocks.Get(id).IsOpaque || _scenario.Blocks.Get(id).Shape is not null);

    private ushort? HeldItemId()
    {
        if (_selected is null) return null;
        for (var i = 0; i < _scenario.Items.Count; i++)
            if (_scenario.Items.Get((ushort)i).PlacesBlock == _selected) return (ushort)i;
        return null;
    }

    /// <summary>左クリック（壊す）と右クリック（操作か設置）。何をするかは Core の BlockEditRules。</summary>
    public void Click(bool place, double yaw, double pitch)
    {
        var look = Look(yaw, pitch);
        var edit = BlockEditRules.Decide(place, _world, _engine, RaycastLook(look), _selected, HeldItemId(), _sneaking, Position, look);
        switch (edit.Kind)
        {
            case BlockEditKind.Message:
                _messages.Add(edit.Message!);
                break;
            case BlockEditKind.Interact:
                _edited.Add(edit.Pos.Chunk);
                _engine.Interact(edit.Pos, _player);
                break;
            case BlockEditKind.Container:
                var held = HeldItemId() is ushort h ? _scenario.Items.Get(h).Name : null;
                _messages.Add(ContainerOperation.Interact(_world.Containers, edit.Pos, edit.Capacity, _player, held).Message);
                break;
            case BlockEditKind.Place:
                _edited.Add(edit.Pos.Chunk);
                _world.Journal!.RunUnit(_world, "ブロックを置く", () => _world.SetBlock(edit.Pos, edit.Id, edit.Facing));
                break;
            case BlockEditKind.Break:
                _edited.Add(edit.Pos.Chunk);
                _world.Journal!.RunUnit(_world, "ブロックを壊す", () => _world.SetBlock(edit.Pos, 0));
                break;
        }
    }

    /// <summary>中クリック: 視線の先のブロックが設置の候補にあれば選ぶ。</summary>
    public void Pick(double yaw, double pitch)
    {
        if (RaycastLook(Look(yaw, pitch)) is { } h && PlaceableSlots.IndexOf(_placeable, _world.GetBlock(h.Block)) is not null)
            Select(_world.GetBlock(h.Block));
    }

    /// <summary>数字キー（keypad はテンキー）。枠の対応は Core の HotbarKeys。</summary>
    public void Digit(int digit, bool keypad, bool ctrl, bool meta, bool shift, bool alt)
    {
        if (HotbarKeys.SlotFor(digit, keypad, false, ctrl, meta, shift, alt, running: Motion.Sprinting) is not int slot) return;
        if (PlaceableSlots.AtSlot(_placeable, slot) is { } id) Select(id);
        else _messages.Add(PlaceableSlots.EmptySlotNotice(slot));
    }

    public void Cycle(int delta)
    {
        if (PlaceableCycle.Step(_placeable, _selected, delta) is { } id) Select(id);
    }

    public void Undo(bool redo)
    {
        var journal = _world.Journal!;
        _messages.Add((redo ? journal.Redo(_world) : journal.Undo(_world)).Describe(redo));
        // 戻した先は手の届く範囲なので、周りのチャンクをすぐ書く対象にする
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            _edited.Add(new ChunkPos(Center.CX + dx, Center.CZ + dz));
    }

    private void Select(ushort id)
    {
        _selected = id;
        _messages.Add($"選択: {ItemBarSlots.DisplayName(_scenario.Blocks.Get(id).Name)}");
    }

    public string StatLine => StatText.Line(_player);

    /// <summary>画面下の枠（先頭 9 件）のブロック。</summary>
    public IReadOnlyList<ushort> HotbarBlocks => ItemBarSlots.Visible(_placeable);

    /// <summary>選んでいる枠。バーに無いブロックなら -1。</summary>
    public int SelectedSlot => ItemBarSlots.SelectedIndex(_placeable, _selected) ?? -1;

    public string[] TakeMessages()
    {
        var result = _messages.ToArray();
        _messages.Clear();
        return result;
    }
}
