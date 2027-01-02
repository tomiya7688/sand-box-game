using System;
using Godot;

namespace SandBox.GodotLayer;

/// <summary>
/// Esc で開くポーズのメニュー（「再開」「終了」）。時間と移動を止めている間だけ出す（#513）。
/// 開閉の決まりは Core の MouseCaptureState が持つ。ここは表示と、押されたボタンの通知だけ。
/// ボタンはキーボードのフォーカスを受けない（Space で押されて、意図せず終了しないように）。
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    /// <summary>「再開」が押された。</summary>
    public event Action? ResumeRequested;

    /// <summary>「終了」が押された。</summary>
    public event Action? QuitRequested;

    private Control? _root;

    public override void _Ready()
    {
        // 操作の一覧と HUD の上に重ねる
        Layer = 20;
        _root = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.5f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false,
        };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        center.AddChild(column);

        column.AddChild(ReadableLabel(new Label { Text = "ポーズ", HorizontalAlignment = HorizontalAlignment.Center }));
        column.AddChild(MenuButton("再開", () => ResumeRequested?.Invoke()));
        column.AddChild(MenuButton("終了", () => QuitRequested?.Invoke()));
        column.AddChild(ReadableLabel(new Label { Text = "Esc: 再開（時間と移動は止まっています）", HorizontalAlignment = HorizontalAlignment.Center }));
    }

    /// <summary>メニューを出す（true）か隠す（false）。出すのはポーズ中だけ。</summary>
    public void Show(bool on)
    {
        if (_root is not null && _root.Visible != on) _root.Visible = on;
    }

    private static Button MenuButton(string text, Action onPressed)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(220, 44), FocusMode = Control.FocusModeEnum.None };
        button.Pressed += onPressed;
        return button;
    }

    private static Label ReadableLabel(Label label)
    {
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.9f));
        label.AddThemeConstantOverride("outline_size", 4);
        label.AddThemeColorOverride("font_color", Colors.White);
        return label;
    }
}
