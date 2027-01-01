using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #101: 単体の設置が理由を出さずに何もしないで終わる経路。置けない理由を SinglePlacement.Refusal が返す。
public class SinglePlacementRefusalTests
{
    private static World NewWorld(out ushort stone)
    {
        var registry = new BlockRegistry();
        stone = registry.Register(new BlockDefinition("test:stone", true, new Color32(128, 128, 128)));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        return world;
    }

    [Fact]
    public void Air_InLoadedChunk_HasNoRefusal()
    {
        var world = NewWorld(out _);
        Assert.Null(SinglePlacement.Refusal(world, new WorldPos(5, 5, 5)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(Chunk.Height)]
    public void OutOfHeight_GivesHeightReason(int y)
    {
        var world = NewWorld(out _);
        var reason = SinglePlacement.Refusal(world, new WorldPos(5, y, 5));
        Assert.NotNull(reason);
        Assert.Contains("高さ", reason);
    }

    [Fact]
    public void UnloadedChunk_GivesNotLoadedReason()
    {
        var world = NewWorld(out _);
        var reason = SinglePlacement.Refusal(world, new WorldPos(100, 5, 100));
        Assert.NotNull(reason);
        Assert.Contains("読み込まれていません", reason);
    }

    [Fact]
    public void OccupiedCell_GivesAlreadyBlockedReason()
    {
        var world = NewWorld(out var stone);
        world.SetBlock(new WorldPos(5, 5, 5), stone);
        var reason = SinglePlacement.Refusal(world, new WorldPos(5, 5, 5));
        Assert.NotNull(reason);
        Assert.Contains("既にブロック", reason);
    }

    [Fact]
    public void Refusal_AgreesWithCanPlace_ForEveryCase()
    {
        var world = NewWorld(out var stone);
        world.SetBlock(new WorldPos(6, 5, 5), stone);
        foreach (var p in new[] { new WorldPos(5, 5, 5), new WorldPos(6, 5, 5), new WorldPos(5, -1, 5), new WorldPos(100, 5, 100) })
            Assert.Equal(SinglePlacement.CanPlace(world, p), SinglePlacement.Refusal(world, p) is null);
    }
}
