using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ChunkMesherFacesTests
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

    // 絵の側面は、外から見て絵が正しい向きに来るよう U と V を反転して描かれる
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

    // 法線で面の種類を決める: 0 = 上, 1 = 側面, 2 = 下
    private static int KindOf(Vec3 n) => n.Y > 0.5f ? 0 : n.Y < -0.5f ? 2 : 1;

    private static BlockDefinition FacesBlock(string name, string? top, string? side, string? bottom, string? texture = null, Color32? color = null) =>
        new(name, true, color ?? Base, Texture: texture, Faces: new BlockFaceTextures(top, side, bottom));

    [Fact]
    public void Faces_EachDirectionUsesItsOwnCell()
    {
        var (reg, world, chunk) = Setup();
        var grass = reg.Register(FacesBlock("t:grass", "art:t", "art:s", "art:d"));
        chunk.Set(5, 5, 5, grass);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);

        var names = new[] { "t", "s", "d" };
        var qt = Quad("art:t", names);
        var qs = SideQuad("art:s", names);
        var qd = Quad("art:d", names);
        Assert.NotEqual(TextureAtlasLayout.CellIndexFor("art:t", names), TextureAtlasLayout.CellIndexFor("art:s", names));
        Assert.NotEqual(TextureAtlasLayout.CellIndexFor("art:s", names), TextureAtlasLayout.CellIndexFor("art:d", names));
        Assert.NotEqual(TextureAtlasLayout.CellIndexFor("art:t", names), TextureAtlasLayout.CellIndexFor("art:d", names));

        for (int f = 0; f < 6; f++)
        {
            int kind = KindOf(mesh.Normals[f * 4]);
            var expected = kind == 0 ? qt : kind == 2 ? qd : qs;
            for (int i = 0; i < 4; i++)
            {
                var uv = mesh.Uvs[f * 4 + i];
                Assert.Equal(expected[i], uv);
                AssertInCell(uv, kind == 0 ? "art:t" : kind == 2 ? "art:d" : "art:s", names);
            }
        }
        // 上は 4 頂点、下は 4 頂点、側面は 16 頂点
        Assert.Equal(4, mesh.Normals.Count(n => KindOf(n) == 0));
        Assert.Equal(4, mesh.Normals.Count(n => KindOf(n) == 2));
        Assert.Equal(16, mesh.Normals.Count(n => KindOf(n) == 1));
    }

    [Fact]
    public void Faces_ArtFaces_AreWhiteTimesAo()
    {
        var (reg, world, chunk) = Setup();
        var grass = reg.Register(FacesBlock("t:grass", "art:t", "art:s", "art:d"));
        chunk.Set(5, 5, 5, grass);
        var mesh = Build(world, reg);
        Assert.All(mesh.Colors, c => Assert.Equal(White, c));
    }

    [Fact]
    public void Faces_MixedArtAndPattern_ColorPerFace()
    {
        var (reg, world, chunk) = Setup();
        var grass = reg.Register(new BlockDefinition("t:grass", true, Base, Faces: new BlockFaceTextures("art:t", null, null)));
        chunk.Set(5, 5, 5, grass);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);

        // 上は絵なので白、側面と下は模様なのでブロック色（孤立ブロックなので AO は効かない）
        var speckle = Quad(TextureAtlasLayout.DefaultPattern, new string[0]);
        for (int f = 0; f < 6; f++)
        {
            int kind = KindOf(mesh.Normals[f * 4]);
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(kind == 0 ? White : Base, mesh.Colors[f * 4 + i]);
                if (kind != 0)
                    Assert.Equal(speckle[i], mesh.Uvs[f * 4 + i]);
            }
        }
    }

    [Fact]
    public void Faces_MissingFaceFallsBackToTexture()
    {
        var (reg, world, chunk) = Setup();
        var grass = reg.Register(new BlockDefinition("t:grass", true, Base, Texture: "grain", Faces: new BlockFaceTextures("art:t", null, null)));
        chunk.Set(5, 5, 5, grass);
        var mesh = Build(world, reg);
        var names = new[] { "t" };
        var grain = Quad("grain", names);
        for (int f = 0; f < 6; f++)
        {
            int kind = KindOf(mesh.Normals[f * 4]);
            if (kind == 0) continue;
            for (int i = 0; i < 4; i++)
                Assert.Equal(grain[i], mesh.Uvs[f * 4 + i]);
        }
    }

    [Fact]
    public void Faces_OnlyTopVisible_StackedBlocks()
    {
        var (reg, world, chunk) = Setup();
        var grass = reg.Register(FacesBlock("t:grass", "art:t", "art:s", "art:d"));
        chunk.Set(5, 5, 5, grass);
        chunk.Set(5, 6, 5, grass);
        var mesh = Build(world, reg);
        Assert.Equal(40, mesh.Vertices.Count);

        var names = new[] { "t", "s", "d" };
        var qt = Quad("art:t", names);
        var qs = SideQuad("art:s", names);
        var qd = Quad("art:d", names);
        // 上は上のブロックの上面 1 枚、下は下のブロックの下面 1 枚、側面は 2 段で 8 枚
        Assert.Equal(4, mesh.Normals.Count(n => KindOf(n) == 0));
        Assert.Equal(4, mesh.Normals.Count(n => KindOf(n) == 2));
        Assert.Equal(32, mesh.Normals.Count(n => KindOf(n) == 1));
        for (int f = 0; f < 10; f++)
        {
            int kind = KindOf(mesh.Normals[f * 4]);
            var expected = kind == 0 ? qt : kind == 2 ? qd : qs;
            for (int i = 0; i < 4; i++)
                Assert.Equal(expected[i], mesh.Uvs[f * 4 + i]);
        }
    }

    [Fact]
    public void SingleTexture_Unchanged()
    {
        // Texture 1 つだけ（Faces なし）の孤立ブロックは、24 頂点すべてが同じ升
        var (reg, world, chunk) = Setup();
        var artBlock = reg.Register(new BlockDefinition("t:a", true, Base, Texture: "art:a"));
        chunk.Set(5, 5, 5, artBlock);
        var artMesh = Build(world, reg);
        Assert.Equal(24, artMesh.Vertices.Count);
        // Issue #20: 側面（法線が水平）は Faces なしでも V を反転する。上面・下面は従来どおり
        var qa = Quad("art:a", new[] { "a" });
        var sa = SideQuad("art:a", new[] { "a" });
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 4; i++)
                Assert.Equal((artMesh.Normals[f * 4].Y == 0f ? sa : qa)[i], artMesh.Uvs[f * 4 + i]);

        var (reg2, world2, chunk2) = Setup();
        var grainBlock = reg2.Register(new BlockDefinition("t:g", true, Base, Texture: "grain"));
        chunk2.Set(5, 5, 5, grainBlock);
        var grainMesh = Build(world2, reg2);
        var qg = Quad("grain", new string[0]);
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 4; i++)
                Assert.Equal(qg[i], grainMesh.Uvs[f * 4 + i]);

        // Faces なしの定義と、Faces の 3 面が同じ art:a の定義は、メッシュが完全に一致する
        var (reg3, world3, chunk3) = Setup();
        var same = reg3.Register(new BlockDefinition("t:a", true, Base, Texture: "art:a",
            Faces: new BlockFaceTextures("art:a", "art:a", "art:a")));
        chunk3.Set(5, 5, 5, same);
        var sameMesh = Build(world3, reg3);

        Assert.True(artMesh.Vertices.SequenceEqual(sameMesh.Vertices));
        Assert.True(artMesh.Normals.SequenceEqual(sameMesh.Normals));
        // UV は、Faces を持つ側のブロックの側面だけが V 反転（上下の面は一致する）
        for (int f = 0; f < 6; f++)
        {
            var q = KindOf(artMesh.Normals[f * 4]) == 1 ? SideQuad("art:a", new[] { "a" }) : qa;
            for (int i = 0; i < 4; i++)
                Assert.Equal(q[i], sameMesh.Uvs[f * 4 + i]);
        }
        Assert.True(artMesh.Colors.SequenceEqual(sameMesh.Colors));
        Assert.True(artMesh.Indices.SequenceEqual(sameMesh.Indices));
    }

    [Fact]
    public void Faces_ShapedBlock_BoxFacesUseDirection()
    {
        var (reg, world, chunk) = Setup();
        var column = new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
        var shape = new BlockShape("post", false, column, new List<ShapeArm>());
        var post = reg.Register(new BlockDefinition("t:post", false, Base, null, shape, null, true, false,
            new BlockFaceTextures("art:t", "art:s", "art:d")));
        chunk.Set(5, 5, 5, post);
        var mesh = Build(world, reg);
        Assert.Equal(24, mesh.Vertices.Count);

        var names = new[] { "t", "s", "d" };
        var qt = Quad("art:t", names);
        var qs = SideQuad("art:s", names);
        var qd = Quad("art:d", names);
        for (int f = 0; f < 6; f++)
        {
            int kind = KindOf(mesh.Normals[f * 4]);
            var expected = kind == 0 ? qt : kind == 2 ? qd : qs;
            for (int i = 0; i < 4; i++)
                Assert.Equal(expected[i], mesh.Uvs[f * 4 + i]);
        }
    }

    // #294: 世界の床（y=0）の下は世界の外で、底面を描かない。上面は描く
    [Fact]
    public void Faces_BlockOnWorldFloor_HasNoBottomFace()
    {
        var (reg, world, chunk) = Setup();
        var stone = reg.Register(new BlockDefinition("t:stone", true, Base));
        chunk.Set(5, 0, 5, stone);
        var mesh = Build(world, reg);
        Assert.Equal(5 * 4, mesh.Vertices.Count);
        Assert.DoesNotContain(new Vec3(0, -1, 0), mesh.Normals);
        Assert.Contains(new Vec3(0, 1, 0), mesh.Normals);
    }

    [Fact]
    public void Faces_ShapedBlockOnWorldFloor_HasNoBottomFace()
    {
        var (reg, world, chunk) = Setup();
        var column = new Box(new Vec3(0.375f, 0, 0.375f), new Vec3(0.625f, 1, 0.625f));
        var shape = new BlockShape("post", false, column, new List<ShapeArm>());
        var post = reg.Register(new BlockDefinition("t:post", false, Base, null, shape, null, true, false,
            new BlockFaceTextures("art:t", "art:s", "art:d")));
        chunk.Set(5, 0, 5, post);
        var mesh = Build(world, reg);
        Assert.Equal(20, mesh.Vertices.Count);
        Assert.DoesNotContain(new Vec3(0, -1, 0), mesh.Normals);
    }
}
