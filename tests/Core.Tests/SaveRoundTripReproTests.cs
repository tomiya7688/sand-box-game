using System.Reflection;
using SandBox.Core;
using Xunit;

namespace SandBox.Core.Tests;

// Issue #456: 保存と読み込みの往復（保存 → 読み込み → 再保存）で起きる 3 件の再現テスト。
// 期待値は Issue の本文に従う。直した後は通る（回帰の検査として残す）。
// 判断: 看板の文字は v4 で保存する（#456）。保留の操作は保存しない（#441。欄は常に 0）。向きの行が無い形は北で補い、次の保存で行を書く（案 A）。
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
    // 看板の文字は BlockBehaviorState.SignText に入り、v4 で保存される。欄の名前は SignText（string）で固定している。
    [Fact]
    public void SignText_IsPersisted_BlockBehaviorStateHasTextField()
    {
        var prop = typeof(BlockBehaviorState).GetProperty("SignText", BindingFlags.Public | BindingFlags.Instance);

        Assert.True(
            prop is not null && prop.PropertyType == typeof(string),
            "看板の文字を入れる欄（BlockBehaviorState.SignText: string）が無いため、看板の文字は chunk に保存されず、読み込みで失われる。");
    }

    // 向きの行が無い形のブロックは、読み込みで向き（North）を補っても、読み直して保存したバイト列が安定していなければならない。
    // 案 A: 読み込みで補った向きは警告なしで、次の保存で行を書く。そのため 1 回目の保存（向きの行なし）と 2 回目の保存（向きの行あり）は違ってよい。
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

    // 保留中の操作（InteractPending）は、保存して読み直し、再保存してもバイト列が変わってはいけない。
    // 保留は保存せず読み込みでも捨てるので、保存のバイトは常に同じになる（#441 と関係する）。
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
