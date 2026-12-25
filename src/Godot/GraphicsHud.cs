using Godot;

namespace SandBox.GodotLayer;

/// <summary>画面の左上に短いメッセージを出す HUD。</summary>
public partial class GraphicsHud : CanvasLayer
{
    private Label? _label;
    private Label? _hintLabel;
    private Label? _selectionLabel;
    private double _remaining;

    public override void _Ready()
    {
        _label = new Label { Position = new Vector2(8, 8), Visible = false };
        AddChild(_label);
        _hintLabel = new Label { Position = new Vector2(8, 32), Visible = false };
        AddChild(_hintLabel);
        _selectionLabel = new Label { Position = new Vector2(8, 56), Visible = false };
        AddChild(_selectionLabel);
    }

    /// <summary>数字キーで選んでいる設置ブロックの名前を出す 1 行。null なら隠す。</summary>
    public void SetSelectionLine(string? text)
    {
        if (_selectionLabel is null) return;
        _selectionLabel.Visible = text is not null;
        if (text is not null && _selectionLabel.Text != text) _selectionLabel.Text = text;
    }

    /// <summary>左上の常時表示の 1 行（置く向きなど）を text に差し替える。null なら隠す。ShowMessage の一時表示とは別に持つ。</summary>
    public void SetHintLine(string? text)
    {
        if (_hintLabel is null) return;
        _hintLabel.Visible = text is not null;
        if (text is not null && _hintLabel.Text != text) _hintLabel.Text = text;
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
