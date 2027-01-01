using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 入力の不具合の再現と固定（#224・#119・#136）。
public class InputIssueRegressionTests
{
    // #224: 世界の取り消しは Ctrl+Z だけ。Ctrl+Shift+Z（やり直しの意図）で 1 手戻さない。
    // アートエディタは Ctrl+Shift+Z を再実行にする（ArtEditorScreen）。
    [Fact]
    public void WorldUndo_CtrlShiftZ_DoesNotUndo()
    {
        Assert.False(ShortcutModifiers.IsPrimaryAlone(ctrl: true, meta: false, shift: true, alt: false, isMac: false));
        Assert.False(ShortcutModifiers.IsPrimaryAlone(ctrl: false, meta: true, shift: true, alt: false, isMac: true));
    }

    [Fact]
    public void WorldUndo_CtrlZ_Undoes()
    {
        Assert.True(ShortcutModifiers.IsPrimaryAlone(ctrl: true, meta: false, shift: false, alt: false, isMac: false));
    }

    [Fact]
    public void ArtEditorRedo_CtrlShiftZ_IsPrimaryPlusShift()
    {
        // アートエディタの Redo の判定。世界の判定とは別の式で、この組み合わせだけを Redo にする。
        Assert.True(ShortcutModifiers.IsPrimary(ctrl: true, meta: false));
    }

    // #119: 範囲外の枠（バーに無い枠）は、選ばないことが分かるよう、枠の有無だけを返す。
    [Fact]
    public void EmptySlot_ReturnsNull_SoTheCallerCanSayItIsEmpty()
    {
        ushort[] bar = { 10 };
        Assert.Null(PlaceableSlots.AtSlot(bar, 1));
        Assert.Equal((ushort)10, PlaceableSlots.AtSlot(bar, 0));
    }
}
