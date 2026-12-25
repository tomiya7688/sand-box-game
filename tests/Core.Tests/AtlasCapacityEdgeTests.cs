using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// atlas の絵の升の容量（ArtCapacity）の境界を確かめる。
/// ちょうど容量の個数は通り、1 個多いと ArgumentException、空の名前も ArgumentException。
/// </summary>
public class AtlasCapacityEdgeTests
{
    [Fact]
    public void ExactlyArtCapacityNames_IsAccepted()
    {
        int capacity = TextureAtlasLayout.ArtCapacity;
        var names = Enumerable.Range(1, capacity).Select(i => $"art{i}").ToArray();

        int index = TextureAtlasLayout.CellIndexFor("art:" + names[capacity - 1], names);

        Assert.Equal(TextureAtlasLayout.Columns * TextureAtlasLayout.Rows - 1, index);
    }

    [Fact]
    public void ArtCapacityPlusOneNames_Throws()
    {
        int capacity = TextureAtlasLayout.ArtCapacity;
        var names = Enumerable.Range(1, capacity + 1).Select(i => $"art{i}").ToArray();

        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.CellIndexFor("art:art1", names));
    }

    [Fact]
    public void EmptyArtName_Throws()
    {
        var names = new[] { "art1" };

        Assert.Throws<ArgumentException>(() => TextureAtlasLayout.CellIndexFor("art:", names));
    }
}
