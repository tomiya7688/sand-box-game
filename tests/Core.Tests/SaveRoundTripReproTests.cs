using System.Reflection;
using SandBox.Core;
using Xunit;

namespace SandBox.Core.Tests;

// Issue #456: 保存と読込の往復（保存 → 読込 → 再保存）で起きる 3 件の再現テスト。
// 期待値は Issue の本文に従う（今の挙動の記録ではない）。直す前は失敗する想定。
public class SaveRoundTripReproTests
{
    // 形を持つブロック（向きあり）と、形を持たないブロックを登録する
    private static (BlockRegistry Reg, ushort ShapedId) Registry()
    {
        var shape = new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("test:stone", true, new Color32(1, 1, 1)));
        var shapedId = reg.Register(new BlockDefinition("test:sign", true, new Color32(1, 1, 1), Shape: shape));
        return (reg, shapedId);
    }

    // 看板の文字は、保存して読み直しても消えない。
    // 現状はブロックの状態（BlockBehaviorState）に文字の欄が無く、chunk に保存されないので失敗する。
    // 欄の名前は SignText（string）と決め打ちしている。欄ができたら、読み直した値を比べる形に書き換える。
    [Fact]
    public void SignText_IsPersisted_BlockBehaviorStateHasTextField()
    {
        var prop = typeof(BlockBehaviorState).GetProperty("SignText", BindingFlags.Public | BindingFlags.Instance);

        Assert.True(
            prop is not null && prop.PropertyType == typeof(string),
            "看板の文字を入れる欄（BlockBehaviorState.SignText: string）が無いため、看板の文字は chunk に保存されず、読込で失われる。");
    }

    // 向きの行が無い形のブロックは、再保存でバイト列が変わってはいけない。
    // 読込で North を補完すると、再保存で向きの行が増えてバイト列が変わる。
    [Fact]
    public void FacingBlockWithoutFacingRow_SaveLoadSave_BytesMatch()
    {
        var (reg, shapedId) = Registry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, shapedId);
        // 向きは設定しない（向きの行が無い状態で保存する）

        var serializer = new ChunkSerializer();
        var first = serializer.Serialize(chunk, reg);
        var loaded = serializer.Deserialize(first, chunk.Pos, reg);
        var second = serializer.Serialize(loaded.Chunk!, reg);

        Assert.Equal(first, second);
    }

    // 保留中の操作（InteractPending）は、保存して読み直し、再保存してもバイト列が変わってはいけない。
    // 現状は読込で保留を捨てるため、再保存で保留のバイトが 0 に変わって失敗する（#441 と関係する）。
    [Fact]
    public void PendingInteract_SaveLoadSave_BytesMatch()
    {
        var (reg, _) = Registry();
        var stoneId = reg.TryIdOf("test:stone", out var sid) ? sid : throw new InvalidOperationException();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, stoneId);
        chunk.SetBehaviorState(1, 2, 3, new BlockBehaviorState("idle", 0, InteractPending: true, ReceivedSignal: 0));

        var serializer = new ChunkSerializer();
        var first = serializer.Serialize(chunk, reg);
        var loaded = serializer.Deserialize(first, chunk.Pos, reg);
        var second = serializer.Serialize(loaded.Chunk!, reg);

        Assert.Equal(first, second);
    }
}
