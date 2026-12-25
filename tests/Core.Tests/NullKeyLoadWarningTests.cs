using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>任意キーの値が null のとき、省略と同じ扱いにしたうえで、読込レポートに警告を 1 件出すこと（Issue #60）。</summary>
public class NullKeyLoadWarningTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "nullkey_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // 一時 mod に 1 ファイルを書いて読み込み、レポートを返す
    private LoadReport LoadTemp(string kind, string json)
    {
        var dir = Path.Combine(_tmp, "x", kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), json);
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report).LoadMods(_tmp);
        return report;
    }

    [Fact]
    public void ShapeFacingNull_ProducesExactlyOneWarning()
    {
        var report = LoadTemp("blocks",
            "{\"id\":\"x:b\",\"opaque\":false,\"color\":[1,2,3],\"shape\":{\"group\":\"g\",\"facing\":null," +
            "\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}}");

        var warning = Assert.Single(report.Warnings);
        Assert.Contains("facing", warning);
    }

    [Fact]
    public void BehaviorTransitionsNull_ProducesExactlyOneWarning()
    {
        var report = LoadTemp("behaviors",
            "{\"id\":\"x:b\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":null}}}");

        var warning = Assert.Single(report.Warnings);
        Assert.Contains("transitions", warning);
    }
}
