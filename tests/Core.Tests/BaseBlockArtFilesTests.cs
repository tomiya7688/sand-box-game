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
