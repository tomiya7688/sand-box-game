using System;
using System.Collections.Generic;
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
    private Label? _statLabel;
    private double _remaining;
    private HBoxContainer? _itemBar;
    private readonly List<StyleBoxFlat> _slotStyles = new();
    private Func<int?>? _selectedSlot;
    private int? _shownSlot;

    public override void _Ready()
    {
        _label = NewTopLeftLine(new Vector2(8, 8));
        AddChild(_label);
        _hintLabel = NewTopLeftLine(new Vector2(8, 32));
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
        _selectionLabel = NewTopLeftLine(new Vector2(8, 56));
        AddChild(_selectionLabel);

        // 体力と空腹などの数値。右上に、右端を基準に左へ伸ばす。
        _statLabel = new Label { Visible = false };
        _statLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _statLabel.GrowHorizontal = Control.GrowDirection.Begin;
        _statLabel.OffsetRight = -8;
        _statLabel.OffsetTop = 8;
        AddChild(_statLabel);
    }

    /// <summary>右上の数値の行。空文字なら隠す。</summary>
    public void SetStatLine(string text)
    {
        if (_statLabel is null) return;
        _statLabel.Visible = text.Length > 0;
        if (_statLabel.Text != text) _statLabel.Text = text;
    }

    /// <summary>
    /// 左上の 1 行。幅を画面の半分までに決め、入りきらない文は折り返す（#207）。長い ID（折り返し位置の無い文字列）も途中で折る。
    /// </summary>
    private static Label NewTopLeftLine(Vector2 position) => new()
    {
        Position = position,
        Visible = false,
        AutowrapMode = TextServer.AutowrapMode.Arbitrary,
        CustomMinimumSize = new Vector2(MaxLineWidth, 0),
    };

    /// <summary>左上の文の最大幅（ピクセル）。画面の右端で切れないよう、これを超えたら折り返す。</summary>
    private const float MaxLineWidth = 560f;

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

    /// <summary>
    /// 画面下中央のアイテムバーを作り直す。names は枠の順（1 枠 = 1 ブロック）、selectedSlot は今選んでいる枠 index（無ければ null）。
    /// 枠は毎フレーム見て、選択が変わったときだけ強調を付け替える。
    /// </summary>
    public void SetItemBar(IReadOnlyList<string> names, Func<int?> selectedSlot)
    {
        if (_itemBar is not null)
        {
            _itemBar.QueueFree();
            _itemBar = null;
        }
        _slotStyles.Clear();
        _selectedSlot = selectedSlot;
        _shownSlot = null;

        _itemBar = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _itemBar.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        _itemBar.GrowHorizontal = Control.GrowDirection.Both;
        _itemBar.GrowVertical = Control.GrowDirection.Begin;
        _itemBar.OffsetBottom = -8;
        _itemBar.AddThemeConstantOverride("separation", 4);
        AddChild(_itemBar);

        for (int i = 0; i < names.Count; i++)
        {
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0, 0, 0, 0.55f),
                BorderColor = new Color(0.6f, 0.6f, 0.6f, 0.9f),
                BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            };
            _slotStyles.Add(style);
            var slot = new PanelContainer { CustomMinimumSize = new Vector2(72, 44) };
            slot.AddThemeStyleboxOverride("panel", style);
            slot.AddChild(new Label
            {
                Text = $"{i + 1}\n{names[i]}",
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.Off,
            });
            _itemBar.AddChild(slot);
        }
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
        RefreshItemBarSelection();
        // 置く向きの行は折り返すと高さが変わるので、選択中の名前の行はその下に置く（重ならないように）
        if (_selectionLabel is not null && _hintLabel is not null)
            _selectionLabel.Position = new Vector2(8, _hintLabel.Visible ? _hintLabel.Position.Y + _hintLabel.Size.Y + 4 : 32);
        if (_label is null || !_label.Visible) return;
        _remaining -= delta;
        if (_remaining <= 0) _label.Visible = false;
    }

    /// <summary>選択中の枠だけ太い明るい枠線にする。変わったときだけ書き換える。</summary>
    private void RefreshItemBarSelection()
    {
        if (_selectedSlot is null) return;
        int? selected = _selectedSlot();
        if (selected == _shownSlot) return;
        _shownSlot = selected;
        for (int i = 0; i < _slotStyles.Count; i++)
        {
            bool on = selected == i;
            var style = _slotStyles[i];
            style.BorderColor = on ? new Color(1f, 0.85f, 0.2f) : new Color(0.6f, 0.6f, 0.6f, 0.9f);
            int width = on ? 3 : 1;
            style.BorderWidthLeft = width;
            style.BorderWidthRight = width;
            style.BorderWidthTop = width;
            style.BorderWidthBottom = width;
        }
    }
}
