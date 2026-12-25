using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #72 項目 2: 向きを持つ形のブロックに向きの行が無い保存データは、読込で破損として拒否する。
public class ChunkSerializerFacingRecordTests
{
    [Fact]
    public void FacingBlockWithoutFacingRecord_IsCorruptOnLoad()
    {
        var reg = new BlockRegistry();
        var shape = new BlockShape("stairs", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var stairs = reg.Register(new BlockDefinition("t:stairs", false, default, null, shape));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stairs); // 向きは書かない

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(0, 0), reg);

        Assert.True(result.Corrupt);
    }
}
