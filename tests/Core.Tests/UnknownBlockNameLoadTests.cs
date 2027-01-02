using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 未登録のブロック名で保存されたセルを読むときの扱い（#73 の 1 と 2）。
// 読み込み側の登録簿には、保存時にあったブロック名が無い。
public class UnknownBlockNameLoadTests
{
    private const string GhostName = "test:ghost_piston";

    private static int Idx(int x, int y, int z) => (y * Chunk.SizeXZ + z) * Chunk.SizeXZ + x;

    private static BlockRegistry RegistryWithGhost(out ushort ghostId)
    {
        var reg = new BlockRegistry();
        var shape = new BlockShape("piston", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        ghostId = reg.Register(new BlockDefinition(GhostName, false, new Color32(130, 110, 80), GhostName,
            Shape: shape, Movable: false));
        return reg;
    }

    // 保存時にはあったが、読み込み側には無いブロック名のセルを 1 つ持つチャンクを作り、保存する
    private static byte[] SaveChunkWithGhostCell(out int ghostIndex, Action<Chunk, int> decorate)
    {
        var saveReg = RegistryWithGhost(out var ghostId);
        var chunk = new Chunk(new ChunkPos(0, 0));
        const int lx = 1, ly = 2, lz = 3;
        chunk.Set(lx, ly, lz, ghostId);
        ghostIndex = Idx(lx, ly, lz);
        decorate(chunk, ghostIndex);
        return new ChunkSerializer().Serialize(chunk, saveReg);
    }

    [Fact]
    public void UnknownName_WithFacing_WarningSaysUnregisteredNotNoFacingShape()
    {
        var data = SaveChunkWithGhostCell(out _, (chunk, index) =>
            chunk.SetFacing(1, 2, 3, Enum.GetValues<Facing>().Max()));

        var readReg = new BlockRegistry(); // ghost を登録しない
        var result = new ChunkSerializer().Deserialize(data, new ChunkPos(0, 0), readReg);

        Assert.False(result.Corrupt);
        // 誤った文言（向きを持たないブロックの向き）を出していないこと
        Assert.DoesNotContain(result.Warnings, w => w.Contains("向きを持たないブロック"));
        // 未登録のブロック名が原因であることを文言に出していること
        Assert.Contains(result.Warnings, w => w.Contains("未登録") && w.Contains(GhostName));
    }

    [Fact]
    public void UnknownName_WithBehaviorState_StateIsNotKeptOrResaved()
    {
        var data = SaveChunkWithGhostCell(out var ghostIndex, (chunk, index) =>
            chunk.BehaviorStates[index] = new BlockBehaviorState("extend", 5, true, 7));

        var readReg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var result = ser.Deserialize(data, new ChunkPos(0, 0), readReg);

        Assert.False(result.Corrupt);
        Assert.NotNull(result.Chunk);
        // 空気になったセルの動きの状態は残さない
        Assert.False(result.Chunk!.BehaviorStates.ContainsKey(ghostIndex));

        // 再保存しても、その状態は書かれない
        var resaved = ser.Serialize(result.Chunk, readReg);
        var reloaded = ser.Deserialize(resaved, new ChunkPos(0, 0), readReg);
        Assert.False(reloaded.Corrupt);
        Assert.Empty(reloaded.Chunk!.BehaviorStates);
    }
}
