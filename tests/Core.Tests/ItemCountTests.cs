using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ItemCountTests
{
    [Fact]
    public void Add_5_to_limit_64_gives_count_5_and_remainder_0()
    {
        var stack = new ItemCount(1, 64);

        int remainder = stack.Add(5);

        Assert.Equal(5, stack.Count);
        Assert.Equal(0, remainder);
    }

    [Fact]
    public void Add_70_to_limit_64_gives_count_64_and_remainder_6()
    {
        var stack = new ItemCount(1, 64);

        int remainder = stack.Add(70);

        Assert.Equal(64, stack.Count);
        Assert.Equal(6, remainder);
    }

    [Fact]
    public void Take_3_from_count_2_returns_false_and_leaves_count_2()
    {
        var stack = new ItemCount(1, 64);
        stack.Add(2);

        bool ok = stack.Take(3);

        Assert.False(ok);
        Assert.Equal(2, stack.Count);
    }

    [Fact]
    public void Take_2_from_count_2_returns_true_and_gives_count_0()
    {
        var stack = new ItemCount(1, 64);
        stack.Add(2);

        bool ok = stack.Take(2);

        Assert.True(ok);
        Assert.Equal(0, stack.Count);
    }

    [Fact]
    public void Add_zero_throws_ArgumentOutOfRangeException()
    {
        var stack = new ItemCount(1, 64);

        Assert.Throws<ArgumentOutOfRangeException>(() => { stack.Add(0); });
    }

    [Fact]
    public void Add_negative_throws_ArgumentOutOfRangeException()
    {
        var stack = new ItemCount(1, 64);

        Assert.Throws<ArgumentOutOfRangeException>(() => { stack.Add(-1); });
    }

    [Fact]
    public void Take_zero_throws_ArgumentOutOfRangeException()
    {
        var stack = new ItemCount(1, 64);
        stack.Add(2);

        Assert.Throws<ArgumentOutOfRangeException>(() => { stack.Take(0); });
    }

    [Fact]
    public void Take_negative_throws_ArgumentOutOfRangeException()
    {
        var stack = new ItemCount(1, 64);
        stack.Add(2);

        Assert.Throws<ArgumentOutOfRangeException>(() => { stack.Take(-1); });
    }
}
