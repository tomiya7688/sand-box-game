using System.Text;
using System.Text.Json;
using SandBox.Core.Art;

namespace Core.Tests;

/// <summary>
/// mods/base/textures/ に置いた草・土の絵（生成物）が、BaseBlockArt の出力と一致することを確かめる。
/// 手で直した絵や生成器を変えずに書き換えた絵は、ここで落ちる。
/// </summary>
public class BaseBlockArtFilesTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string TexturesRoot() => Path.Combine(RepoRoot(), "mods", "base", "textures");

    [Theory]
    [MemberData(nameof(Names))]
    public void CommittedPngs_MatchGenerator(string name)
    {
        byte[] committed = File.ReadAllBytes(Path.Combine(TexturesRoot(), name + ".png"));
        byte[] generated = PngEncoder.Encode(BaseBlockArt.Create(name));
        Assert.Equal(generated, committed);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void CommittedJsons_MatchGenerator(string name)
    {
        string committed = File.ReadAllText(Path.Combine(TexturesRoot(), name + ".art.json"), Encoding.UTF8);
        string generated = ArtProjectJson.Save(BaseBlockArt.Create(name));
        Assert.Equal(generated, committed);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void CommittedJsons_LoadBackAsSandboxArtV1_32x32(string name)
    {
        var store = new ArtFileStore(RepoRoot());
        Assert.True(store.TryLoad(name, out ArtCanvas? canvas, out string error), error);
        Assert.NotNull(canvas);
        Assert.Equal(32, canvas!.Size);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(TexturesRoot(), name + ".art.json"), Encoding.UTF8));
        JsonElement root = document.RootElement;
        Assert.Equal("sandbox-art", root.GetProperty("format").GetString());
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal(32, root.GetProperty("width").GetInt32());
        Assert.Equal(32, root.GetProperty("height").GetInt32());
    }

    // 上面の草の平均輝度（コミットされた PNG を読んだ値）は、元の草の色の平均輝度の 0.735 倍。
    // 元の 4 色（GrassLight, GrassMid, GrassMidDark, GrassDark）の輝度の平均を、画素の並びから直接求める。
    [Fact]
    public void CommittedGrassTopPng_MeanLuminanceIsEightyPercentOfOriginal()
    {
        var store = new ArtFileStore(RepoRoot());
        Assert.True(store.TryLoad("grass_top", out ArtCanvas? canvas, out string error), error);

        ArtColor[] original =
        {
            new(0x65, 0x93, 0x38), new(0x4B, 0x86, 0x31), new(0x38, 0x71, 0x29), new(0x29, 0x5C, 0x21),
        };
        ArtColor[] scaled = original.Select(c => new ArtColor(
            (byte)Math.Round(c.R * 0.735, MidpointRounding.AwayFromZero),
            (byte)Math.Round(c.G * 0.735, MidpointRounding.AwayFromZero),
            (byte)Math.Round(c.B * 0.735, MidpointRounding.AwayFromZero))).ToArray();

        double actual = 0;
        double expected = 0;
        for (int y = 0; y < canvas!.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                ArtColor c = canvas.CompositePixel(x, y);
                int index = Array.IndexOf(scaled, c);
                Assert.True(index >= 0, $"({x},{y}) {c}");
                actual += 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                ArtColor o = original[index];
                expected += 0.735 * (0.299 * o.R + 0.587 * o.G + 0.114 * o.B);
            }
        }

        int count = canvas.Size * canvas.Size;
        Assert.InRange(actual / count, expected / count - 1.0, expected / count + 1.0);
    }

    [Fact]
    public void ArtGen_WritesIdenticalFilesToTempRoot()
    {
        string temp = Path.Combine(Path.GetTempPath(), "artgen-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.Equal(0, ArtGen.Program.Run(temp));

            foreach (string name in BaseBlockArt.Names)
            {
                string tempTextures = Path.Combine(temp, "mods", "base", "textures");
                Assert.Equal(
                    File.ReadAllBytes(Path.Combine(TexturesRoot(), name + ".png")),
                    File.ReadAllBytes(Path.Combine(tempTextures, name + ".png")));
                Assert.Equal(
                    File.ReadAllBytes(Path.Combine(TexturesRoot(), name + ".art.json")),
                    File.ReadAllBytes(Path.Combine(tempTextures, name + ".art.json")));
            }
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
        }
    }

    public static IEnumerable<object[]> Names()
    {
        foreach (string name in BaseBlockArt.Names) yield return new object[] { name };
    }
}
