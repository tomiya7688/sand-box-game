using System.Collections.Generic;

namespace SandBox.Core;

/// <summary>
/// 左下の操作説明の表示状態（Godot 非依存）。既定は「F1: 操作を表示」の 1 行だけにして、画面を覆わない。
/// F1 で全部の一覧に切り替え、もう一度 F1 で 1 行に戻す。
/// </summary>
public sealed class ControlsHelpPanel
{
    /// <summary>全部の一覧を出しているか。既定は false（1 行だけ）。</summary>
    public bool Expanded { get; private set; }

    /// <summary>今の表示状態で画面に出す行。</summary>
    public IReadOnlyList<string> Lines => Expanded ? ControlsHelp.Lines() : new[] { ControlsHelp.CollapsedLine };

    /// <summary>表示と非表示を切り替え、切り替え後に全部の一覧を出しているかを返す。</summary>
    public bool Toggle() => Expanded = !Expanded;
}
