using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

/// <summary>mod の一時フォルダを作り、読み込みの結果を調べる基底（Issue 単位のテストが共有する）。</summary>
public abstract class ModWorkerTempMod : IDisposable
{
    protected readonly string _tmp = Path.Combine(Path.GetTempPath(), "modwk3_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    protected void Write(string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, "m", kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    protected (ModLoader loader, LoadReport report, BlockRegistry blocks, BehaviorRegistry behaviors, AnimationRegistry anims) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var anims = new AnimationRegistry();
        var loader = new ModLoader(blocks, items, report, behaviors, anims);
        loader.LoadMods(_tmp);
        return (loader, report, blocks, behaviors, anims);
    }

    protected const string OkBlock = "{ \"id\": \"m:b\", \"color\": [1,2,3] }";
}
