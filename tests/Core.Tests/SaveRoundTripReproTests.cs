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

    // 向きの行が無い形のブロックは、読込で向き（North）を補っても、読み直して保存したバイト列が安定していなければならない。
    // 案 A: 読込で補った向きは警告なしで、次の保存で行を書く。そのため 1 回目の保存（向きの行なし）と 2 回目の保存（向きの行あり）は違ってよい。
    // 2 回目の保存と、それを読み直して保存した 3 回目の保存は一致しなければならない。
    [Fact]
    public void FacingBlockWithoutFacingRow_FirstSaveThenReloadAndResave_SecondAndThirdSaveBytesMatch()
    {
        var (reg, shapedId) = Registry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, shapedId);
        // 向きは設定しない（向きの行が無い状態で 1 回目を保存する）

        var serializer = new ChunkSerializer();
        var first = serializer.Serialize(chunk, reg);
        var loadedOnce = serializer.Deserialize(first, chunk.Pos, reg);
        var second = serializer.Serialize(loadedOnce.Chunk!, reg);
        var loadedTwice = serializer.Deserialize(second, chunk.Pos, reg);
        var third = serializer.Serialize(loadedTwice.Chunk!, reg);

        Assert.Equal(second, third);
    }

    // Issue #456 の裏付け: 保存して読み直すと、看板の文字・保留の操作・向きがそのまま残る（値の往復）。
    // 再保存のバイト列が一致しても、読込で値が消えていれば失われているので、値そのものを比べる。
    [Fact]
    public void SaveLoad_KeepsSignTextPendingAndFacing_ForBlocksThatHaveThem()
    {
        var (reg, shapedId) = Registry();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, shapedId);
        chunk.SetFacing(1, 2, 3, Facing.East);
        chunk.SetBehaviorState(1, 2, 3, new BlockBehaviorState("idle", 4, InteractPending: true, ReceivedSignal: 2, SignText: "看板の文字"));

        var serializer = new ChunkSerializer();
        var loaded = serializer.Deserialize(serializer.Serialize(chunk, reg), chunk.Pos, reg);

        Assert.False(loaded.Corrupt);
        var s = loaded.Chunk!.GetBehaviorState(1, 2, 3)!.Value;
        Assert.Equal("看板の文字", s.SignText);
        Assert.True(s.InteractPending);
        Assert.Equal(Facing.East, loaded.Chunk.GetFacing(1, 2, 3));
    }

    // 保留中の操作（InteractPending）は、保存して読み直し、再保存してもバイト列が変わってはいけない。
    // 保留は保存・読込とも残すので、再保存のバイト列も一致する（Issue #456）。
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
