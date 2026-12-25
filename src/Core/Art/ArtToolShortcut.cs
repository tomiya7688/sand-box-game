namespace SandBox.Core.Art;

/// <summary>
/// アートエディタのツール切り替えキー（B/E/G/I）の判定。Godot 非依存。
/// 修飾キー（Ctrl / Command）は結果を変えない。修飾キー付きでも同じツールを選ぶ。
/// Ctrl+Z などの修飾付き操作は、この判定の対象外（呼び出し側で扱う）。
/// </summary>
public static class ArtToolShortcut
{
    /// <summary>
    /// 押された文字キー（大文字 A〜Z）からツールを返す。対象外のキーは null。
    /// </summary>
    public static ArtEditorTool? ToolFor(char key, bool ctrl, bool meta) => key switch
    {
        'B' => ArtEditorTool.Brush,
        'E' => ArtEditorTool.Eraser,
        'G' => ArtEditorTool.Fill,
        'I' => ArtEditorTool.Eyedropper,
        _ => null,
    };
}
