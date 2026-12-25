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

    // 上面の草の 4 色は、元の草の色を RGB で 0.80 倍し、HSL の L をさらに 0.90 倍したもの（色相・彩度は保つ）。
    // 元の 4 色（GrassLight, GrassMid, GrassMidDark, GrassDark）の順に、その結果を固定値で置く。
    private static readonly ArtColor[] PinnedGrassTop =
    {
        new(0x44, 0x63, 0x26), new(0x32, 0x5A, 0x21), new(0x26, 0x4C, 0x1B), new(0x1B, 0x3E, 0x16),
    };

    // コミットされた上面の草の PNG は、固定の 4 色だけでできている（生成器と同じ色）。
    [Fact]
    public void CommittedGrassTopPng_UsesOnlyPinnedTopColors()
    {
        var store = new ArtFileStore(RepoRoot());
        Assert.True(store.TryLoad("grass_top", out ArtCanvas? canvas, out string error), error);

        for (int y = 0; y < canvas!.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                ArtColor c = canvas.CompositePixel(x, y);
                Assert.Contains(c, PinnedGrassTop);
            }
        }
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
