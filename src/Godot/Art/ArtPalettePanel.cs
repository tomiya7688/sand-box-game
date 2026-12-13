using Godot;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>16 色のボタンと現在色の表示。押すと session.SetColor を呼ぶだけ。</summary>
public partial class ArtPalettePanel : VBoxContainer
{
    private ArtEditorSession? _session;
    private Action? _changed;
    private ColorRect? _current;

    public void Setup(ArtEditorSession session, Action changed)
    {
        _session = session;
        _changed = changed;

        var header = new HBoxContainer();
        header.AddChild(new Label { Text = "Color" });
        _current = new ColorRect { CustomMinimumSize = new Vector2(32, 20) };
        header.AddChild(_current);
        AddChild(header);

        var grid = new GridContainer { Columns = 8 };
        foreach (ArtColor color in ArtPalette.Default)
        {
            ArtColor picked = color;
            var button = new Button { CustomMinimumSize = new Vector2(24, 24), FocusMode = FocusModeEnum.None };
            var style = new StyleBoxFlat { BgColor = ToGodot(picked) };
            button.AddThemeStyleboxOverride("normal", style);
            button.AddThemeStyleboxOverride("hover", style);
            button.AddThemeStyleboxOverride("pressed", style);
            button.Pressed += () =>
            {
                _session.SetColor(picked);
                _changed?.Invoke();
            };
            grid.AddChild(button);
        }
        AddChild(grid);
        Refresh();
    }

    public void Refresh()
    {
        if (_session is null || _current is null) return;
        _current.Color = ToGodot(_session.Color);
    }

    private static Color ToGodot(ArtColor c) => Color.Color8(c.R, c.G, c.B, c.A);
}
