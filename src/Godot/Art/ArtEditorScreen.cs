using Godot;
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
    private readonly Dictionary<ArtEditorTool, Button> _toolButtons = new();

    public bool IsOpen => _root is { Visible: true };

    public override void _Ready()
    {
        Layer = 100;
    }

    /// <summary>セッションを渡して UI を組み立てる。最初は閉じている。</summary>
    public void Setup(ArtEditorSession session)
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
        _save.Setup(session, Refresh);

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
        if (key.CtrlPressed)
        {
            switch (key.Keycode)
            {
                case Key.Z when key.ShiftPressed: _session.Redo(); break;
                case Key.Z: _session.Undo(); break;
                case Key.Y: _session.Redo(); break;
                // 名前が有効なときだけ保存する。無効なら何もせず、キーはそのまま通す。
                case Key.S: handled = _save?.TrySave() ?? false; break;
                default: handled = false; break;
            }
        }
        else
        {
            switch (key.Keycode)
            {
                case Key.B: _session.SetTool(ArtEditorTool.Brush); break;
                case Key.E: _session.SetTool(ArtEditorTool.Eraser); break;
                case Key.G: _session.SetTool(ArtEditorTool.Fill); break;
                case Key.I: _session.SetTool(ArtEditorTool.Eyedropper); break;
                default: handled = false; break;
            }
        }
        if (!handled) return;
        Refresh();
        GetViewport().SetInputAsHandled();
    }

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

    private void ShowHint(string text)
    {
        if (_hint is not null) _hint.Text = text;
    }
}
