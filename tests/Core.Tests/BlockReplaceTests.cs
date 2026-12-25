using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockReplaceTests
{
    private static (World World, BlockRegistry Blocks) Setup(params (int, int)[] chunks)
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, chunks.Length == 0 ? new[] { (0, 0) } : chunks);
        return (world, blocks);
    }

    [Fact]
    public void ReplaceBlocks_ChangesOnlyFromKind_InsideBox()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var dirt = b.IdOf("base:dirt");
        var wood = b.IdOf("base:planks");
        w.SetBlock(new WorldPos(3, 5, 3), stone);
        w.SetBlock(new WorldPos(4, 5, 3), stone);
        w.SetBlock(new WorldPos(3, 5, 4), dirt);
        w.SetBlock(new WorldPos(2, 5, 2), stone); // 箱の外の石は変えない

        var r = FillOperation.ReplaceBlocks(w, new WorldPos(3, 5, 3), new WorldPos(4, 5, 4), stone, wood);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(2, r.ChangedCount); // 箱の中の石は 2 つ
        Assert.Equal(wood, w.GetBlock(new WorldPos(3, 5, 3)));
        Assert.Equal(wood, w.GetBlock(new WorldPos(4, 5, 3)));
        Assert.Equal(dirt, w.GetBlock(new WorldPos(3, 5, 4)));           // 別の種類はそのまま
        Assert.Equal(stone, w.GetBlock(new WorldPos(2, 5, 2)));          // 箱の外はそのまま
        Assert.Equal(0, w.GetBlock(new WorldPos(4, 5, 4)));              // 空気もそのまま
    }

    [Fact]
    public void ReplaceBlocks_KeepsEachCellsFacing_ForDirectionalBlocks()
    {
        // 向きを持つ階段（East / West / South）を、向きを持つ別のブロック（トラップドア）へ一括で置き換える。
        // 置換のあとも、各セルは置換前に与えられた向きのまま残るべき。
        var (w, b) = Setup();
        var stairs = b.IdOf("base:stairs");
        var trapdoor = b.IdOf("base:trapdoor");
        var cells = new (WorldPos Pos, Facing Facing)[]
        {
            (new WorldPos(3, 5, 3), Facing.East),
            (new WorldPos(4, 5, 3), Facing.West),
            (new WorldPos(3, 5, 4), Facing.South),
        };
        foreach (var (pos, facing) in cells) w.SetBlock(pos, stairs, facing);

        var r = FillOperation.ReplaceBlocks(w, new WorldPos(3, 5, 3), new WorldPos(4, 5, 4), stairs, trapdoor);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(cells.Length, r.ChangedCount);
        foreach (var (pos, facing) in cells)
        {
            Assert.Equal(trapdoor, w.GetBlock(pos));
            Assert.Equal(facing, w.GetFacing(pos));
        }
    }

    [Fact]
    public void ReplaceBlocks_WhenFromKindAbsent_ChangesNothing()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var dirt = b.IdOf("base:dirt");
        var wood = b.IdOf("base:planks");
        w.SetBlock(new WorldPos(3, 5, 3), dirt);

        var r = FillOperation.ReplaceBlocks(w, new WorldPos(3, 5, 3), new WorldPos(3, 5, 3), stone, wood);

        Assert.Equal(FillReason.Ok, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(dirt, w.GetBlock(new WorldPos(3, 5, 3)));
    }

    [Fact]
    public void ReplaceBlocks_TooLarge_ChangesNothing()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var wood = b.IdOf("base:planks");
        w.SetBlock(new WorldPos(0, 5, 0), stone);

        // 体積は 32769 セル（上限 32768 を 1 つ超える）
        var r = FillOperation.ReplaceBlocks(w, new WorldPos(0, 5, 0), new WorldPos(FillLimits.MaxVolume, 5, 0), stone, wood);

        Assert.Equal(FillReason.TooLarge, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(stone, w.GetBlock(new WorldPos(0, 5, 0)));
    }

    [Fact]
    public void ReplaceBlocks_UnknownTargetBlock_ChangesNothing()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        w.SetBlock(new WorldPos(3, 5, 3), stone);

        var r = FillOperation.ReplaceBlocks(w, new WorldPos(3, 5, 3), new WorldPos(4, 5, 4), stone, ushort.MaxValue);

        Assert.Equal(FillReason.UnknownBlock, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(stone, w.GetBlock(new WorldPos(3, 5, 3)));
    }

    [Fact]
    public void ReplaceBlocks_OutOfHeight_ChangesNothing()
    {
        var (w, b) = Setup();
        var stone = b.IdOf("base:stone");
        var wood = b.IdOf("base:planks");
        w.SetBlock(new WorldPos(3, 5, 3), stone);

        var r = FillOperation.ReplaceBlocks(w, new WorldPos(3, -1, 3), new WorldPos(4, 5, 4), stone, wood);

        Assert.Equal(FillReason.OutOfHeight, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(stone, w.GetBlock(new WorldPos(3, 5, 3)));
    }

    [Fact]
    public void ReplaceBlocks_RangeTouchingUnloadedChunk_IsRejected_AndChangesNothing()
    {
        // チャンク (0, 0) だけ読み込む。範囲 x = 15..16 は (1, 0) にまたがる。
        var (w, b) = Setup((0, 0));
        var stone = b.IdOf("base:stone");
        var wood = b.IdOf("base:planks");
        w.SetBlock(new WorldPos(15, 5, 0), stone);

        var r = FillOperation.ReplaceBlocks(w, new WorldPos(15, 5, 0), new WorldPos(16, 5, 0), stone, wood);

        Assert.Equal(FillReason.ChunkNotLoaded, r.Reason);
        Assert.Equal(0, r.ChangedCount);
        Assert.Equal(stone, w.GetBlock(new WorldPos(15, 5, 0)));
    }
}
