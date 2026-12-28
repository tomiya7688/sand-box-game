using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 箱の体積が long で溢れる範囲（幅 2^32-1）を fill / ReplaceBlocks が「大きすぎる」として拒否することを確かめる。
public class StructureBugHuntTests
{
    private static (World World, ushort Stone) Setup()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        return (world, blocks.TryIdOf("base:stone", out var id) ? id : throw new InvalidOperationException());
    }

    [Fact]
    public void Fill_HugeBoxWithWrappingVolume_IsRejectedAsTooLarge()
    {
        // 幅が 2^32-1 の箱の体積は long で溢れて負になる。それでも「大きすぎる」と報告されるべき。
        var (world, stone) = Setup();

        var r = FillOperation.Fill(world, new WorldPos(int.MinValue, 0, int.MinValue),
            new WorldPos(int.MaxValue - 1, 0, int.MaxValue - 1), FillMode.Replace, stone);

        Assert.Equal(FillReason.TooLarge, r.Reason);
        Assert.Equal(0, r.ChangedCount);
    }

    [Fact]
    public void ReplaceBlocks_HugeBoxWithWrappingVolume_IsRejectedAsTooLarge()
    {
        var (world, stone) = Setup();

        var r = FillOperation.ReplaceBlocks(world, new WorldPos(int.MinValue, 0, int.MinValue),
            new WorldPos(int.MaxValue - 1, 0, int.MaxValue - 1), 0, stone);

        Assert.Equal(FillReason.TooLarge, r.Reason);
        Assert.Equal(0, r.ChangedCount);
    }
}
