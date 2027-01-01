using SandBox.Core;

namespace Core.Tests;

// #264: 構造物ファイルを読めなかった（一時的なロックなど）ときは、健全なファイルを退避せず、
// 読み飛ばしたことと「ファイルは残します」を警告に入れる。
public class StructureStoreReadFailureKeepsFileTests : IDisposable
{
    private readonly string _dir = StructureTestKit.NewTempDir();

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        return reg;
    }

    [Fact]
    public void LockedHealthyFile_WarningNamesFileAndSaysItIsKept()
    {
        var store = new StructureStore(_dir);
        store.Save("hut", StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null)));
        var path = Path.Combine(_dir, "hut.json");
        var report = new LoadReport();

        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Empty(store.LoadAll(MakeRegistry(), report, new DateTime(2026, 12, 12, 10, 20, 30)));
        }

        var warning = Assert.Single(report.Warnings);
        Assert.Contains("hut.json", warning);
        Assert.Contains("ファイルは残します", warning);
        Assert.False(File.Exists(path + ".corrupt-20261212102030"));
    }
}
