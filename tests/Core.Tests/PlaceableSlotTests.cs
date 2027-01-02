using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class PlaceableSlotTests
{
    private static readonly ushort[] Placeable = { 10, 11, 12 };

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 11)]
    [InlineData(2, 12)]
    public void Index_InRange_ReturnsThatSlotsBlock(int index, ushort expected)
    {
        Assert.Equal(expected, PlaceableSlots.AtSlot(Placeable, index));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(8)]
    [InlineData(-1)]
    [InlineData(9)]
    public void Index_OutOfRange_ReturnsNull(int index)
    {
        Assert.Null(PlaceableSlots.AtSlot(Placeable, index));
    }

    [Fact]
    public void EmptyList_ReturnsNullForEverySlot()
    {
        for (int i = 0; i < PlaceableSlots.Count; i++)
            Assert.Null(PlaceableSlots.AtSlot(Array.Empty<ushort>(), i));
    }

    [Fact]
    public void Count_IsNine()
    {
        Assert.Equal(9, PlaceableSlots.Count);
    }

    [Fact]
    public void IndexOf_IdInSlots_ReturnsItsSlotIndex()
    {
        Assert.Equal(1, PlaceableSlots.IndexOf(Placeable, 11));
    }

    [Fact]
    public void IndexOf_IdNotInSlots_ReturnsNull()
    {
        Assert.Null(PlaceableSlots.IndexOf(Placeable, 99));
    }

    [Fact]
    public void IndexOf_Air_ReturnsNull()
    {
        // 空気（id 0）は、枠に入っていても拾う対象にしない（中クリックで空気を選ばない）
        ushort[] withAir = { 10, PlaceableSlots.AirId, 12 };
        Assert.Null(PlaceableSlots.IndexOf(withAir, PlaceableSlots.AirId));
    }

    [Fact]
    public void IndexOf_IdBeyondNinthSlot_ReturnsItsListIndex()
    {
        // 数字キーの枠は 9 件まで。10 番目（index 9）の id も、一覧の中なら index を返す（中クリックで選べる。#170）
        ushort[] tenIds = { 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 };
        Assert.Equal(9, PlaceableSlots.IndexOf(tenIds, 19));
    }

    // #119: 空の枠を押したとき、選択を変えず、画面に出す文で理由を言う（キー番号は 1 始まり）
    [Fact]
    public void EmptySlotNotice_NamesTheKeyNumberFrom1()
    {
        Assert.Equal("枠 2 は空です", PlaceableSlots.EmptySlotNotice(1));
        Assert.Equal("枠 9 は空です", PlaceableSlots.EmptySlotNotice(8));
    }
}
