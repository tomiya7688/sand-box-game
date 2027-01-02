using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #126: 向きの値が無い向き付きブロックも、保存では North の行を必ず書く（何も書かずに済ませない）。
public class Issue126FacingRecordWriteTests
{
    private const int DoorIndex = (5 * Chunk.SizeXZ + 5) * Chunk.SizeXZ + 5;

    private static BlockRegistry Registry(bool hasFacing)
    {
        var reg = new BlockRegistry();
        var shape = new BlockShape("door", hasFacing, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        reg.Register(new BlockDefinition("t:door", false, default, null, shape));
        return reg;
    }

    [Fact]
    public void Serialize_FacingBlockWithoutValue_WritesNorthRecord()
    {
        var writer = Registry(hasFacing: true);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, writer.IdOf("t:door"));
        var bytes = new ChunkSerializer().Serialize(chunk, writer);

        // 向き無しの形で読むと North の補完は働かないので、行が書かれていれば残る
        var loaded = new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), Registry(hasFacing: false));

        Assert.Equal(Facing.North, loaded.Chunk!.Facings[DoorIndex]);
    }
}
