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
    private readonly DayCycle _day = new();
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
        // メッシュは隣の 8 チャンクがそろってから作るので、読み込みは 1 つ広くする
        _manager = new ChunkManager(_world, scenario.Terrain.Generator, Scenario.Seed, meshRadius + 1);
        _engine = new BehaviorEngine(_world, _behaviorByBlock, _active, Scenario.Seed, scenario.Items, scenario.Loader.Recipes);
        _ticks = new TickScheduler(_world, blocks, engine: _engine);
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
        var spawn = scenario.Terrain.Spawn;
        Position = new Vec3(spawn.X + 0.5f, spawn.Y + 3, spawn.Z + 0.5f);
        var startTile = new WorldPos((int)MathF.Floor(Position.X), (int)MathF.Floor(Position.Y), (int)MathF.Floor(Position.Z));
        _player = new PlayerState(startTile, statDefs: scenario.Loader.Stats);
        _player.RespawnResolver = p => RespawnSpot.Resolve(_world, p);
        // 足元の周りは最初に作る（未読み込みの場所は当たり判定が立方体になる）
        var center = Center;
        for (int cz = -1; cz <= 1; cz++)
        for (int cx = -1; cx <= 1; cx++)
            _world.AddChunk(scenario.Terrain.Generator.Generate(new ChunkPos(center.CX + cx, center.CZ + cz), Scenario.Seed));
    }

    private ChunkPos Center => new WorldPos((int)MathF.Floor(Position.X), 0, (int)MathF.Floor(Position.Z)).Chunk;

    public void Step(double dt, double yaw, int keys)
    {
        for (int k = 0; k <= (int)MoveKey.Sprint; k++) _keys.Set((MoveKey)k, (keys & (1 << k)) != 0);
        _sneaking = !Motion.Flying && _keys.IsHeld(MoveKey.Down);
        AdvanceTicks(dt);
        _messages.AddRange(_engine.DrainWarnings());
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
                _engine.Interact(edit.Pos, _player);
                break;
            case BlockEditKind.Container:
                var held = HeldItemId() is ushort h ? _scenario.Items.Get(h).Name : null;
                _messages.Add(ContainerOperation.Interact(_world.Containers, edit.Pos, edit.Capacity, _player, held).Message);
                break;
            case BlockEditKind.Place:
                _world.Journal!.RunUnit(_world, "ブロックを置く", () => _world.SetBlock(edit.Pos, edit.Id, edit.Facing));
                break;
            case BlockEditKind.Break:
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
