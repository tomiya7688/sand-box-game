// ワールド生成の最初の版（設計 2026-12-26 §5.4・§5.5）の振る舞い。実データ mods/base で作る。
// 地表・底の保護・水面・鉱石・新しいワールドの生成器を確かめる。
using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class WorldGenFirstVersionTests : IDisposable
{
    private const long Seed = 20261228;
    private const int ChunkSpan = 4; // -2..1 の 4×4 チャンク（掘る洞窟・木の境界をまたぐ範囲を含む）

    private readonly string _root = Path.Combine(Path.GetTempPath(), "worldgenfirst_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private sealed class Real
    {
        public required BlockRegistry Blocks { get; init; }
        public required ModLoader Loader { get; init; }
    }

    private Real LoadReal()
    {
        var root = Path.Combine(_root, "real");
        CopyDir(Path.Combine(RealModsRoot(), "base"), Path.Combine(root, "base"));
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(),
            new AnimationRegistry(), new StructureLibrary(), new BiomeRegistry());
        loader.LoadMods(root);
        Assert.Empty(report.Warnings);
        return new Real { Blocks = blocks, Loader = loader };
    }

    private static ushort Id(BlockRegistry blocks, string name)
    {
        Assert.True(blocks.TryIdOf(name, out var id), $"ブロック {name} が登録されていない");
        return id;
    }

    [Theory]
    [InlineData("terrain-1")]
    [InlineData("terrain-2")]
    public void Surface_EveryColumn_HasGrassOrSandAtSurfaceHeight_AndAirAbove(string version)
    {
        var real = LoadReal();
        var start = Start(real, version);
        var grass = Id(real.Blocks, "base:grass");
        var sand = Id(real.Blocks, "base:sand");

        int checkedColumns = 0;
        for (int cz = -ChunkSpan / 2; cz < ChunkSpan / 2; cz++)
        for (int cx = -ChunkSpan / 2; cx < ChunkSpan / 2; cx++)
        {
            var chunk = start.Generator.Generate(new ChunkPos(cx, cz), Seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int wx = cx * Chunk.SizeXZ + x, wz = cz * Chunk.SizeXZ + z;
                int h = start.Generator.SurfaceHeightAt(Seed, wx, wz);
                // 洞窟が無い版では、地表は必ず草か砂。洞窟ありの版は入口の列を掘るので、その列は除く
                if (version == WorldGenSelection.Terrain1 || !start.Generator.IsSurfaceDugAround(Seed, wx, wz))
                {
                    ushort top = chunk.Get(x, h, z);
                    Assert.True(top == grass || top == sand, $"({wx},{h},{wz}) の地表が草でも砂でもない: {top}");
                }
                Assert.Equal(0, chunk.Get(x, Chunk.Height - 1, z));
                checkedColumns++;
            }
        }
        Assert.Equal(ChunkSpan * ChunkSpan * Chunk.SizeXZ * Chunk.SizeXZ, checkedColumns);
    }

    [Theory]
    [InlineData("terrain-1")]
    [InlineData("terrain-2")]
    public void Floor_BottomLayer_IsNeverAir(string version)
    {
        var real = LoadReal();
        var start = Start(real, version);
        var stone = Id(real.Blocks, "base:stone");

        for (int cz = -2; cz < 2; cz++)
        for (int cx = -2; cx < 2; cx++)
        {
            var chunk = start.Generator.Generate(new ChunkPos(cx, cz), Seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
                Assert.Equal(stone, chunk.Get(x, 0, z));
        }
    }

    [Fact]
    public void Water_LowColumns_FillUpToSeaLevelMinusOne_AndNotAboveIt()
    {
        var real = LoadReal();
        var start = Start(real, WorldGenSelection.Terrain1);
        var water = Id(real.Blocks, "base:water");
        var sand = Id(real.Blocks, "base:sand");
        int sea = start.Generator.SeaLevel;

        int lowColumns = 0;
        for (int cz = -2; cz < 2; cz++)
        for (int cx = -2; cx < 2; cx++)
        {
            var chunk = start.Generator.Generate(new ChunkPos(cx, cz), Seed);
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                int wx = cx * Chunk.SizeXZ + x, wz = cz * Chunk.SizeXZ + z;
                int h = start.Generator.SurfaceHeightAt(Seed, wx, wz);
                if (h >= sea) { Assert.NotEqual(water, chunk.Get(x, sea, z)); continue; }
                lowColumns++;
                Assert.Equal(sand, chunk.Get(x, h, z));
                for (int y = h + 1; y < sea; y++) Assert.Equal(water, chunk.Get(x, y, z));
                Assert.NotEqual(water, chunk.Get(x, sea, z));
            }
        }
        Assert.True(lowColumns > 0, "テスト範囲に水の列が 1 つも無い（シードか範囲を見直す）");
    }

    [Fact]
    public void Ore_IsPlacedInStone_WithinItsHeightRange()
    {
        var real = LoadReal();
        var start = Start(real, WorldGenSelection.Terrain1);
        var stone = Id(real.Blocks, "base:stone");

        var ores = real.Loader.Ores.All.Select(o => (Block: Id(real.Blocks, o.Block), o)).ToList();
        Assert.NotEmpty(ores);
        var found = new HashSet<ushort>();

        for (int cz = -2; cz < 2; cz++)
        for (int cx = -2; cx < 2; cx++)
        {
            var chunk = start.Generator.Generate(new ChunkPos(cx, cz), Seed);
            for (int y = 0; y < Chunk.Height; y++)
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++)
            {
                ushort b = chunk.Get(x, y, z);
                foreach (var (block, o) in ores)
                {
                    if (b != block) continue;
                    found.Add(block);
                    Assert.InRange(y, o.MinY, o.MaxY);
                }
            }
        }
        foreach (var (block, o) in ores)
            Assert.True(found.Contains(block), $"鉱石 {o.Id} が範囲内に 1 つも置かれない");
        Assert.NotEqual(0, stone);
    }

    [Fact]
    public void NewWorld_UsesTheGeneratorChosenByWorldGenSelection_AndItBuildsFromRealData()
    {
        // 新しいワールドの生成器は WorldGenSelection が決める。現在の既定は terrain-2（設計 §5.1 は terrain-1 と書く。食い違いは報告）
        var chosen = WorldGenSelection.Choose(new WorldInfoLoadResult(WorldInfoLoadStatus.Missing, null));
        Assert.Equal(WorldGenSelection.Terrain2, chosen);

        var real = LoadReal();
        var start = Start(real, chosen);
        var chunk = start.Generator.Generate(new ChunkPos(0, 0), Seed);
        int h = start.Generator.SurfaceHeightAt(Seed, 0, 0);
        Assert.NotEqual(0, chunk.Get(0, h, 0));
        Assert.Equal(0, chunk.Get(0, Chunk.Height - 1, 0));
    }

    private static TerrainOneStart Start(Real real, string version)
    {
        var warnings = new List<string>();
        var start = TerrainOneStart.Create(real.Blocks, real.Loader.Biomes, real.Loader.WorldGen, real.Loader.Ores,
            Seed, null, warnings, version);
        Assert.Empty(warnings);
        return start;
    }

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "mods");
            if (Directory.Exists(Path.Combine(candidate, "base"))) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("mods/base が見つからない");
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(from, file);
            var dest = Path.Combine(to, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, true);
        }
    }
}
