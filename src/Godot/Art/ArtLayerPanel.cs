using Godot;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>レイヤー一覧（選択・表示切替・追加・削除・上下）。押すと session の対応する操作を呼ぶだけ。</summary>
public partial class ArtLayerPanel : VBoxContainer
{
    private ArtEditorSession? _session;
    private Action? _changed;
    private Action<string>? _report;
    private VBoxContainer? _list;
    private string? _lastSignature;

    /// <param name="report">操作が拒否されたときの理由を画面へ出す先。</param>
    public void Setup(ArtEditorSession session, Action changed, Action<string> report)
    {
        _session = session;
        _changed = changed;
        _report = report;

        AddChild(new Label { Text = "Layers" });
        _list = new VBoxContainer();
        AddChild(_list);

        var row = new HBoxContainer();
        row.AddChild(MakeButton("+", "Add layer", () => _session.AddLayer(NextLayerName())));
        row.AddChild(MakeButton("-", "Remove layer", () => _session.RemoveLayer()));
        row.AddChild(MakeButton("Up", "Move up", () => _session.MoveLayer(LayerMove.Up)));
        row.AddChild(MakeButton("Down", "Move down", () => _session.MoveLayer(LayerMove.Down)));
        AddChild(row);
        Refresh();
    }

    public void Refresh()
    {
        if (_session is null || _list is null) return;

        // レイヤーの名前・順番・表示・選択が前回と同じなら、行を作り直さない。
        string signature = BuildSignature(_session.Canvas);
        if (signature == _lastSignature) return;
        _lastSignature = signature;

        foreach (Node child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

        ArtCanvas canvas = _session.Canvas;
        IReadOnlyList<string> names = canvas.LayerNames;
        // 上のレイヤーを一覧の上に出す（Core は下から上の順）。
        for (int i = names.Count - 1; i >= 0; i--)
        {
            string name = names[i];
            var row = new HBoxContainer();
            var eye = new CheckBox
            {
                Text = "",
                ButtonPressed = canvas.IsLayerVisible(name),
                FocusMode = FocusModeEnum.None,
                TooltipText = "Visible",
            };
            eye.Toggled += on => Run(() => _session.SetLayerVisible(on, name));
            row.AddChild(eye);

            var select = new Button
            {
                Text = name,
                ToggleMode = true,
                ButtonPressed = name == canvas.ActiveLayerName,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.None,
            };
            select.Pressed += () => Run(() => _session.SelectLayer(name));
            row.AddChild(select);
            _list.AddChild(row);
        }
    }

    private static string BuildSignature(ArtCanvas canvas)
    {
        var builder = new System.Text.StringBuilder();
        builder.Append(canvas.ActiveLayerName).Append('\n');
        foreach (string name in canvas.LayerNames)
        {
            builder.Append(canvas.IsLayerVisible(name) ? '1' : '0').Append(name).Append('\n');
        }
        return builder.ToString();
    }

    private Button MakeButton(string text, string tooltip, Action action)
    {
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = FocusModeEnum.None };
        button.Pressed += () => Run(action);
        return button;
    }

    // 上限・最後の 1 枚の削除などは Core が例外で拒否する。画面に理由を出して続ける。
    private void Run(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            _report?.Invoke(ex.Message);
        }
        // パネルを押した後は、トグルの見た目を Core の状態に戻すため必ず作り直す。
        _lastSignature = null;
        _changed?.Invoke();
    }

    private string NextLayerName()
    {
        HashSet<string> used = new(_session!.Canvas.LayerNames);
        for (int n = 1; ; n++)
        {
            string candidate = $"layer{n}";
            if (!used.Contains(candidate)) return candidate;
        }
    }
}
