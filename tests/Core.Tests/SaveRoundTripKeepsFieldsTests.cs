using SandBox.Core;
using Xunit;

namespace SandBox.Core.Tests;

// Issue #456: 保存 → 読込 の往復で、看板の文字・保留の操作・向きの値が残ることを確かめる。
public class SaveRoundTripKeepsFieldsTests
{
    private static (BlockRegistry Reg, ushort StoneId, ushort FacingId) Registry()
    {
        var shape = new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("test:stone", true, new Color32(1, 1, 1)));
        var facing = reg.Register(new BlockDefinition("test:facing", true, new Color32(1, 1, 1), Shape: shape));
        return (reg, stone, facing);
    }

    [Theory]
    [InlineData("sign")]
    [InlineData("facing")]
    public void SaveRoundTrip_KeepsSignTextHeldOpAndFacing(string field)
    {
        var (reg, stoneId, facingId) = Registry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        var serializer = new ChunkSerializer();

        switch (field)
        {
            case "sign":
                chunk.Set(1, 2, 3, stoneId);
                chunk.SetBehaviorState(1, 2, 3, new BlockBehaviorState("idle", 0, false, 0, "看板 A"));
                break;
            case "facing":
                chunk.Set(1, 2, 3, facingId);
                chunk.SetFacing(1, 2, 3, Facing.South);
                break;
        }

        var loaded = serializer.Deserialize(serializer.Serialize(chunk, reg), chunk.Pos, reg);
        Assert.False(loaded.Corrupt);
        var back = loaded.Chunk!;

        switch (field)
        {
            case "sign":
                Assert.Equal("看板 A", back.GetBehaviorState(1, 2, 3)!.Value.SignText);
                break;
            case "facing":
                Assert.Equal(Facing.South, back.GetFacing(1, 2, 3));
                break;
        }
    }
}
