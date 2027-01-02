using System.Collections.Generic;

namespace SandBox.Core;

/// <summary>移動に使うキー（WASD・Space・Shift・Ctrl）。Godot 非依存。</summary>
public enum MoveKey
{
    Forward,
    Back,
    Left,
    Right,
    Up,
    Down,
    /// <summary>走る（Ctrl）。向きには含めない。</summary>
    Sprint,
}

/// <summary>
/// 移動の向き。各軸は -1・0・+1。Walk は前（+1）と後ろ（-1）、Strafe は右（+1）と左（-1）、Vertical は上（+1）と下（-1）。
/// 反対向きのキーを同時に押すと 0 になる（打ち消し合う。Space と Shift の同時押しも 0。#225 の判断）。
/// </summary>
public readonly record struct MoveIntent(int Walk, int Strafe, int Vertical)
{
    public bool IsZero => Walk == 0 && Strafe == 0 && Vertical == 0;
}

/// <summary>
/// 押されている移動キーの集まり。Godot 非依存。
/// Godot の Input.IsKeyPressed は、ウィンドウのフォーカスを外したときに離しが届かず、押しっぱなしのまま残ることがある（#136）。
/// そのため押下状態は入力イベントから自前で持ち、フォーカスの変化・エディタの開閉では Clear() で全部離した扱いにする。
/// </summary>
public sealed class MovementKeys
{
    private readonly HashSet<MoveKey> _held = new();

    /// <summary>キーの押下（true）か離し（false）を記録する。</summary>
    public void Set(MoveKey key, bool pressed)
    {
        if (pressed) _held.Add(key);
        else _held.Remove(key);
    }

    /// <summary>全部のキーを離した扱いにする。</summary>
    public void Clear() => _held.Clear();

    /// <summary>そのキーが押されたままか。</summary>
    public bool IsHeld(MoveKey key) => _held.Contains(key);

    /// <summary>今の押下状態からの移動の向き。</summary>
    public MoveIntent Intent() => new(
        Axis(MoveKey.Forward, MoveKey.Back),
        Axis(MoveKey.Right, MoveKey.Left),
        Axis(MoveKey.Up, MoveKey.Down));

    private int Axis(MoveKey plus, MoveKey minus) =>
        (IsHeld(plus) ? 1 : 0) - (IsHeld(minus) ? 1 : 0);
}
