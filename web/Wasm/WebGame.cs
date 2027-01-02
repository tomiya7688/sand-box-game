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
        _world = new World(blocks) { ProtectFloor = true };
        // チャンクを足す前に動きを結び付ける（Godot 版の Main と同じ順）
        _world.BindBehaviors(_behaviorByBlock, _active);
        // メッシュは隣の 8 チャンクがそろってから作るので、読み込みは 1 つ広くする
        _manager = new ChunkManager(_world, scenario.Terrain.Generator, Scenario.Seed, meshRadius + 1);
        _engine = new BehaviorEngine(_world, _behaviorByBlock, _active, Scenario.Seed, scenario.Items, scenario.Loader.Recipes);
        _ticks = new TickScheduler(_world, blocks, engine: _engine);
        _collision = new BlockCollision(_world, PoseAt);
        // 開始位置は Godot 版の新しいワールドと同じ
        var spawn = scenario.Terrain.Spawn;
        Position = new Vec3(spawn.X + 0.5f, spawn.Y + 3, spawn.Z + 0.5f);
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
        AdvanceTicks(dt);
        _engine.DrainWarnings();
        // 移動先のチャンクがまだ無い間（瞬間移動の後など）は動かさない
        if (_world.GetChunk(Center) is not null) Position = Motion.Update(_collision, Position, dt, (float)yaw, _keys);
    }

    // 重いティック（土が一斉に草になる間など）が、移動とチャンクの生成を止めないようにする:
    // ティックにかかった時間の 3 倍が過ぎるまで次を進めず、1 回に進めるのは 2 ティックぶんまで（重いときは世界の時間が遅れる）
    private void AdvanceTicks(double dt)
    {
        _tickDebt = Math.Min(_tickDebt + dt, 2.0 / BehaviorEngine.TicksPerSecond);
        if (_sinceTick.Elapsed.TotalMilliseconds < _tickRest) return;
        var before = _ticks.TickCount;
        var started = Stopwatch.GetTimestamp();
        _ticks.Advance(_tickDebt);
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
            LastMesh = _mesher.Build(_world, target, _scenario.Blocks);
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

    public bool InteractLooked(double yaw, double pitch)
    {
        double cp = Math.Cos(pitch);
        double dx = -Math.Sin(yaw) * cp, dy = Math.Sin(pitch), dz = -Math.Cos(yaw) * cp;
        for (double t = 0; t <= PlayerMotion.Reach; t += 0.05)
        {
            var p = new WorldPos((int)Math.Floor(Position.X + dx * t), (int)Math.Floor(Position.Y + dy * t), (int)Math.Floor(Position.Z + dz * t));
            if (_world.GetChunk(p.Chunk) is null) return false;
            var id = _world.GetBlock(p);
            if (id == PlaceableSlots.AirId) continue;
            if (!_engine.AcceptsInteract(id)) return false;
            _engine.Interact(p);
            return true;
        }
        return false;
    }
}
