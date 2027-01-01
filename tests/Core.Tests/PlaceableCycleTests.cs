using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #202 / #170: 数字キーで選べない設置ブロックも、ホイールで順に全部選べる。
public class PlaceableCycleTests
{
    // 10 件以上（数字キーの枠 9 を超える）の設置候補
    private static readonly ushort[] Twelve = Enumerable.Range(10, 12).Select(i => (ushort)i).ToArray();

    [Fact]
    public void Forward_FromNothingSelected_SelectsFirst()
    {
        Assert.Equal((ushort)10, PlaceableCycle.Step(Twelve, null, +1));
    }

    [Fact]
    public void Backward_FromNothingSelected_SelectsLast()
    {
        Assert.Equal((ushort)21, PlaceableCycle.Step(Twelve, null, -1));
    }

    [Fact]
    public void Forward_FromLast_WrapsToFirst()
    {
        Assert.Equal((ushort)10, PlaceableCycle.Step(Twelve, 21, +1));
    }

    [Fact]
    public void Backward_FromFirst_WrapsToLast()
    {
        Assert.Equal((ushort)21, PlaceableCycle.Step(Twelve, 10, -1));
    }

    [Fact]
    public void Forward_TenthAndBeyond_AreReachable()
    {
        // 10 番目（index 9）以降も、前へ回すと順に出てくる（数字キーで届かない分の救済）
        ushort? current = null;
        var visited = new List<ushort>();
        for (int i = 0; i < Twelve.Length; i++)
        {
            current = PlaceableCycle.Step(Twelve, current, +1);
            visited.Add(current!.Value);
        }
        Assert.Equal(Twelve, visited);
    }

    [Fact]
    public void Backward_FromTenth_GoesToNinth()
    {
        Assert.Equal((ushort)18, PlaceableCycle.Step(Twelve, 19, -1));
    }

    [Fact]
    public void CurrentNotInList_TreatedAsNothingSelected()
    {
        Assert.Equal((ushort)10, PlaceableCycle.Step(Twelve, 99, +1));
        Assert.Equal((ushort)21, PlaceableCycle.Step(Twelve, 99, -1));
    }

    [Fact]
    public void EmptyList_ReturnsNull()
    {
        Assert.Null(PlaceableCycle.Step(Array.Empty<ushort>(), null, +1));
        Assert.Null(PlaceableCycle.Step(Array.Empty<ushort>(), 10, -1));
    }

    [Fact]
    public void ZeroDelta_KeepsCurrent()
    {
        Assert.Equal((ushort)15, PlaceableCycle.Step(Twelve, 15, 0));
    }

    [Fact]
    public void SingleItem_StaysOnIt()
    {
        ushort[] one = { 10 };
        Assert.Equal((ushort)10, PlaceableCycle.Step(one, 10, +1));
        Assert.Equal((ushort)10, PlaceableCycle.Step(one, 10, -1));
    }
}
