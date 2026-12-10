using Godot;

namespace SandBox.GodotLayer;

/// <summary>WASD + マウスで動く簡易フライカメラ。</summary>
public partial class PlayerController : Camera3D
{
    [Export] public float Speed { get; set; } = 12f;
    [Export] public float MouseSensitivity { get; set; } = 0.003f;

    private float _yaw;
    private float _pitch;

    public override void _Ready() => Input.MouseMode = Input.MouseModeEnum.Captured;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            _yaw -= motion.Relative.X * MouseSensitivity;
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * MouseSensitivity, -1.5f, 1.5f);
            Rotation = new Vector3(_pitch, _yaw, 0);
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
}
