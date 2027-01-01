using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockLightTests
{
    private static (BlockRegistry reg, World world, ushort stone, ushort torch) Setup()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("t:stone", true, new Color32(200, 200, 200)));
        var torch = reg.Register(new BlockDefinition("t:lamp", false, new Color32(200, 200, 200), Light: 14,
            Shape: new BlockShape("lamp", false, new Box(new Vec3(0.4f, 0, 0.4f), new Vec3(0.6f, 0.6f, 0.6f)), System.Array.Empty<ShapeArm>())));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        return (reg, world, stone, torch);
    }

    private static BlockLight Light(World w, BlockRegistry r, int cx = 0) =>
        BlockLight.Compute(w, new ChunkPos(cx, 0), r, new HashSet<WorldPos>());

    [Fact]
    public void Level_DropsByOnePerCell_AndStoneWallBlocksIt()
    {
        var (reg, world, stone, torch) = Setup();
        world.SetBlock(new WorldPos(5, 10, 5), torch);
        Assert.Equal(14, Light(world, reg).At(new WorldPos(5, 10, 5)));
        Assert.Equal(11, Light(world, reg).At(new WorldPos(8, 10, 5)));

        // 石の箱で囲むと、外には届かない
        foreach (var (x, y, z) in new[] { (4, 10, 5), (6, 10, 5), (5, 9, 5), (5, 11, 5), (5, 10, 4), (5, 10, 6) })
            world.SetBlock(new WorldPos(x, y, z), stone);
        Assert.Equal(0, Light(world, reg).At(new WorldPos(8, 10, 5)));
    }

    [Fact]
    public void Mesh_HasGlowOnlyWhileTorchExists()
    {
        var (reg, world, stone, torch) = Setup();
        world.SetBlock(new WorldPos(5, 9, 5), stone);
        var mesher = new ChunkMesher();
        Assert.Empty(mesher.Build(world, new ChunkPos(0, 0), reg).Glow.Indices);

        world.SetBlock(new WorldPos(5, 10, 5), torch);
        var mesh = mesher.Build(world, new ChunkPos(0, 0), reg);
        // 松明の下の石の上面は、松明のマスの明るさ 14 で光る
        var i = mesh.Glow.Vertices.FindIndex(v => v.Y > 10.001f && v.Y < 10.003f && v.X < 5f && v.Z < 5f);
        Assert.True(i >= 0);
        Assert.Equal(BlockLight.Tint(new Color32(200, 200, 200), 14), mesh.Glow.Colors[i]);

        world.SetBlock(new WorldPos(5, 10, 5), 0);
        Assert.Empty(mesher.Build(world, new ChunkPos(0, 0), reg).Glow.Indices);
    }

    [Fact]
    public void Light_CrossesChunkBorder_AndEditsRemeshNeighbor()
    {
        var (reg, world, stone, torch) = Setup();
        var other = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(other);
        other.MeshDirty = false;

        world.SetBlock(new WorldPos(10, 10, 5), torch); // 境界ではないマス
        Assert.True(other.MeshDirty);
        Assert.Equal(8, Light(world, reg, 1).At(new WorldPos(16, 10, 5)));

        other.MeshDirty = false;
        world.SetBlock(new WorldPos(12, 10, 5), stone); // 光をさえぎる
        Assert.True(other.MeshDirty);

        other.MeshDirty = false;
        world.MoveBlocks(new[] { (new WorldPos(10, 10, 5), new WorldPos(9, 10, 5)) });
        Assert.True(other.MeshDirty);
        // 石を回り込むので 2 マス遠くなる
        Assert.Equal(5, Light(world, reg, 1).At(new WorldPos(16, 10, 5)));
    }

    [Fact]
    public void AddChunk_RegistersExistingLight()
    {
        var (reg, world, _, torch) = Setup();
        var other = new Chunk(new ChunkPos(1, 0));
        other.Set(0, 10, 5, torch);
        world.AddChunk(other);
        Assert.Equal(13, Light(world, reg).At(new WorldPos(15, 10, 5)));
        world.RemoveChunk(new ChunkPos(1, 0));
        Assert.Equal(0, Light(world, reg).At(new WorldPos(15, 10, 5)));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("15", 15)]
    [InlineData("null", 0)]
    [InlineData("16", -1)]
    [InlineData("-1", -1)]
    [InlineData("1.5", -1)]
    [InlineData("\"3\"", -1)]
    public void Json_LightMustBeIntegerFrom0To15(string value, int expected)
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "m", "blocks"));
            File.WriteAllText(Path.Combine(dir, "m", "blocks", "a.json"),
                $"{{\"id\":\"m:a\",\"color\":[1,2,3],\"light\":{value}}}");
            var reg = new BlockRegistry();
            var report = new LoadReport();
            new ModLoader(reg, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary()).LoadMods(dir);
            if (expected < 0) Assert.False(reg.TryIdOf("m:a", out _));
            else Assert.Equal(expected, reg.Get(reg.IdOf("m:a")).Light);
        }
        finally { Directory.Delete(dir, true); }
    }
}
