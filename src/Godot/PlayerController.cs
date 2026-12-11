using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>WASD + マウスで動く簡易フライカメラ。</summary>
public partial class PlayerController : Camera3D
{
    [Export] public float Speed { get; set; } = 12f;
    [Export] public float MouseSensitivity { get; set; } = 0.003f;

    /// <summary>ブロック操作の到達距離。</summary>
    [Export] public float ReachDistance { get; set; } = 8f;

    private float _yaw;
    private float _pitch;
    private World? _world;
    private BlockRegistry? _registry;
    private ushort _selectedId;
    private BehaviorEngine? _engine;
    private IReadOnlyList<ushort> _placeable = System.Array.Empty<ushort>();

    /// <summary>Main から World と Registry を受け取る。設置するブロックは base:stone を初期値にする。</summary>
    public void Setup(World world, BlockRegistry registry, BehaviorEngine engine, IReadOnlyList<ushort> placeable)
    {
        _world = world;
        _registry = registry;
        _engine = engine;
        _placeable = placeable;
        if (registry.TryIdOf("base:stone", out var id)) _selectedId = id;
    }

    public override void _Ready() => Input.MouseMode = Input.MouseModeEnum.Captured;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            _yaw -= motion.Relative.X * MouseSensitivity;
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * MouseSensitivity, -1.5f, 1.5f);
            Rotation = new Vector3(_pitch, _yaw, 0);
        }
        else if (@event is InputEventMouseButton { Pressed: true } button && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (button.ButtonIndex == MouseButton.Left) EditBlock(place: false);
            else if (button.ButtonIndex == MouseButton.Right) EditBlock(place: true);
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Key1 })
        {
            CycleSelected();
        }
        else if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }

    public override void _Process(double delta)
    {
        var dir = Vector3.Zero;
        if (Input.IsKeyPressed(Key.W)) dir -= GlobalTransform.Basis.Z;
        if (Input.IsKeyPressed(Key.S)) dir += GlobalTransform.Basis.Z;
        if (Input.IsKeyPressed(Key.A)) dir -= GlobalTransform.Basis.X;
        if (Input.IsKeyPressed(Key.D)) dir += GlobalTransform.Basis.X;
        if (Input.IsKeyPressed(Key.Space)) dir += Vector3.Up;
        if (Input.IsKeyPressed(Key.Shift)) dir += Vector3.Down;
        if (dir != Vector3.Zero)
            GlobalPosition += dir.Normalized() * Speed * (float)delta;
    }

    /// <summary>設置するブロックを、places_block を持つアイテムのブロックの中で順に切り替える。</summary>
    private void CycleSelected()
    {
        if (_placeable.Count == 0) return;
        int i = -1;
        for (int k = 0; k < _placeable.Count; k++) if (_placeable[k] == _selectedId) { i = k; break; }
        _selectedId = _placeable[(i + 1) % _placeable.Count];
        GD.Print($"設置ブロック: {_registry!.Get(_selectedId).Name}");
    }

    /// <summary>設置するブロックの名前（"base:stone" など）。</summary>
    public string SelectedBlockName => _registry is null ? "" : _registry.Get(_selectedId).Name;

    /// <summary>視線の先のブロックの名前。何にも当たらなければ null。</summary>
    public string? LookBlockName()
    {
        if (RaycastLook() is not { } hit || _world is null || _registry is null) return null;
        return _registry.Get(_world.GetBlock(hit.Block)).Name;
    }

    /// <summary>視点を設定する。yawDegrees は 0 が北（-Z）で、正で左回り。</summary>
    public void SetLook(double yawDegrees, double pitchDegrees)
    {
        _yaw = Mathf.DegToRad((float)yawDegrees);
        _pitch = Mathf.DegToRad((float)pitchDegrees);
        Rotation = new Vector3(_pitch, _yaw, 0);
    }

    /// <summary>視線の先のブロックを探す。</summary>
    private RayHit? RaycastLook()
    {
        if (_world is null || _registry is null) return null;
        var o = GlobalPosition;
        var d = -GlobalTransform.Basis.Z;
        var registry = _registry;
        return VoxelRaycast.Cast(_world, new Vec3(o.X, o.Y, o.Z), new Vec3(d.X, d.Y, d.Z), ReachDistance,
            id => registry.Get(id).IsOpaque || registry.Get(id).Shape is not null);
    }

    /// <summary>視線の先のブロックを破壊（Air化）または設置する。編集は World.SetBlock のみで行う。</summary>
    private void EditBlock(bool place)
    {
        if (_world is null || _registry is null) return;
        var d = -GlobalTransform.Basis.Z;
        var hit = RaycastLook();
        if (hit is not { } h) return;

        // 動きを持つブロックへの右クリックは設置ではなく操作（Interact）にする
        if (place && _engine is not null && _world.GetBlock(h.Block) is var hitId && _registry.Get(hitId).Behavior is not null)
        {
            _engine.Interact(h.Block);
            return;
        }

        var target = place ? h.Adjacent : h.Block;
        // 視点がブロック内（Adjacent == Block）の場合は設置しない
        if (place && h.Adjacent == h.Block) return;
        // 未読込チャンクや高さ範囲外への SetBlock は例外になるため、事前に確認する
        if (target.Y < 0 || target.Y >= Chunk.Height || _world.GetChunk(target.Chunk) is null) return;

        if (place) _world.SetBlock(target, _selectedId, FacingMath.FromLook(d.X, d.Z));
        else _world.SetBlock(target, 0);
    }
}
