using Godot;

namespace SandBox.GodotLayer;

/// <summary>画面の左上に短いメッセージを出す HUD。</summary>
public partial class GraphicsHud : CanvasLayer
{
    private Label? _label;
    private double _remaining;

    public override void _Ready()
    {
        _label = new Label { Position = new Vector2(8, 8), Visible = false };
        AddChild(_label);
    }

    /// <summary>左上の Label に text を出し、seconds 秒後に隠す。GD.Print も呼ぶ。</summary>
    public void ShowMessage(string text, double seconds = 3.0)
    {
        GD.Print(text);
        if (_label is null) return;
        _label.Text = text;
        _label.Visible = true;
        _remaining = seconds;
    }

    public override void _Process(double delta)
    {
        if (_label is null || !_label.Visible) return;
        _remaining -= delta;
        if (_remaining <= 0) _label.Visible = false;
    }
}
