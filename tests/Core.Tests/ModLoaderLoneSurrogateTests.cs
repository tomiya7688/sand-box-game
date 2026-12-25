using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #139: JSON 文字列の孤立サロゲート（"\ud800"）で、起動時に未処理例外が出て落ちないこと。
// 壊れたファイルは 1 件の警告で読み飛ばし、同じ mod の他のファイルは読み込み続ける。
public class ModLoaderLoneSurrogateTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "loneSurr_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    [Fact]
    public void LoneSurrogateInBlockShapeGroup_DoesNotThrow_AndWarnsOnceNamingFile()
    {
        var dir = Path.Combine(_tmp, "m", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "bad.json"),
            "{\"id\":\"m:x\",\"color\":[1,2,3],\"shape\":{\"group\":\"\\ud800\"}}");

        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report,
            new BehaviorRegistry(), new AnimationRegistry());

        var ex = Record.Exception(() => loader.LoadMods(_tmp));

        Assert.Null(ex);
        var w = Assert.Single(report.Warnings);
        Assert.Contains("bad.json", w);
    }
}
