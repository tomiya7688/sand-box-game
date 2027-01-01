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
    /// <summary>左下の操作説明の表示状態。既定は F1 の 1 行（画面を覆わない）。F1 で切り替える。</summary>
    private readonly ControlsHelpPanel _controlsPanel = new();
    private Label? _selectionLabel;
    private Label? _statLabel;
    private double _remaining;
    private HBoxContainer? _itemBar;
    private readonly List<StyleBoxFlat> _slotStyles = new();
    private Func<int?>? _selectedSlot;
    private int? _shownSlot;

    /// <summary>アイテムバーの枠の大きさ（ピクセル）。枠の中身は固定の大きさで、長い名前は枠の中で切る（#263）。</summary>
    private const float SlotWidth = 88f;
    private const float SlotHeight = 64f;
    /// <summary>画面の下端からアイテムバーまでの間隔。</summary>
    private const float BarBottomMargin = 8f;
    /// <summary>操作の一覧とアイテムバーの間の間隔。一覧はバーより上に置き、重ならないようにする（#531）。</summary>
    private const float ControlsGap = 8f;
    /// <summary>枠の中のブロックの絵の辺の長さ（ピクセル）。絵は枠の中央に置く。</summary>
    private const float IconSize = 24f;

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

        // 操作の一覧（#286）。文字は ControlsHelp（Core）から読む。既定は F1 の 1 行。左下に、下端を基準に上へ伸ばす。
        _controlsLabel = ReadableLabel(new Label { Text = string.Join("\n", _controlsPanel.Lines) });
        _controlsLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _controlsLabel.GrowVertical = Control.GrowDirection.Begin;
        _controlsLabel.OffsetLeft = 8;
        // 操作の一覧は、アイテムバーの上に置く（下端をバーの上端より上へ。バーと重ねない。#531）
        _controlsLabel.OffsetBottom = -(BarBottomMargin + SlotHeight + ControlsGap);
        AddChild(_controlsLabel);

        // 数字キーで選んでいる設置ブロックの名前（左上、ヒント行の下）。
        _selectionLabel = NewTopLeftLine(new Vector2(8, 56));
        AddChild(_selectionLabel);

        // 体力と空腹などの数値。右上に、右端を基準に左へ伸ばす。
        _statLabel = ReadableLabel(new Label { Visible = false });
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

    /// <summary>F1 で操作説明を全部の一覧と 1 行（F1 の案内）の間で切り替える（既定は 1 行）。他の入力は通す。</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 } f1
            && ShortcutModifiers.IsNoModifier(f1.CtrlPressed, f1.MetaPressed, f1.ShiftPressed, f1.AltPressed))
        {
            _controlsPanel.Toggle();
            if (_controlsLabel is not null) _controlsLabel.Text = string.Join("\n", _controlsPanel.Lines);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// 左上の 1 行。幅を画面の半分までに決め、入りきらない文は折り返す（#207）。長い ID（折り返し位置の無い文字列）も途中で折る。
    /// </summary>
    private static Label NewTopLeftLine(Vector2 position) => ReadableLabel(new Label
    {
        Position = position,
        Visible = false,
        AutowrapMode = TextServer.AutowrapMode.Arbitrary,
        CustomMinimumSize = new Vector2(MaxLineWidth, 0),
    });

    /// <summary>
    /// 空の上（明るい空、地平）でも読めるよう、文字に濃い縁取りを付ける（#266）。暗幕は使わず、ゲームの画面を覆わない。
    /// 縁取りの色と太さは Core の値ではなく、ここだけで決める（見た目の判断。画面で未確認: NOT RUN）。
    /// </summary>
    private static Label ReadableLabel(Label label)
    {
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.9f));
        label.AddThemeConstantOverride("outline_size", HudOutlineSize);
        label.AddThemeColorOverride("font_color", Colors.White);
        return label;
    }

    /// <summary>HUD の文字の縁取りの太さ（ピクセル）。</summary>
    private const int HudOutlineSize = 4;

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
    /// 画面下中央のアイテムバーを作り直す。blocks は枠の順（1 枠 = 1 ブロック。Block はブロック ID、Icon はその絵。作れなければ null）、
    /// selectedSlot は今選んでいる枠 index（無ければ null）。枠の中: 数字（操作用の 2・3 は「操作」と付く）、ブロックの絵、名前（#263）。
    /// 枠は毎フレーム見て、選択が変わったときだけ強調を付け替える。
    /// </summary>
    public void SetItemBar(IReadOnlyList<(string Block, Texture2D? Icon)> blocks, Func<int?> selectedSlot)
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
        _itemBar.OffsetBottom = -BarBottomMargin;
        _itemBar.AddThemeConstantOverride("separation", 4);
        AddChild(_itemBar);

        for (int i = 0; i < blocks.Count; i++)
        {
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0, 0, 0, 0.55f),
                BorderColor = new Color(0.6f, 0.6f, 0.6f, 0.9f),
                BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            };
            _slotStyles.Add(style);
            var slot = new PanelContainer { CustomMinimumSize = new Vector2(SlotWidth, SlotHeight) };
            slot.AddThemeStyleboxOverride("panel", style);
            var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            column.AddThemeConstantOverride("separation", 1);
            column.AddChild(NewSlotText(ItemBarSlots.KeyLabel(i), 12));
            column.AddChild(new TextureRect
            {
                Texture = blocks[i].Icon,
                CustomMinimumSize = new Vector2(IconSize, IconSize),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            column.AddChild(NewSlotText(ItemBarSlots.DisplayName(blocks[i].Block), 11));
            slot.AddChild(column);
            _itemBar.AddChild(slot);
        }
    }

    /// <summary>枠の中の 1 行。幅は枠に合わせて固定し、入りきらない文は右で切る（枠が広がって隣を押さない。#263）。</summary>
    private static Label NewSlotText(string text, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            ClipText = true,
            CustomMinimumSize = new Vector2(SlotWidth - 8f, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.9f));
        label.AddThemeConstantOverride("outline_size", 2);
        return label;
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
