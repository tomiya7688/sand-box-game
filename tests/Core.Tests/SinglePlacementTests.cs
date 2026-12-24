using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 単体ブロックを置けるかの判定。予告（赤・緑）と設置（EditBlock）が同じ規則を使うことを確かめる。
public class SinglePlacementTests
{
    private static readonly Color32 Gray = new(128, 128, 128);
    private static readonly WorldPos Target = new(5, 5, 5);

    private sealed class Rig
    {
        public World World { get; }
        public ushort Stone { get; }
        public ushort Water { get; }
        public ushort Glass { get; }

        public Rig()
        {
            var registry = new BlockRegistry();
            Stone = registry.Register(new BlockDefinition("test:stone", true, Gray));
            // 水は透明な液体、ガラスは透明で形のないブロック。レイはどちらも通す。
            Water = registry.Register(new BlockDefinition("test:water", false, Gray, Liquid: true));
            Glass = registry.Register(new BlockDefinition("test:glass", false, Gray));
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
        }
    }

    [Fact]
    public void Air_InLoadedChunk_CanPlace()
    {
        var rig = new Rig();
        Assert.True(SinglePlacement.CanPlace(rig.World, Target));
    }

    [Fact]
    public void Stone_CannotPlace()
    {
        var rig = new Rig();
        rig.World.SetBlock(Target, rig.Stone);
        Assert.False(SinglePlacement.CanPlace(rig.World, Target));
    }

    [Fact]
    public void Water_CannotPlace()
    {
        var rig = new Rig();
        rig.World.SetBlock(Target, rig.Water);
        Assert.False(SinglePlacement.CanPlace(rig.World, Target));
    }

    [Fact]
    public void Glass_CannotPlace()
    {
        var rig = new Rig();
        rig.World.SetBlock(Target, rig.Glass);
        Assert.False(SinglePlacement.CanPlace(rig.World, Target));
    }

    [Fact]
    public void UnloadedChunk_CannotPlace()
    {
        var rig = new Rig();
        Assert.False(SinglePlacement.CanPlace(rig.World, new WorldPos(100, 5, 100)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(Chunk.Height)]
    public void OutOfHeight_CannotPlace(int y)
    {
        var rig = new Rig();
        Assert.False(SinglePlacement.CanPlace(rig.World, new WorldPos(5, y, 5)));
    }
}
