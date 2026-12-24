using SandBox.Core.Art;
using Xunit;
using Xunit.Abstractions;

namespace Core.Tests;

/// <summary>
/// 草の上面のセル（mods/base/textures/grass_top、32x32）の四辺の端の画素の A 値を確かめる。
/// 端の画素が透明（A が 255 未満）だと、遠くの縮小でアトラスの隣のセルと混ざる（Issue #28 候補 3）。
/// </summary>
public class GrassTopCellEdgesTests
{
    private readonly ITestOutputHelper _output;

    public GrassTopCellEdgesTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void GrassTop_CellEdgesAreOpaque()
    {
        var store = new ArtFileStore(RepoRoot());
        Assert.True(store.TryLoad("grass_top", out ArtCanvas? canvas, out string error), error);
        Assert.NotNull(canvas);

        int size = canvas!.Size;
        var edgeAlphas = new List<int>();
        for (int i = 0; i < size; i++)
        {
            edgeAlphas.Add(canvas.CompositePixel(i, 0).A);          // 上の辺
            edgeAlphas.Add(canvas.CompositePixel(i, size - 1).A);   // 下の辺
            edgeAlphas.Add(canvas.CompositePixel(0, i).A);          // 左の辺
            edgeAlphas.Add(canvas.CompositePixel(size - 1, i).A);   // 右の辺
        }

        _output.WriteLine($"grass_top size={size} edge pixel count={edgeAlphas.Count}");
        _output.WriteLine($"edge A min={edgeAlphas.Min()} max={edgeAlphas.Max()}");
        _output.WriteLine($"edge pixels with A<255: {edgeAlphas.Count(a => a < 255)}");

        Assert.All(edgeAlphas, a => Assert.Equal(255, a));
    }
}
