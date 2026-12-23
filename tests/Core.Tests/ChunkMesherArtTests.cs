using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherArtTests
{
    private static readonly Color32 Base = new(200, 100, 50);
    private static readonly Color32 White = new(255, 255, 255);

    private static (BlockRegistry reg, World world, Chunk chunk) Setup()
    {
        var reg = new BlockRegistry();
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        world.AddChunk(chunk);
        return (reg, world, chunk);
    }

    private static MeshData Build(World w, BlockRegistry r) => new ChunkMesher().Build(w, new ChunkPos(0, 0), r);

    private static Vec2[] Quad(string texture, IReadOnlyList<string> names) => new[]
    {
        TextureAtlasLayout.CellUvFor(texture, names, 0, 0), TextureAtlasLayout.CellUvFor(texture, names, 0, 1),
        TextureAtlasLayout.CellUvFor(texture, names, 1, 1), TextureAtlasLayout.CellUvFor(texture, names, 1, 0),
    };

    // 側面（法線が水平）は U と V を反転した並び（外から見て絵が正しい向きに来る）
    private static Vec2[] SideQuad(string texture, IReadOnlyList<string> names) => new[]
    {
        TextureAtlasLayout.CellUvFor(texture, names, 1, 1), TextureAtlasLayout.CellUvFor(texture, names, 1, 0),
        TextureAtlasLayout.CellUvFor(texture, names, 0, 0), TextureAtlasLayout.CellUvFor(texture, names, 0, 1),
    };

    // uv が texture の升の範囲（セルの角 (0,0)-(1,1)）に入っていること
    private static void AssertInCell(Vec2 uv, string texture, IReadOnlyList<string> names)
    {
        var lo = TextureAtlasLayout.CellUvFor(texture, names, 0, 0);
        var hi = TextureAtlasLayout.CellUvFor(texture, names, 1, 1);
        Assert.InRange(uv.X, lo.X, hi.X);
        Assert.InRange(uv.Y, lo.Y, hi.Y);
    }

    [Fact]
    public void ArtBlock_IsolatedFaces_AreWhite()
    {
        var (reg, world, chunk) = Setup();
        var art = reg.Register(new BlockDefinition("t:art", true, Base, null, null, "art:a"));
        chunk.Set(5, 5, 5, art);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);
        Assert.All(mesh.Colors, c => Assert.Equal(White, c));
    }

    private static MeshData BuildAoScene(Color32 color, string? texture)
    {
        var (reg, world, chunk) = Setup();
        var floor = reg.Register(new BlockDefinition("t:floor", true, new Color32(9, 9, 9)));
        var b = reg.Register(new BlockDefinition("t:b", true, color, null, null, texture));
        // 床と、角に当たる 1 ブロックで AO level が 3 でない頂点を作る
        for (int x = 3; x <= 8; x++)
        for (int z = 3; z <= 8; z++)
            chunk.Set(x, 4, z, floor);
        chunk.Set(5, 5, 5, b);
        chunk.Set(6, 5, 5, floor);
        chunk.Set(6, 6, 6, floor);
        return Build(world, reg);
    }

    [Fact]
    public void ArtBlock_ColorsEqualWhiteBlockColors_WithAoNeighbours()
    {
        var plain = BuildAoScene(White, null);
        var art = BuildAoScene(Base, "art:a");
        Assert.Equal(plain.Colors.Count, art.Colors.Count);
        // 床の色は両方同じで、b の色だけが違う。全体の列が一致する必要があるので床は同色にしてある。
        // b の面だけを比べるため、位置が (5,5,5) のブロックの頂点に絞る
        var p = Pick(plain);
        var a = Pick(art);
        Assert.Equal(p, a);
        Assert.Contains(a, c => c.R == c.G && c.G == c.B && c.R < 255);
    }

    private static List<Color32> Pick(MeshData m)
    {
        var list = new List<Color32>();
        for (int i = 0; i < m.Vertices.Count; i++)
        {
            var v = m.Vertices[i];
            if (v.X >= 5f && v.X <= 6f && v.Y >= 5f && v.Y <= 6f && v.Z >= 5f && v.Z <= 6f)
                list.Add(m.Colors[i]);
        }
        return list;
    }

    [Fact]
    public void ArtBlock_Uvs_UseArtCell()
    {
        var (reg, world, chunk) = Setup();
        var art = reg.Register(new BlockDefinition("t:art", true, Base, null, null, "art:a"));
        chunk.Set(5, 5, 5, art);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);
        var expected = Quad("art:a", new[] { "a" });
        var side = SideQuad("art:a", new[] { "a" });
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 4; i++)
            {
                var uv = mesh.Uvs[f * 4 + i];
                Assert.Equal((mesh.Normals[f * 4].Y == 0f ? side : expected)[i], uv);
                Assert.InRange(uv.X, 0.25f, 0.5f);
                Assert.InRange(uv.Y, 0.25f, 0.5f);
            }
    }

    // Issue #20: texture だけ（Faces なし）の art 指定でも、側面（法線が水平）の V は反転して描く。
    // 上面・下面は反転しない。Faces 付きのブロックと同じ UV 規則になることを確かめる。
    [Fact]
    public void ArtBlockWithTextureOnly_SideFacesHaveFlippedV()
    {
        var (reg, world, chunk) = Setup();
        var art = reg.Register(new BlockDefinition("t:art", true, Base, null, null, "art:a"));
        chunk.Set(5, 5, 5, art);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);
        var names = new[] { "a" };
        var plain = new[]
        {
            TextureAtlasLayout.CellUvFor("art:a", names, 0, 0), TextureAtlasLayout.CellUvFor("art:a", names, 0, 1),
            TextureAtlasLayout.CellUvFor("art:a", names, 1, 1), TextureAtlasLayout.CellUvFor("art:a", names, 1, 0),
        };
        var flipped = new[]
        {
            TextureAtlasLayout.CellUvFor("art:a", names, 1, 1), TextureAtlasLayout.CellUvFor("art:a", names, 1, 0),
            TextureAtlasLayout.CellUvFor("art:a", names, 0, 0), TextureAtlasLayout.CellUvFor("art:a", names, 0, 1),
        };
        int sides = 0;
        for (int f = 0; f < 6; f++)
        {
            bool horizontal = mesh.Normals[f * 4].Y == 0f;
            if (horizontal) sides++;
            var expected = horizontal ? flipped : plain;
            for (int i = 0; i < 4; i++) Assert.Equal(expected[i], mesh.Uvs[f * 4 + i]);
        }
        Assert.Equal(4, sides);
    }

    [Fact]
    public void TwoArtNames_UseCells5And6()
    {
        var (reg, world, chunk) = Setup();
        var a = reg.Register(new BlockDefinition("t:a", true, Base, null, null, "art:a"));
        var b = reg.Register(new BlockDefinition("t:b", true, Base, null, null, "art:b"));
        chunk.Set(5, 5, 5, a);
        chunk.Set(9, 5, 5, b);
        var mesh = Build(world, reg);
        var names = new[] { "a", "b" };
        var qa = Quad("art:a", names);
        var qb = Quad("art:b", names);
        var sa = SideQuad("art:a", names);
        var sb = SideQuad("art:b", names);
        Assert.Equal(48, mesh.Vertices.Count);
        for (int f = 0; f < 12; f++)
        {
            bool isA = mesh.Vertices[f * 4].X <= 6f;
            bool side = mesh.Normals[f * 4].Y == 0f;
            var expected = isA ? (side ? sa : qa) : (side ? sb : qb);
            for (int i = 0; i < 4; i++) Assert.Equal(expected[i], mesh.Uvs[f * 4 + i]);
        }
        // 升 5 と 6 は別の範囲
        Assert.NotEqual(qa[0], qb[0]);
        Assert.Equal(5, TextureAtlasLayout.CellIndexFor("art:a", names));
        Assert.Equal(6, TextureAtlasLayout.CellIndexFor("art:b", names));
        AssertInCell(qa[0], "art:a", names);
        AssertInCell(qb[0], "art:b", names);
    }

    [Fact]
    public void ArtBlockAndPatternBlock_ColorsAreIndependent()
    {
        var (reg, world, chunk) = Setup();
        var plain = reg.Register(new BlockDefinition("t:plain", true, Base));
        var art = reg.Register(new BlockDefinition("t:art", true, Base, null, null, "art:a"));
        chunk.Set(5, 5, 5, plain);
        chunk.Set(9, 5, 5, art);
        var mesh = Build(world, reg);
        Assert.Equal(48, mesh.Vertices.Count);
        for (int i = 0; i < mesh.Vertices.Count; i++)
        {
            // 平ブロック（x 5〜6）の頂点は、上面の 0.001 マスの広がりを含めても 6 + MeshNear.Tol 以下
            bool isPlain = mesh.Vertices[i].X <= 6f + MeshNear.Tol;
            Assert.Equal(isPlain ? AmbientOcclusion.Apply(Base, 3) : White, mesh.Colors[i]);
        }
    }

    [Fact]
    public void ArtShapedBlock_BoxFacesAreWhite()
    {
        var (reg, world, chunk) = Setup();
        var column = new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
        var shape = new BlockShape("post", false, column, new List<ShapeArm>());
        var post = reg.Register(new BlockDefinition("t:post", false, Base, null, shape, "art:a"));
        chunk.Set(5, 5, 5, post);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);
        Assert.All(mesh.Colors, c => Assert.Equal(White, c));
        var expected = Quad("art:a", new[] { "a" });
        var side = SideQuad("art:a", new[] { "a" });
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 4; i++)
                Assert.Equal((mesh.Normals[f * 4].Y == 0f ? side : expected)[i], mesh.Uvs[f * 4 + i]);
    }
}
