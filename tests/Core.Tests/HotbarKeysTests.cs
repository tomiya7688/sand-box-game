using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 数字キー・テンキーから持ち物の枠を選ぶ対応（#157、#136 の Ctrl+数字）。
public class HotbarKeysTests
{
    private static int? Slot(int digit, bool keypad = false, bool structure = false, bool ctrl = false, bool meta = false, bool shift = false, bool alt = false) =>
        HotbarKeys.SlotFor(digit, keypad, structure, ctrl, meta, shift, alt);

    [Theory]
    [InlineData(1, 0)]
    [InlineData(4, 3)]
    [InlineData(9, 8)]
    public void PlainDigits_SelectTheirSlot(int digit, int slot)
    {
        Assert.Equal(slot, Slot(digit));
        Assert.Equal(slot, Slot(digit, structure: true));
    }

    [Fact]
    public void Key2_NeverSelectsASlot_BecauseItTogglesStructureMode()
    {
        Assert.Null(Slot(2));
        Assert.Null(Slot(2, structure: true));
    }

    [Fact]
    public void Key3_InNormalMode_SelectsSlotIndex2()
    {
        // #157: 通常モードのキー 3 は無反応だった。枠 index 2 を選ぶ。
        Assert.Equal(2, Slot(3));
    }

    [Fact]
    public void Key3_InStructureMode_IsTheCornerKey_NotASlot()
    {
        Assert.Null(Slot(3, structure: true));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(9, 8)]
    public void Keypad_SelectsSlots_IncludingTwoAndThree_InAnyMode(int digit, int slot)
    {
        // #157: テンキーの数字は無視されていた。2・3 もテンキーなら枠になる（構造物モードでも）。
        Assert.Equal(slot, Slot(digit, keypad: true));
        Assert.Equal(slot, Slot(digit, keypad: true, structure: true));
    }

    [Theory]
    [InlineData(true, false, false, false)]   // Ctrl+数字（Windows/Linux）
    [InlineData(false, true, false, false)]   // Command+数字（macOS）
    [InlineData(false, false, true, false)]   // Shift+数字
    [InlineData(false, false, false, true)]   // Alt+数字
    public void AnyModifier_SelectsNothing(bool ctrl, bool meta, bool shift, bool alt)
    {
        // #136: Ctrl+2 で構造物モードが切り替わり、Ctrl+1 で枠が変わっていた。修飾キー付きは何もしない。
        Assert.Null(Slot(1, ctrl: ctrl, meta: meta, shift: shift, alt: alt));
        Assert.Null(Slot(2, ctrl: ctrl, meta: meta, shift: shift, alt: alt));
        Assert.Null(Slot(3, ctrl: ctrl, meta: meta, shift: shift, alt: alt));
        Assert.Null(Slot(4, keypad: true, ctrl: ctrl, meta: meta, shift: shift, alt: alt));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void DigitOutsideOneToNine_SelectsNothing(int digit)
    {
        Assert.Null(Slot(digit));
        Assert.Null(Slot(digit, keypad: true));
    }
}
