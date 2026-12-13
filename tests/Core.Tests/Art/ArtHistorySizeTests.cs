using SandBox.Core.Art;

namespace Core.Tests;

// 履歴（スナップショット）が辺を持つこと、別の辺の復元を拒否することを守る。
public class ArtHistorySizeTests
{
    private static readonly ArtColor Red = new(255, 0, 0);

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void Capture_Size_MatchesCanvas(int size)
    {
        var canvas = new ArtCanvas(size);

        Assert.Equal(size, canvas.Capture().Size);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void UndoRedo_RestoresCornerPixel(int size)
    {
        var canvas = new ArtCanvas(size);
        int last = size - 1;

        Assert.True(canvas.Paint(last, last, Red));
        Assert.True(canvas.Undo());
        Assert.True(canvas.Sample(last, last).IsTransparent);
        Assert.True(canvas.Redo());
        Assert.Equal(Red, canvas.Sample(last, last));
    }

    [Fact]
    public void Undo_AfterFillAt64_RestoresEverything()
    {
        var canvas = new ArtCanvas(64);

        Assert.Equal(4096, canvas.Fill(0, 0, Red));
        Assert.True(canvas.Undo());
        Assert.True(canvas.Sample(0, 0).IsTransparent);
        Assert.True(canvas.Sample(63, 63).IsTransparent);
        Assert.True(canvas.Redo());
        Assert.Equal(Red, canvas.Sample(0, 0));
        Assert.Equal(Red, canvas.Sample(63, 63));
    }

    [Fact]
    public void History_Limit50_Holds_At64()
    {
        var canvas = new ArtCanvas(64);

        for (int i = 0; i < 51; i++)
        {
            Assert.True(canvas.Paint(i, 0, Red));
        }

        Assert.Equal(50, canvas.UndoCount);
        for (int i = 0; i < 50; i++)
        {
            Assert.True(canvas.Undo());
        }

        Assert.False(canvas.CanUndo);
    }

    [Fact]
    public void Restore_SnapshotOfOtherSize_Throws()
    {
        var canvas = new ArtCanvas(32);
        ArtSnapshot other = new ArtCanvas(16).Capture();

        Assert.Throws<ArgumentException>(() => canvas.Restore(other));
        Assert.Equal(32, canvas.Size);
        Assert.Equal(1, canvas.LayerCount);
    }

    [Fact]
    public void Snapshot_MixedOrEmptyLayers_Throws()
    {
        var mixed = new[] { new ArtLayer("a", 16), new ArtLayer("b", 32) };

        Assert.Throws<ArgumentException>(() => new ArtSnapshot(mixed, 0));
        Assert.Throws<ArgumentException>(() => new ArtSnapshot(Array.Empty<ArtLayer>(), 0));
    }
}
