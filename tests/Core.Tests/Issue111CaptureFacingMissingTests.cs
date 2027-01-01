using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #111: 向きを持つブロックの向きが取れないとき、取り込みが黙って北向きにしてはいけない。
public class Issue111CaptureFacingMissingTests
{
    [Fact]
    public void Capture_FacingShapeWithoutStoredFacing_IsRefused_NotSilentlyNorth()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        var stairs = blocks.IdOf("base:stairs");

        // 向きを持たない形として保存された後に facing: true になった場合を再現する。
        // World.SetBlock を通さず、チャンクへ直接書いて向きを残さない。
        world.GetChunk(new ChunkPos(0, 0))!.Set(1, 1, 1, stairs);
        Assert.Null(world.GetFacing(new WorldPos(1, 1, 1)));

        var r = StructureCapture.Capture(world, new WorldPos(0, 0, 0), new WorldPos(2, 2, 2), "x");

        Assert.Equal(CaptureReason.FacingMissing, r.Reason);
        Assert.Null(r.Template);
        Assert.Contains("向き", r.Message);
    }

    [Fact]
    public void Capture_FacingShapeWithStoredFacing_KeepsTheStoredFacing()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        var stairs = blocks.IdOf("base:stairs");
        world.SetBlock(new WorldPos(1, 1, 1), stairs, Facing.West);

        var r = StructureCapture.Capture(world, new WorldPos(0, 0, 0), new WorldPos(2, 2, 2), "x");

        Assert.Equal(CaptureReason.Ok, r.Reason);
        var cell = Assert.Single(r.Template!.Cells);
        Assert.Equal(Facing.West, cell.Facing);
    }
}
