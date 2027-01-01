using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ItemBarSlotLabelTests
{
    [Theory]
    [InlineData(0, "1")]
    [InlineData(1, "2 操作")]
    [InlineData(2, "3 操作")]
    [InlineData(8, "9")]
    public void KeyLabel_MarksKeysTwoAndThreeAsOperationKeys(int index, string expected)
    {
        // 2 は構造物モードの切り替え、3 は構造物モード中の角。枠の番号に「操作」を付けて区別する（#263）
        Assert.Equal(expected, ItemBarSlots.KeyLabel(index));
    }

    [Fact]
    public void DisplayName_DropsBasePrefixOnly()
    {
        Assert.Equal("stone", ItemBarSlots.DisplayName("base:stone"));
        Assert.Equal("demo:lamp", ItemBarSlots.DisplayName("demo:lamp"));
    }
}
