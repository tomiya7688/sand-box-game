using System.Collections.Generic;
using System.Linq;

namespace SandBox.Core;

/// <summary>画面に出す操作の一行（キーの表記と、その働き）。</summary>
public readonly record struct ControlHelpEntry(string Keys, string Action);

/// <summary>
/// 操作の説明の一覧。Godot 非依存。画面の操作説明はここだけを読む。
/// 実際のキー処理は src/Godot/PlayerController.cs と src/Godot/Main.cs（F1 は src/Godot/GraphicsHud.cs）にあり、
/// ここの表記と食い違わないように、キーを変えるときは両方を直す。
/// </summary>
public static class ControlsHelp
{
    /// <summary>世界の操作。出す順に並べる。</summary>
    public static IReadOnlyList<ControlHelpEntry> Entries { get; } = new[]
    {
        new ControlHelpEntry("F1", "操作の一覧を表示／隠す（既定は F1 の 1 行だけ）"),
        new ControlHelpEntry("WASD", "歩く・飛ぶ（Ctrl か W 2 回押しで走る）"),
        new ControlHelpEntry("Space / Shift", "ジャンプ・上へ / 下へ（はしごは上る / 止まる）。歩行中の Shift はしゃがみ（ゆっくり歩き、縁で止まる）。Space 2 回押しで飛行の切り替え"),
        new ControlHelpEntry("1, 4〜9", "持ち物の枠を選ぶ（走行中は Ctrl を押したままでも選ぶ）"),
        new ControlHelpEntry("左クリック", "視線の先のブロックを壊す"),
        new ControlHelpEntry("右クリック", "視線の先に置く。操作できるブロック（扉・レバーなど）の上では操作する（しゃがみ中は操作せず置く）"),
        new ControlHelpEntry("中クリック", "視線の先のブロックの枠を選ぶ"),
        new ControlHelpEntry("2", "構造物モードの切り替え"),
        new ControlHelpEntry("Tab", "構造物を切り替える（構造物モード中）"),
        new ControlHelpEntry("R", "構造物を回す（構造物モード中）"),
        new ControlHelpEntry("3", "角を置く（構造物モード中。二つ目で範囲をコピーとして保存し、選ぶ）。通常モードでは枠 3 を選ぶ"),
        new ControlHelpEntry("Q", "置く位置の予告を切り替える"),
        new ControlHelpEntry("G", "置く高さを固定する（もう一度で解除。固定中は空中にも置ける）"),
        new ControlHelpEntry("X", "断面を切り替える（目の高さより上を隠す。表示だけ）"),
        new ControlHelpEntry("PageUp / PageDown", "断面の段を上げる／下げる（断面中）"),
        new ControlHelpEntry("Ctrl+Z", "直前の配置を元に戻す"),
        new ControlHelpEntry("Ctrl+Y", "元に戻した操作をやり直す"),
        new ControlHelpEntry("F2", "描画の段階を切り替える"),
        new ControlHelpEntry("F4", "アートエディタを開く／閉じる"),
        new ControlHelpEntry("Esc", "ポーズのメニューを開く／閉じる（開いている間は時間と移動が止まる。再開・終了を選ぶ）"),
    };

    /// <summary>一覧を隠しているときに出す 1 行（F1 の案内）。</summary>
    public const string CollapsedLine = "F1: 操作を表示";

    /// <summary>画面に出す一行ずつの文字列（「キー: 働き」）。</summary>
    public static IReadOnlyList<string> Lines() =>
        Entries.Select(e => $"{e.Keys}: {e.Action}").ToList();
}
