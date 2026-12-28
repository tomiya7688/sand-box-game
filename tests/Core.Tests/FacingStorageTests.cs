using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FacingStorageTests
{
    private static readonly Box Unit = new(new Vec3(0, 0, 0), new Vec3(1, 1, 1));

    private static (BlockRegistry Reg, ushort Stone, ushort Stairs) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("test:stone", true, default));
        var stairs = reg.Register(new BlockDefinition("test:stairs", true, default, null,
            new BlockShape("stairs", true, Unit, Array.Empty<ShapeArm>())));
        return (reg, stone, stairs);
    }

    private static World NewWorld(BlockRegistry reg)
    {
        var w = new World(reg);
        w.AddChunk(new Chunk(new ChunkPos(0, 0)));
        return w;
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public void SetBlock_RejectsOutOfRangeFacing_AndLeavesBlockUnchanged(int bad)
    {
        var (reg, stone, stairs) = Setup();
        var w = NewWorld(reg);
        var p = new WorldPos(2, 10, 2);
        w.SetBlock(p, stone);
        var before = w.GetBlock(p);
        Assert.Throws<ArgumentOutOfRangeException>(() => w.SetBlock(p, stairs, (Facing)bad));
        Assert.Equal(before, w.GetBlock(p));
        Assert.Null(w.GetFacing(p));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void SetBlock_AcceptsBoundaryFacing(int ok)
    {
        var (reg, _, stairs) = Setup();
        var w = NewWorld(reg);
        var p = new WorldPos(2, 10, 2);
        w.SetBlock(p, stairs, (Facing)ok);
        Assert.Equal((Facing)ok, w.GetFacing(p));
    }

    [Fact]
    public void SetBlock_StoresFacingOnlyForFacingBlocks()
    {
        var (reg, stone, stairs) = Setup();
        var w = NewWorld(reg);
        var p = new WorldPos(2, 10, 2);
        w.SetBlock(p, stairs, Facing.East);
        Assert.Equal(Facing.East, w.GetFacing(p));
        w.SetBlock(p, stone, Facing.East);
        Assert.Null(w.GetFacing(p));
        w.SetBlock(p, stairs, Facing.East);
        w.SetBlock(p, 0, Facing.East);
        Assert.Null(w.GetFacing(p));
    }

    [Fact]
    public void Facing_SurvivesRoundTrip()
    {
        var (reg, _, stairs) = Setup();
        var w = NewWorld(reg);
        w.SetBlock(new WorldPos(2, 10, 2), stairs, Facing.West);
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(w.GetChunk(new ChunkPos(0, 0))!, reg);
        Assert.Equal(4, bytes[4]); // 版 4 で書く
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), reg);
        Assert.False(result.Corrupt);
        Assert.False(result.Chunk!.SaveDirty);
        var w2 = new World(reg);
        w2.AddChunk(result.Chunk);
        Assert.Equal(Facing.West, w2.GetFacing(new WorldPos(2, 10, 2)));
    }

    [Fact]
    public void FacingOnNonFacingBlock_IsNotWritten()
    {
        var (reg, stone, _) = Setup();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 1, 1, stone);
        chunk.SetFacing(1, 1, 1, Facing.East);
        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(0, 0), reg);
        Assert.False(result.Corrupt);
        Assert.Null(result.Chunk!.GetFacing(1, 1, 1));
        Assert.Empty(result.Chunk.Facings);
    }

    [Fact]
    public void FacingOnNonFacingBlock_InFile_IsDroppedWithOneWarning()
    {
        var (reg, _, _) = Setup();
        // 添字 5 と 9 は air（向きを持たない）。どちらにも向きを書いた v3 ファイル。
        var bytes = BuildFile(3, w =>
        {
            w.Write(0); // 状態の節は空
            w.Write(2); // 向きの件数
            w.Write(5); w.Write((byte)Facing.East);
            w.Write(9); w.Write((byte)Facing.West);
        });
        var result = new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), reg);
        Assert.False(result.Corrupt);
        Assert.Empty(result.Chunk!.Facings);
        Assert.Single(result.Warnings);
        Assert.Contains("向き", result.Warnings[0]);
    }

    [Fact]
    public void Version2File_LoadsAndResavesAsV3()
    {
        var (reg, _, _) = Setup();
        var bytes = BuildFile(2, w =>
        {
            w.Write(1);
            w.Write(5);
            w.Write("open");
            w.Write(3);
            w.Write((byte)0);
            w.Write((byte)0);
        });
        var ser = new ChunkSerializer();
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), reg);
        Assert.False(result.Corrupt);
        Assert.Empty(result.Chunk!.Facings);
        Assert.Equal("open", result.Chunk.BehaviorStates[5].CurrentState);

        var resaved = ser.Serialize(result.Chunk, reg);
        Assert.Equal(4, resaved[4]); // 再保存は版 4
        var again = ser.Deserialize(resaved, new ChunkPos(0, 0), reg);
        Assert.False(again.Corrupt);
        Assert.Equal("open", again.Chunk!.BehaviorStates[5].CurrentState);
        Assert.Equal(3, again.Chunk.BehaviorStates[5].TicksInState);
    }

    [Theory]
    [InlineData(0, 4, -1)]
    [InlineData(65536, 0, -1)]
    [InlineData(0, 0, 0)] // 添字 0 の 2 件（重複）
    [InlineData(-1, 0, -1)] // 件数 -1
    public void CorruptFacingSection_IsCorrupt(int index, int value, int mode)
    {
        var (reg, _, _) = Setup();
        var bytes = BuildFile(3, w =>
        {
            w.Write(0); // 状態の節
            if (index == -1 && mode == -1) { w.Write(-1); return; }
            if (mode == 0)
            {
                w.Write(2);
                w.Write(0); w.Write((byte)1);
                w.Write(0); w.Write((byte)2);
                return;
            }
            w.Write(1);
            w.Write(index);
            w.Write((byte)value);
        });
        var result = new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), reg);
        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    private static byte[] BuildFile(byte version, Action<System.IO.BinaryWriter> writeSections)
    {
        using var ms = new MemoryStream();
        using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write("SBCH"u8.ToArray());
            w.Write(version);
            w.Write(0);
            w.Write(0);
            w.Write(1);
            w.Write("base:air");
        }
        using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new System.IO.BinaryWriter(gz))
        {
            for (int i = 0; i < Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ; i++) w.Write((ushort)0);
            writeSections(w);
        }
        return ms.ToArray();
    }
}
