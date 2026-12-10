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

    /// <summary>Main から World と Registry を受け取る。設置するブロックは base:stone を初期値にする。</summary>
    public void Setup(World world, BlockRegistry registry)
    {
        _world = world;
        _registry = registry;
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

    /// <summary>視線の先のブロックを破壊（Air化）または設置する。編集は World.SetBlock のみで行う。</summary>
    private void EditBlock(bool place)
    {
        if (_world is null || _registry is null) return;
        var o = GlobalPosition;
        var d = -GlobalTransform.Basis.Z;
        var registry = _registry;
        var hit = VoxelRaycast.Cast(_world, new Vec3(o.X, o.Y, o.Z), new Vec3(d.X, d.Y, d.Z), ReachDistance,
            id => registry.Get(id).IsOpaque);
        if (hit is not { } h) return;

        var target = place ? h.Adjacent : h.Block;
        // 視点がブロック内（Adjacent == Block）の場合は設置しない
        if (place && h.Adjacent == h.Block) return;
        // 未読込チャンクや高さ範囲外への SetBlock は例外になるため、事前に確認する
        if (target.Y < 0 || target.Y >= Chunk.Height || _world.GetChunk(target.Chunk) is null) return;

        _world.SetBlock(target, place ? _selectedId : (ushort)0);
    }
}
