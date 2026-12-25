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

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(10)]
    public void EmptyList_ReturnsNullForEverySlot(int index)
    {
        Assert.Null(PlaceableSlots.AtSlot(Array.Empty<ushort>(), index));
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
    public void IndexOf_IdBeyondNinthSlot_ReturnsItsIndex()
    {
        // 置けるブロックは 9 件に限らない（Issue #170）。10 番目（index 9）も中クリックで拾える
        ushort[] tenIds = { 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 };
        Assert.Equal(9, PlaceableSlots.IndexOf(tenIds, 19));
    }

    [Fact]
    public void AllElevenItems_EachSlotIsReachableByIndex()
    {
        // base の places_block は 11 種。どの枠も AtSlot で選べ、IndexOf で戻れる（Issue #170）
        ushort[] eleven = { 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 };
        for (int i = 0; i < eleven.Length; i++)
        {
            Assert.Equal(eleven[i], PlaceableSlots.AtSlot(eleven, i));
            Assert.Equal(i, PlaceableSlots.IndexOf(eleven, eleven[i]));
        }
    }
}
