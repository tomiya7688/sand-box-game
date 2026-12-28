using System;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>
/// Esc で開くポーズメニュー。木が止まっている間も操作できるよう ProcessMode を Always にする。
/// 開いている間は Esc で閉じる（再開と同じ）。「設定」は準備中のため押せない。
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    private Action? _onResume;
    private Action? _onSaveAndQuit;
    private Control? _root;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Layer = 10;

        // 全面を覆う。背後のクリックはプレイヤーに届かせない
        _root = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var backdrop = new ColorRect { Color = new Color(0, 0, 0, 0.5f) };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(backdrop);

        var box = new VBoxContainer { CustomMinimumSize = new Vector2(240, 0) };
        box.SetAnchorsPreset(Control.LayoutPreset.Center);
        box.GrowHorizontal = Control.GrowDirection.Both;
        box.GrowVertical = Control.GrowDirection.Both;
        _root.AddChild(box);

        var title = new Label { Text = "ポーズ", HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(title);

        var resume = new Button { Text = "再開" };
        resume.Pressed += () => _onResume?.Invoke();
        box.AddChild(resume);

        var saveAndQuit = new Button { Text = "保存して終了" };
        saveAndQuit.Pressed += () => _onSaveAndQuit?.Invoke();
        box.AddChild(saveAndQuit);

        var settings = new Button { Text = "設定（準備中）", Disabled = true };
        box.AddChild(settings);
    }

    /// <summary>メニューの押下と Esc の処理先を決める。</summary>
    public void Setup(Action onResume, Action onSaveAndQuit)
    {
        _onResume = onResume;
        _onSaveAndQuit = onSaveAndQuit;
    }

    /// <summary>メニューの表示を切り替える。プレイヤーのポーズ状態に合わせて呼ぶ。</summary>
    public void SetOpen(bool shown)
    {
        if (_root is not null) _root.Visible = shown;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // メニューが開いている間の Esc は再開（プレイヤー側は木が止まっているため届かない）
        if (_root is { Visible: true }
            && @event is InputEventKey { Keycode: Key.Escape } esc
            && EscapeKeyFilter.ShouldHandle(esc.Pressed, esc.Echo))
        {
            _onResume?.Invoke();
        }
    }
}
