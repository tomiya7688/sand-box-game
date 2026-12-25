using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>画面の左上に短いメッセージを出す HUD。左下には操作の一覧を常時出す。</summary>
public partial class GraphicsHud : CanvasLayer
{
    private Label? _label;
    private Label? _hintLabel;
    private Control? _crosshair;
    private Label? _controlsLabel;
    private Label? _selectionLabel;
    private double _remaining;

    public override void _Ready()
    {
        _label = new Label { Position = new Vector2(8, 8), Visible = false };
        AddChild(_label);
        _hintLabel = new Label { Position = new Vector2(8, 32), Visible = false };
        AddChild(_hintLabel);

        // 画面中央の照準。マウスが捕捉されているとき（視点を動かしているとき）だけ出す。入力は通さない。
        _crosshair = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _crosshair.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _crosshair.Draw += DrawCrosshair;
        _crosshair.Resized += _crosshair.QueueRedraw;
        AddChild(_crosshair);

        // 操作の一覧（#286）。文字は ControlsHelp（Core）から読む。左下に、下端を基準に上へ伸ばす。
        _controlsLabel = new Label { Text = string.Join("\n", ControlsHelp.Lines()) };
        _controlsLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _controlsLabel.GrowVertical = Control.GrowDirection.Begin;
        _controlsLabel.OffsetLeft = 8;
        _controlsLabel.OffsetBottom = -8;
        AddChild(_controlsLabel);

        // 数字キーで選んでいる設置ブロックの名前（左上、ヒント行の下）。
        _selectionLabel = new Label { Position = new Vector2(8, 56), Visible = false };
        AddChild(_selectionLabel);
    }

    /// <summary>中央に十字を描く。中心から少し離した 4 本の線で、中心は空けておく。</summary>
    private void DrawCrosshair()
    {
        if (_crosshair is null) return;
        var c = _crosshair.Size / 2f;
        const float gap = 4f;
        const float arm = 10f;
        var color = new Color(1f, 1f, 1f, 0.9f);
        _crosshair.DrawLine(c + new Vector2(-gap - arm, 0), c + new Vector2(-gap, 0), color, 2f);
        _crosshair.DrawLine(c + new Vector2(gap, 0), c + new Vector2(gap + arm, 0), color, 2f);
        _crosshair.DrawLine(c + new Vector2(0, -gap - arm), c + new Vector2(0, -gap), color, 2f);
        _crosshair.DrawLine(c + new Vector2(0, gap), c + new Vector2(0, gap + arm), color, 2f);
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
        if (_crosshair is not null) _crosshair.Visible = Input.MouseMode == Input.MouseModeEnum.Captured;
        if (_label is null || !_label.Visible) return;
        _remaining -= delta;
        if (_remaining <= 0) _label.Visible = false;
    }
}
