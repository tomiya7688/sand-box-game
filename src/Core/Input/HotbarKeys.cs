namespace SandBox.Core;

/// <summary>
/// 数字キー（と テンキー）で持ち物の枠を選ぶときの、キーから枠 index への対応。Godot 非依存。
/// 枠 index は 0 始まり（キー 1 が 0、キー 9 が 8）。
/// 規則:
///  - キー 2 は構造物モードの切り替えに使うので、通常の数字キーでは枠を選ばない（枠 index 1 はテンキーの 2 で選ぶ）。
///  - キー 3 は構造物モード中は角を置く操作。通常モードでは枠 index 2 を選ぶ。
///  - テンキーの 1〜9 は、どのモードでも枠 1〜9 を選ぶ（2・3 を含む）。
///  - Ctrl・Command・Shift・Alt が 1 つでも押されていれば、枠は選ばない（Ctrl+数字の誤作動を防ぐ。#136）。
///  - ただし走行中（running）の Ctrl は走りのキーなので、数字の修飾には数えない（#534。Minecraft と同じ）。
/// 範囲外の枠（バーに無い枠）かどうかは PlaceableSlots.AtSlot が決める。ここは「どの枠を指すか」だけを決める。
/// </summary>
public static class HotbarKeys
{
    /// <summary>キーの数字（1〜9）から枠 index を返す。対象外のキーや修飾キー付きは null。</summary>
    /// <param name="digit">キーに書かれた数字（1〜9）。</param>
    /// <param name="keypad">テンキーから来たなら true。</param>
    /// <param name="structureMode">構造物モード中なら true。</param>
    /// <param name="running">走行中（Ctrl で走っている）なら true。そのときの Ctrl は修飾に数えない。</param>
    public static int? SlotFor(int digit, bool keypad, bool structureMode, bool ctrl, bool meta, bool shift, bool alt, bool running = false)
    {
        if (!ShortcutModifiers.IsNoModifier(ctrl && !running, meta, shift, alt)) return null;
        if (digit < 1 || digit > PlaceableSlots.Count) return null;
        if (keypad) return digit - 1;
        if (digit == 2) return null;
        if (digit == 3 && structureMode) return null;
        return digit - 1;
    }
}
