using Godot;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>
/// アートエディタの画面。ArtEditorSession を呼ぶだけの薄い層で、配置・描画・入力の翻訳だけを持つ。
/// </summary>
public partial class ArtEditorScreen : CanvasLayer
{
    private ArtEditorSession? _session;
    private Control? _root;
    private ArtCanvasView? _canvasView;
    private ArtPalettePanel? _palette;
    private ArtLayerPanel? _layers;
    private ArtSavePanel? _save;
    private Label? _hint;
    private OptionButton? _sizeOption;
    private readonly Dictionary<ArtEditorTool, Button> _toolButtons = new();
    // 辺の選択を最後に今の絵へ合わせたときの辺（#498）
    private int _syncedSize = -1;

    public bool IsOpen => _root is { Visible: true };

    public override void _Ready()
    {
        Layer = 100;
    }

    /// <summary>セッションと保存先を渡して UI を組み立てる。最初は閉じている。</summary>
    public void Setup(ArtEditorSession session, SaveRoots saveRoots)
    {
        _session = session;

        _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop, Visible = false };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var background = new ColorRect { Color = new Color(0.12f, 0.12f, 0.14f, 0.96f) };
        background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        background.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(background);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{edge}", 12);
        }
        _root.AddChild(margin);

        var outer = new VBoxContainer();
        margin.AddChild(outer);

        // 上: ツールボタン 4 つ
        var toolbar = new HBoxContainer();
        AddToolButton(toolbar, ArtEditorTool.Brush, "Brush");
        AddToolButton(toolbar, ArtEditorTool.Eraser, "Eraser");
        AddToolButton(toolbar, ArtEditorTool.Fill, "Fill");
        AddToolButton(toolbar, ArtEditorTool.Eyedropper, "Eyedropper");
        AddSizeControls(toolbar);
        outer.AddChild(toolbar);

        // 中: 左にキャンバス、右にパネル
        var middle = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        outer.AddChild(middle);

        _canvasView = new ArtCanvasView();
        _canvasView.Setup(session, Refresh);
        middle.AddChild(_canvasView);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(240, 0) };
        middle.AddChild(side);
        _palette = new ArtPalettePanel();
        side.AddChild(_palette);
        _palette.Setup(session, Refresh);
        _layers = new ArtLayerPanel();
        side.AddChild(_layers);
        _layers.Setup(session, Refresh, ShowHint);
        _save = new ArtSavePanel();
        side.AddChild(_save);
        _save.Setup(session, Refresh, saveRoots);

        // 下: 1 行ヒント
        _hint = new Label();
        outer.AddChild(_hint);
        ShowHint(DefaultHint);

        Refresh();
    }

    private const string DefaultHint =
        "L-click: draw / R-click: erase   B E G I: tools   Ctrl+Z: undo   Ctrl+Y: redo   F4: close";

    /// <summary>
    /// ツールとアンドゥのキー。LineEdit にフォーカスがある間はここへ届かないので、文字入力は化けない。
    /// 閉じている間は何もしない。
    /// </summary>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsOpen || _session is null) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        bool handled = true;
        // 名前欄（LineEdit）に文字入力の焦点があるときは、道具のキーを使わない（#498）。
        // 修飾付きの文字（Ctrl+B など）は LineEdit が消費しないため、ここまで届いて道具が変わってしまう。
        bool typing = GetViewport().GuiGetFocusOwner() is LineEdit;
        // ツールキー（B/E/G/I）は修飾キーの有無に関係なく同じツールを選ぶ（判定は Core の ArtToolShortcut）。
        if (!typing && ArtToolShortcut.ToolFor(LetterOf(key.Keycode), key.CtrlPressed, key.MetaPressed) is { } tool)
        {
            _session.SetTool(tool);
        }
        else if (key.Keycode == Key.Z && key.ShiftPressed && ShortcutModifiers.IsPrimary(key.CtrlPressed, key.MetaPressed))
        {
            // Ctrl/Cmd+Shift+Z はやり直し。Shift を含むので IsPrimaryAlone の枝には入れない。
            _session.Redo();
        }
        else if (ShortcutModifiers.IsPrimaryAlone(key.CtrlPressed, key.MetaPressed, key.ShiftPressed, key.AltPressed, OS.GetName() == "macOS"))
        {
            switch (key.Keycode)
            {
                case Key.Z: _session.Undo(); break;
                case Key.Y: _session.Redo(); break;
                // 名前が有効なときだけ保存する。無効なら何もせず、キーはそのまま通す。
                case Key.S: handled = _save?.TrySave() ?? false; break;
                default: handled = false; break;
            }
        }
        else
        {
            handled = false;
        }
        if (!handled) return;
        Refresh();
        GetViewport().SetInputAsHandled();
    }

    /// <summary>Godot のキーを大文字の文字に直す（A〜Z 以外は '\0'）。判定は Core 側で行う。</summary>
    private static char LetterOf(Key keycode) =>
        keycode >= Key.A && keycode <= Key.Z ? (char)('A' + (keycode - Key.A)) : '\0';

    public void Open()
    {
        if (_root is null) return;
        _root.Visible = true;
        // 別の経路で保存・削除された絵も一覧に出るよう、開くたびに読み直す。
        _save?.ReloadNames();
        Refresh();
    }

    public void Close()
    {
        _session?.Close();
        // 焦点が名前欄に残ると、閉じた後の 1/Q/R などの入力が文字になって消える（#370）
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        if (_root is not null) _root.Visible = false;
    }

    /// <summary>session の状態が変わるたびに呼ぶ。画面を作り直す。</summary>
    public void Refresh()
    {
        if (_session is null) return;
        foreach ((ArtEditorTool tool, Button button) in _toolButtons)
        {
            button.SetPressedNoSignal(tool == _session.Tool);
        }
        // 読み込みなどで別の辺の絵が来たときに、辺の選択を今の絵に合わせる。
        // 絵の辺が変わったときだけ合わせる（#498）。毎回合わせると、選んだが確定していない辺が消える。
        if (_sizeOption is not null && _session.Canvas.Size != _syncedSize)
        {
            _syncedSize = _session.Canvas.Size;
            int index = IndexOfSize(_syncedSize);
            if (index >= 0) _sizeOption.Select(index);
        }
        _palette?.Refresh();
        _layers?.Refresh();
        _canvasView?.QueueRedraw();
    }

    private void AddToolButton(HBoxContainer parent, ArtEditorTool tool, string text)
    {
        var button = new Button { Text = text, ToggleMode = true, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += () =>
        {
            _session!.SetTool(tool);
            Refresh();
        };
        _toolButtons[tool] = button;
        parent.AddChild(button);
    }

    // 作成時の辺の選択（OptionButton）と「新規作成」ボタン。ツールボタンの行の末尾に並べる。
    private void AddSizeControls(HBoxContainer parent)
    {
        parent.AddChild(new Label { Text = "Size" });

        _sizeOption = new OptionButton { FocusMode = Control.FocusModeEnum.None };
        foreach (int size in ArtCanvas.AllowedSizes)
        {
            _sizeOption.AddItem(size.ToString(), size);
        }
        _sizeOption.Select(IndexOfSize(ArtCanvas.DefaultSize));
        parent.AddChild(_sizeOption);

        var newButton = new Button { Text = "New", FocusMode = Control.FocusModeEnum.None };
        newButton.Pressed += () =>
        {
            int size = ArtCanvas.AllowedSizes[_sizeOption!.Selected];
            // 読み込みと同じく、未保存の絵があれば一度警告する（Issue #189）
            if (!_session!.ConfirmDiscard(ArtDiscardAction.New))
            {
                ShowHint("保存していない絵があります。もう一度 New を押すと、破棄して新規作成します");
                return;
            }
            _session!.NewCanvas(size);
            Refresh();
            ShowHint($"新規作成: {size}x{size}");
        };
        parent.AddChild(newButton);
    }

    // 辺が選べる辺の何番目か（無ければ -1）。
    private static int IndexOfSize(int size)
    {
        IReadOnlyList<int> sizes = ArtCanvas.AllowedSizes;
        for (int i = 0; i < sizes.Count; i++)
        {
            if (sizes[i] == size) return i;
        }
        return -1;
    }

    private void ShowHint(string text)
    {
        if (_hint is not null) _hint.Text = text;
    }
}
