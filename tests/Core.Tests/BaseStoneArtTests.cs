using System.Collections.Generic;
using System.Linq;
using SandBox.Core;
using SandBox.Core.Art;

namespace Core.Tests;

/// <summary>base:stone（石）が、実の mods/base で BaseBlockArt の石の絵を使い、平らな灰色（128）で描かれないことを確かめる。</summary>
public class BaseStoneArtTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary()).LoadMods(RealModsRoot());
        return (report, blocks);
    }

    private static ArtColor Pixel(byte[] rgba, int x, int y)
    {
        int i = (y * TextureAtlasLayout.AtlasSize + x) * 4;
        return new ArtColor(rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]);
    }

    [Fact]
    public void Stone_UsesTheStoneArt_ForAllFaces()
    {
        var (report, blocks) = Load();
        Assert.Empty(report.Warnings);

        var def = blocks.Get(blocks.IdOf("base:stone"));
        Assert.Equal("art:stone", def.TextureFor(BlockFace.Top));
        Assert.Equal("art:stone", def.TextureFor(BlockFace.Side));
        Assert.Equal("art:stone", def.TextureFor(BlockFace.Bottom));
    }

    [Fact]
    public void Stone_RenderedTile_MatchesTheStoneArt_NotFlatGrey()
    {
        var (_, blocks) = Load();
        var canvas = BaseBlockArt.Create("stone");
        byte[] stoneRgba = canvas.CompositeRgba();
        var artColors = new HashSet<ArtColor>();
        for (int y = 0; y < canvas.Size; y++)
            for (int x = 0; x < canvas.Size; x++)
            {
                int i = (y * canvas.Size + x) * 4;
                artColors.Add(new ArtColor(stoneRgba[i], stoneRgba[i + 1], stoneRgba[i + 2], stoneRgba[i + 3]));
            }
        // 絵の基準を取り違えていないことの確認（平らな灰色ではない）
        Assert.True(artColors.Count > 1);

        var world = new World(blocks);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, blocks.IdOf("base:stone"));
        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), blocks);
        Assert.Equal(24, mesh.Vertices.Count);

        byte[] atlas = TextureAtlasLayout.BuildRgba(new[] { new ArtTile("stone", stoneRgba, canvas.Size) });

        // 石の升の左上（模様の後ろに並ぶ）。面の端の UV は隣の升に当たるので、升の内側へ寄せて読む。
        var origin = TextureAtlasLayout.CellUvFor("art:stone", new[] { "stone" }, 0f, 0f);
        int originX = (int)MathF.Round(origin.X * TextureAtlasLayout.AtlasSize);
        int originY = (int)MathF.Round(origin.Y * TextureAtlasLayout.AtlasSize);
        foreach (var uv in mesh.Uvs)
        {
            int px = originX + Math.Clamp((int)MathF.Floor(uv.X * TextureAtlasLayout.AtlasSize - originX - 0.5f), 0, TextureAtlasLayout.TileSize - 1);
            int py = originY + Math.Clamp((int)MathF.Floor(uv.Y * TextureAtlasLayout.AtlasSize - originY - 0.5f), 0, TextureAtlasLayout.TileSize - 1);
            var sampled = Pixel(atlas, px, py);
            Assert.NotEqual(new ArtColor(128, 128, 128, 255), sampled);
            Assert.Contains(sampled, artColors);
        }
    }
}
