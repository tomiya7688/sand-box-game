using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>ワールドを作り、チャンクの読込・解放とメッシュ更新を毎フレーム進める。</summary>
public partial class Main : Node3D
{
    private const int SurfaceY = 8;
    /// <summary>ワールド情報が無いときの初期シード。</summary>
    private const long DefaultSeed = 12345;

    /// <summary>1フレームに作り直すチャンク数の上限。</summary>
    [Export] public int MaxRebuildPerFrame { get; set; } = 4;
    [Export] public int MaxGeneratePerFrame { get; set; } = 4;

    /// <summary>定期保存の間隔（秒）。</summary>
    private const double SaveIntervalSeconds = 30.0;
    /// <summary>定期保存1回で保存するチャンク数の上限（残りは次回へ持ち越す）。終了時は上限なし。</summary>
    private const int MaxChunksPerPeriodicSave = 16;

    private readonly Dictionary<ChunkPos, ChunkNode> _nodes = new();
    private BlockRegistry _registry = null!;
    private World _world = null!;
    private ChunkManager _manager = null!;
    private PlayerController _player = null!;
    private TickScheduler _ticks = null!;
    private WorldSaveService _save = null!;
    private string _worldInfoPath = "";
    private long _seed;
    private double _saveTimer;
    private bool _exitSaved;

    public override void _Ready()
    {
        _registry = new BlockRegistry();
        var saveDir = ProjectSettings.GlobalizePath("user://world");
        _save = new WorldSaveService(saveDir);
        _worldInfoPath = System.IO.Path.Combine(saveDir, "world.json");

        // 保存済みワールド情報があれば復元し、無ければ新規作成して直ちに保存する
        var info = WorldInfoStore.Load(_worldInfoPath);
        var playerStart = new Vector3(8, SurfaceY + 4, 8);
        long startTick = 0;
        if (info != null)
        {
            _seed = info.Seed;
            playerStart = new Vector3((float)info.PlayerX, (float)info.PlayerY, (float)info.PlayerZ);
            startTick = info.TickCount;
        }
        else
        {
            _seed = DefaultSeed;
            try { WorldInfoStore.Save(_worldInfoPath, new WorldInfo(_seed, playerStart.X, playerStart.Y, playerStart.Z, 0)); }
            catch (System.IO.IOException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
            catch (System.UnauthorizedAccessException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
        }

        var generator = new PersistentWorldGenerator(_save, _registry, new FlatTerrainGenerator(_registry, SurfaceY));
        _world = new World(_registry);
        _manager = new ChunkManager(_world, generator, _seed);
        // チャンクが World から外れる直前に、対応する ChunkNode を削除する
        _manager.OnUnloading += chunk =>
        {
            if (_nodes.Remove(chunk.Pos, out var node)) node.QueueFree();
        };

        _ticks = new TickScheduler(_world, _registry, startTick: startTick);

        _player = GetNode<PlayerController>("Player");
        _player.Position = playerStart;
        _player.Setup(_world, _registry);
    }

    public override void _Process(double delta)
    {
        _ticks.Advance(delta);
        _saveTimer += delta;
        if (_saveTimer >= SaveIntervalSeconds)
        {
            _saveTimer = 0;
            SaveAll(MaxChunksPerPeriodicSave);
        }

        var p = _player.GlobalPosition;
        var center = ChunkPos.FromWorld(new WorldPos(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y), Mathf.FloorToInt(p.Z)));
        _manager.Update(center, MaxGeneratePerFrame);

        int rebuilt = 0;
        foreach (var chunk in _world.LoadedChunks)
        {
            if (rebuilt >= MaxRebuildPerFrame) break;
            if (!chunk.MeshDirty) continue;

            if (!_nodes.TryGetValue(chunk.Pos, out var node))
            {
                node = new ChunkNode();
                AddChild(node); // 原点のまま（頂点がワールド座標のため）
                _nodes[chunk.Pos] = node;
            }
            node.Rebuild(_world, chunk.Pos, _registry);
            chunk.MeshDirty = false;
            rebuilt++;
        }
    }

    public override void _Notification(int what)
    {
        // ウィンドウを閉じる要求で1回だけ全件保存する
        if (what == NotificationWMCloseRequest && !_exitSaved)
        {
            _exitSaved = true;
            SaveAll(int.MaxValue);
        }
    }

    /// <summary>ダーティなチャンクとワールド情報を保存する。失敗してもゲームは続行し、ログに残す。</summary>
    private void SaveAll(int maxChunks)
    {
        var failed = _manager.SaveDirtyChunks(_save, _registry, maxChunks);
        foreach (var pos in failed) GD.PushWarning($"チャンク {pos} の保存に失敗した。次回再試行する。");
        try
        {
            var p = _player.GlobalPosition;
            WorldInfoStore.Save(_worldInfoPath, new WorldInfo(_seed, p.X, p.Y, p.Z, _ticks.TickCount));
        }
        catch (System.IO.IOException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
        catch (System.UnauthorizedAccessException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
    }
}
