using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>ワールドを作り、チャンクの読込・解放とメッシュ更新を毎フレーム進める。</summary>
public partial class Main : Node3D
{
    private const int SurfaceY = 8;
    private const long Seed = 12345;

    /// <summary>1フレームに作り直すチャンク数の上限。</summary>
    [Export] public int MaxRebuildPerFrame { get; set; } = 4;
    [Export] public int MaxGeneratePerFrame { get; set; } = 4;

    private readonly Dictionary<ChunkPos, ChunkNode> _nodes = new();
    private BlockRegistry _registry = null!;
    private World _world = null!;
    private ChunkManager _manager = null!;
    private PlayerController _player = null!;

    public override void _Ready()
    {
        _registry = new BlockRegistry();
        var generator = new FlatTerrainGenerator(_registry, SurfaceY);
        _world = new World(_registry);
        _manager = new ChunkManager(_world, generator, Seed);
        // チャンクが World から外れる直前に、対応する ChunkNode を削除する
        _manager.OnUnloading += chunk =>
        {
            if (_nodes.Remove(chunk.Pos, out var node)) node.QueueFree();
        };

        _player = GetNode<PlayerController>("Player");
        _player.Position = new Vector3(8, SurfaceY + 4, 8);
        _player.Setup(_world, _registry);
    }

    public override void _Process(double delta)
    {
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
}
