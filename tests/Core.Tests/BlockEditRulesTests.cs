using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>#532: 左クリック・右クリックで何をするかの規則（Godot 版とブラウザ版が共用する）。</summary>
public class BlockEditRulesTests
{
    private readonly BlockRegistry _blocks = new();
    private readonly World _world;
    private readonly ushort _stone;
    private static readonly Vec3 Eye = new(2.5f, 12.5f, 2.5f);
    private static readonly Vec3 East = new(1, 0, 0);

    public BlockEditRulesTests()
    {
        _stone = _blocks.Register(new BlockDefinition("test:stone", true, new Color32(1, 1, 1)));
        _world = new World(_blocks) { ProtectFloor = true };
        _world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        _world.SetBlock(new WorldPos(5, 12, 2), _stone);
    }

    private BlockEdit Decide(bool place, RayHit? hit, ushort? selected = null) =>
        BlockEditRules.Decide(place, _world, null, hit, selected, null, false, Eye, East);

    private static RayHit Hit => new(new WorldPos(5, 12, 2), new WorldPos(4, 12, 2));

    [Fact]
    public void NothingTargeted_DoesNothing() => Assert.Equal(BlockEditKind.None, Decide(true, null, _stone).Kind);

    [Fact]
    public void Break_TargetsTheHitBlock()
    {
        var e = Decide(false, Hit);
        Assert.Equal((BlockEditKind.Break, Hit.Block), (e.Kind, e.Pos));
    }

    [Fact]
    public void Place_GoesNextToTheHitFace()
    {
        var e = Decide(true, Hit, _stone);
        Assert.Equal((BlockEditKind.Place, Hit.Adjacent, _stone, Facing.East), (e.Kind, e.Pos, e.Id, e.Facing));
    }

    [Fact]
    public void Place_WithoutSelectionOrInsideBody_ExplainsWhy()
    {
        Assert.Equal(InitialBlockChoice.NoSelectionNotice, Decide(true, Hit).Message);
        var own = new RayHit(new WorldPos(3, 12, 2), new WorldPos(2, 12, 2));
        var e = Decide(true, own, _stone);
        Assert.Equal(BlockEditKind.Message, e.Kind);
        Assert.Contains("自分の体と重なる", e.Message);
    }

    [Fact]
    public void Break_Floor_IsRefused()
    {
        _world.SetBlock(new WorldPos(1, 0, 1), _stone);
        var e = Decide(false, new RayHit(new WorldPos(1, 0, 1), new WorldPos(1, 1, 1)));
        Assert.Equal(BlockEditKind.Message, e.Kind);
        Assert.Equal("世界の底は壊せません", e.Message);
    }
}
