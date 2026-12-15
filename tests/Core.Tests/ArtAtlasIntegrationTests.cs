using System.IO;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// mod の絵 → レジストリ → mesher → atlas の通し試験。
public class ArtAtlasIntegrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "artint_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private void Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), text);
    }

    private void PutPng(string mod, string name, byte[] png)
    {
        var dir = Path.Combine(_root, mod, "textures");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), png);
    }

    private static string Block(string id, string texture) =>
        $$"""{ "id": "{{id}}", "opaque": true, "color": [128, 128, 128], "texture": "{{texture}}" }""";

    private static ArtColor Pixel(byte[] rgba, int x, int y)
    {
        int i = (y * TextureAtlasLayout.AtlasSize + x) * 4;
        return new ArtColor(rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]);
    }

    [Fact]
    public void ModToMesherToAtlas_FaceUvSamplesTheDrawnPixel()
    {
        var canvas = new ArtCanvas(16);
        // Issue #20 の続き: +X 側面は外から見て頂点 3 が左下、頂点 1 が右上（U と V を反転）。その升の絵の角に色を置く
        canvas.Paint(0, 15, new ArtColor(255, 0, 0, 255));
        canvas.Paint(15, 0, new ArtColor(0, 0, 255, 255));
        PutPng("sample", "mine", PngEncoder.Encode(canvas));
        Put("sample", "blocks", "a.json", Block("sample:a", "art:mine"));

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        Assert.Empty(report.Warnings);
        Assert.Equal(new[] { "mine" }, blocks.ArtTextureNames);

        var world = new World(blocks);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, blocks.IdOf("sample:a"));
        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), blocks);
        Assert.Equal(24, mesh.Vertices.Count);

        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { new ArtTile("mine", canvas.CompositeRgba(), canvas.Size) });

        // 面の頂点 3 は絵の左下 (0,15)（赤）、頂点 1 は絵の右上 (15,0)（青）を指す
        var uv3 = mesh.Uvs[3];
        var uv1 = mesh.Uvs[1];
        Assert.Equal(new ArtColor(255, 0, 0, 255), Pixel(rgba, (int)MathF.Floor(uv3.X * TextureAtlasLayout.AtlasSize), (int)MathF.Floor(uv3.Y * TextureAtlasLayout.AtlasSize)));
        Assert.Equal(new ArtColor(0, 0, 255, 255), Pixel(rgba, (int)MathF.Floor(uv1.X * TextureAtlasLayout.AtlasSize), (int)MathF.Floor(uv1.Y * TextureAtlasLayout.AtlasSize)));
    }

    [Fact]
    public void ModToMesherToAtlas_SideFacesAreUprightFromOutside()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 15, new ArtColor(255, 0, 0, 255));   // 絵の左下: 赤
        canvas.Paint(15, 0, new ArtColor(0, 0, 255, 255));   // 絵の右上: 青
        PutPng("upright", "mine", PngEncoder.Encode(canvas));
        Put("upright", "blocks", "a.json", Block("upright:a", "art:mine"));

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        Assert.Empty(report.Warnings);

        var world = new World(blocks);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, blocks.IdOf("upright:a"));
        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), blocks);

        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { new ArtTile("mine", canvas.CompositeRgba(), canvas.Size) });

        // Faces の順: 0 = +X, 1 = -X, 4 = +Z, 5 = -Z。各面は頂点 4*face + k（k = 0..3）
        // 外から見て、左下の頂点は k=3、右上の頂点は k=1
        foreach (var face in new[] { 0, 1, 4, 5 })
        {
            Assert.Equal(new ArtColor(255, 0, 0, 255), SampleAt(rgba, mesh.Uvs[4 * face + 3]));
            Assert.Equal(new ArtColor(0, 0, 255, 255), SampleAt(rgba, mesh.Uvs[4 * face + 1]));
        }
    }

    static ArtColor SampleAt(byte[] rgba, Vec2 uv) => Pixel(rgba, (int)MathF.Floor(uv.X * TextureAtlasLayout.AtlasSize), (int)MathF.Floor(uv.Y * TextureAtlasLayout.AtlasSize));

    [Fact]
    public void ModToMesherToAtlas_32PngSamplesDrawnPixel()
    {
        var canvas = new ArtCanvas(32);
        // Issue #20 の続き: +X 側面は外から見て頂点 3 が左下、頂点 1 が右上（U と V を反転）。その升の絵の角に色を置く
        canvas.Paint(0, 31, new ArtColor(255, 0, 0, 255));
        canvas.Paint(31, 0, new ArtColor(0, 0, 255, 255));
        PutPng("sample32", "mine", PngEncoder.Encode(canvas));
        Put("sample32", "blocks", "a.json", Block("sample32:a", "art:mine"));

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        Assert.Empty(report.Warnings);

        var world = new World(blocks);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, blocks.IdOf("sample32:a"));
        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), blocks);

        byte[] rgba = TextureAtlasLayout.BuildRgba(new[] { new ArtTile("mine", canvas.CompositeRgba(), canvas.Size) });

        // 面の頂点 3 は絵の左下 (0,31)（赤）、頂点 1 は絵の右上 (31,0)（青）を指す
        var uv3 = mesh.Uvs[3];
        var uv1 = mesh.Uvs[1];
        Assert.Equal(new ArtColor(255, 0, 0, 255), Pixel(rgba, (int)MathF.Floor(uv3.X * TextureAtlasLayout.AtlasSize), (int)MathF.Floor(uv3.Y * TextureAtlasLayout.AtlasSize)));
        Assert.Equal(new ArtColor(0, 0, 255, 255), Pixel(rgba, (int)MathF.Floor(uv1.X * TextureAtlasLayout.AtlasSize), (int)MathF.Floor(uv1.Y * TextureAtlasLayout.AtlasSize)));
    }

    [Fact]
    public void NoArtWorld_AtlasPatternCellsUnchanged()
    {
        var blocks = new BlockRegistry();
        var plain = blocks.Register(new BlockDefinition("t:plain", true, new Color32(200, 100, 50)));
        var flat = blocks.Register(new BlockDefinition("t:flat", true, new Color32(200, 100, 50), null, null, "flat"));
        Assert.Empty(blocks.ArtTextureNames);

        // 模様のセル（添字 < Patterns.Length）は BuildPixels の値（1 画素 1 バイト）をそのまま灰色の RGB にする
        byte[] gray = TextureAtlasLayout.BuildPixels();
        byte[] rgba = TextureAtlasLayout.BuildRgba(Array.Empty<ArtTile>());
        for (int y = 0; y < TextureAtlasLayout.AtlasSize; y++)
        for (int x = 0; x < TextureAtlasLayout.AtlasSize; x++)
        {
            int cell = (y / TextureAtlasLayout.TileSize) * TextureAtlasLayout.Columns + x / TextureAtlasLayout.TileSize;
            if (cell >= ProceduralTile.Patterns.Length)
                continue;
            byte b = gray[y * TextureAtlasLayout.AtlasSize + x];
            var px = Pixel(rgba, x, y);
            Assert.Equal(b, px.R);
            Assert.Equal(b, px.G);
            Assert.Equal(b, px.B);
        }

        // 従来どおり、speckle の面は CellUv(speckle)、flat の面は CellUv(flat) に一致する
        Assert.Equal(TextureAtlasLayout.CellUv("speckle", 0, 0), SingleBlockUvs(blocks, plain)[0]);
        var flatUvs = SingleBlockUvs(blocks, flat);
        for (int f = 0; f < 6; f++)
        for (int i = 0; i < 4; i++)
            Assert.Equal(TextureAtlasLayout.CellUv("flat", QuadU[i], QuadV[i]), flatUvs[f * 4 + i]);
    }

    // ChunkMesher の面の頂点順（角 (0,0),(0,1),(1,1),(1,0)）
    private static readonly float[] QuadU = { 0f, 0f, 1f, 1f };
    private static readonly float[] QuadV = { 0f, 1f, 1f, 0f };

    // 単独の 1 ブロックだけを置いた chunk の頂点 UV（24 個）
    private static IReadOnlyList<Vec2> SingleBlockUvs(BlockRegistry blocks, ushort id)
    {
        var world = new World(blocks);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        chunk.Set(5, 5, 5, id);
        return new ChunkMesher().Build(world, new ChunkPos(0, 0), blocks).Uvs;
    }
}
