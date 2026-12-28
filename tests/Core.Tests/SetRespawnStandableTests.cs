using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #492: set_respawn の復帰位置が、固体の中（立てない場所）になることがあった。
// 復帰位置は、空気で、その下が固体の場所（立てる場所）でなければならない。ブロック ID はこのテスト専用の架空のもの。
public class SetRespawnStandableTests
{
    private static readonly WorldPos P = new(4, 10, 4);

    // テスト専用の ID を、名前空間と名前の 2 つの文字列から実行時に作る（C# に名前空間付きの文字列リテラルを書かない）
    private static string TestBlockId(string ns, string name) => ns + ":" + name;

    private sealed class Rig
    {
        public World World { get; }
        public ushort Stone { get; }
        public ushort Machine { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
            Stone = registry.Register(new BlockDefinition(TestBlockId("zz", "stone"), true, new Color32(9, 9, 9)));
            Machine = registry.Register(new BlockDefinition(TestBlockId("zz", "machine"), true, new Color32(1, 2, 3)));
            World.SetBlock(P, Machine);
        }
    }

    private static IReadOnlyList<PlannedEdit>? PlanUp(World world, int up, List<string> warnings) =>
        new EffectPlanner(world).TryPlan(P, new StateEffect[] { new SetRespawnEffect(up) }, new PlayerState(new WorldPos(0, 0, 0)), warnings);

    // 基準のマス（P）の 1 マス上（up=1）が固体の中。その上は空気で、下（固体）に立てる。復帰は、その空気のマスへ移る
    [Fact]
    public void SetRespawn_TargetInsideSolid_MovesToStandableAirAbove()
    {
        var rig = new Rig();
        rig.World.SetBlock(new WorldPos(P.X, P.Y + 1, P.Z), rig.Stone);
        var warnings = new List<string>();

        var plan = PlanUp(rig.World, 1, warnings);

        Assert.NotNull(plan);
        Assert.Equal(new[] { new RespawnEdit(new WorldPos(P.X, P.Y + 2, P.Z)) }, plan!.OfType<RespawnEdit>());
        Assert.Empty(warnings);
    }

    // 目標の上まで固体が続き、立てる場所が無い（世界の上端まで）ときは、復帰位置を変えず失敗させる
    [Fact]
    public void SetRespawn_NoStandableSpotAbove_IsRefusedWithWarning()
    {
        var rig = new Rig();
        for (int y = P.Y + 1; y < Chunk.Height; y++) rig.World.SetBlock(new WorldPos(P.X, y, P.Z), rig.Stone);
        var warnings = new List<string>();

        var plan = PlanUp(rig.World, 1, warnings);

        Assert.Null(plan);
        Assert.Single(warnings);
    }

    // 目標が空気で、その下も固体なら、今まで通り目標をそのまま使う（既存の動き）
    [Fact]
    public void SetRespawn_StandableTarget_IsUnchanged()
    {
        var rig = new Rig();

        var plan = PlanUp(rig.World, 1, new List<string>());

        Assert.Equal(new[] { new RespawnEdit(new WorldPos(P.X, P.Y + 1, P.Z)) }, plan!.OfType<RespawnEdit>());
    }
}
