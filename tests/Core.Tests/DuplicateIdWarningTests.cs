using SandBox.Core;
using Xunit;

namespace Core.Tests;

// ID が重複したとき、警告が「残した方の定義のファイル」を名指しすることを固定する（#447）。
public class DuplicateIdWarningTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "dupid_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private string Write(string mod, string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, mod, kind);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, json);
        return path;
    }

    private LoadReport Load()
    {
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(_tmp);
        return report;
    }

    // 警告は後のファイル（捨てられた方）のパスで始まり、先のファイル（残した方）のパスを含むはず。
    // どちらが先に読まれるかはファイル列挙の順に依存するので、両方向を許して、残した方のパスが書かれていることを確かめる。
    private static void AssertNamesKeptFile(string warning, string pathA, string pathB)
    {
        var kept = warning.StartsWith(pathA, StringComparison.Ordinal) ? pathB : pathA;
        Assert.Contains(kept, warning);
    }

    [Fact]
    public void DuplicateItemId_WarningNamesKeptFile()
    {
        var a = Write("z", "items", "a.json", "{\"id\":\"z:log\"}");
        var b = Write("z", "items", "b.json", "{\"id\":\"z:log\"}");
        var report = Load();
        var warning = Assert.Single(report.Warnings, w => w.Contains("アイテム ID が重複しています"));
        AssertNamesKeptFile(warning, a, b);
    }

    [Fact]
    public void DuplicateBlockId_WarningNamesKeptFile()
    {
        var a = Write("z", "blocks", "a.json", "{\"id\":\"z:stone\",\"color\":[10,20,30]}");
        var b = Write("z", "blocks", "b.json", "{\"id\":\"z:stone\",\"color\":[40,50,60]}");
        var report = Load();
        var warning = Assert.Single(report.Warnings, w => w.Contains("ブロック ID が重複しています"));
        AssertNamesKeptFile(warning, a, b);
    }
}
