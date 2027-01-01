using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureStoreTests : IDisposable
{
    private readonly List<string> _dirs = new();

    public void Dispose()
    {
        foreach (var d in _dirs)
        {
            try { if (Directory.Exists(d)) Directory.Delete(d, recursive: true); } catch (IOException) { }
        }
    }

    private string NewDir()
    {
        var d = StructureTestKit.NewTempDir();
        _dirs.Add(d);
        return d;
    }

    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        return reg;
    }

    private static StructureTemplate Hut() => StructureTestKit.Box(3, 2, 3,
        new StructureCell(0, 0, 0, "base:stone", null),
        new StructureCell(1, 1, 0, "base:stone", null));

    [Fact]
    public void Save_WritesJsonFileUnderName()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        var t = Hut();

        var path = store.Save("hut", t);

        Assert.Equal(Path.Combine(dir, "hut.json"), path);
        Assert.Equal(StructureTemplateJson.Serialize(t), File.ReadAllText(path));
    }

    [Fact]
    public void Save_CreatesDirectoryIfMissing()
    {
        var dir = Path.Combine(NewDir(), "a", "b");
        var store = new StructureStore(dir);

        store.Save("hut", Hut());

        Assert.True(File.Exists(Path.Combine(dir, "hut.json")));
    }

    [Fact]
    public void Save_OverwritesExistingFile()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("hut", Hut());
        var second = StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null));

        store.Save("hut", second);

        Assert.Equal(StructureTemplateJson.Serialize(second), File.ReadAllText(Path.Combine(dir, "hut.json")));
    }

    [Fact]
    public void Save_LeavesNoTmpFile()
    {
        var dir = NewDir();
        new StructureStore(dir).Save("hut", Hut());

        Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
    }

    [Fact]
    public void Save_FailureKeepsExistingFile()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("hut", Hut());
        var path = Path.Combine(dir, "hut.json");
        var before = File.ReadAllText(path);
        // 一時ファイルの位置にフォルダを作って、書き込みを失敗させる
        Directory.CreateDirectory(path + ".tmp");

        Assert.ThrowsAny<Exception>(() =>
        {
            store.Save("hut", StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null)));
        });

        Assert.Equal(before, File.ReadAllText(path));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("A")]
    [InlineData("")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")] // 33 文字
    public void Save_RejectsInvalidName(string name)
    {
        var dir = NewDir();
        var store = new StructureStore(dir);

        Assert.Throws<ArgumentException>(() => { store.Save(name, Hut()); });

        Assert.Empty(Directory.GetFiles(dir));
    }

    [Fact]
    public void LoadAll_ReadsSavedTemplatesSortedByName()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("b", Hut());
        store.Save("a", Hut());

        var list = store.LoadAll(MakeRegistry(), new LoadReport());

        Assert.Equal(new[] { "user:a", "user:b" }, list.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void LoadAll_MissingDirectory_ReturnsEmpty()
    {
        var report = new LoadReport();
        var store = new StructureStore(Path.Combine(NewDir(), "none"));

        var list = store.LoadAll(MakeRegistry(), report);

        Assert.Empty(list);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void LoadAll_CorruptFile_MovedToCorruptAndSkipped()
    {
        var dir = NewDir();
        File.WriteAllText(Path.Combine(dir, "hut.json"), "not json");
        var report = new LoadReport();

        var list = new StructureStore(dir).LoadAll(MakeRegistry(), report, new DateTime(2026, 12, 12, 10, 20, 30));

        Assert.Empty(list);
        Assert.False(File.Exists(Path.Combine(dir, "hut.json")));
        Assert.True(File.Exists(Path.Combine(dir, "hut.json.corrupt-20261212102030")));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void LoadAll_CorruptFile_NotReportedOnSecondLoad()
    {
        var dir = NewDir();
        File.WriteAllText(Path.Combine(dir, "hut.json"), "not json");
        var store = new StructureStore(dir);
        var registry = MakeRegistry();
        store.LoadAll(registry, new LoadReport());
        var report = new LoadReport();

        store.LoadAll(registry, report);

        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void LoadAll_TransientReadIOException_KeepsHealthyFileInPlace()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("hut", Hut());
        var path = Path.Combine(dir, "hut.json");
        var registry = MakeRegistry();
        var report = new LoadReport();

        // 読み取りを一時的に塞ぐ（別プロセスが書き込み中のような状態）
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var first = store.LoadAll(registry, report, new DateTime(2026, 12, 12, 10, 20, 30));
            Assert.Empty(first);
        }

        // 健全なファイルは退避されず、その場に残る。警告は 1 件だけ
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".corrupt-20261212102030"));
        Assert.Single(report.Warnings);

        // 塞ぎが解けた後の再読込で、健全なまま読める
        var second = store.LoadAll(registry, new LoadReport());
        Assert.Equal(new[] { "user:hut" }, second.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void LoadAll_UnknownBlock_FileKeptAndSkippedWithWarning()
    {
        var dir = NewDir();
        var path = Path.Combine(dir, "hut.json");
        File.WriteAllText(path, StructureTemplateJson.Serialize(Hut()).Replace("base:stone", "base:nope"));
        var report = new LoadReport();

        var list = new StructureStore(dir).LoadAll(MakeRegistry(), report);

        Assert.Empty(list);
        Assert.True(File.Exists(path));
        Assert.Contains(report.Warnings, w => w.Contains("base:nope"));
    }

    [Fact]
    public void LoadAll_IgnoresTmpAndCorruptFiles()
    {
        var dir = NewDir();
        File.WriteAllText(Path.Combine(dir, "x.json.tmp"), "not json");
        File.WriteAllText(Path.Combine(dir, "x.json.corrupt-20261212000000"), "not json");
        var report = new LoadReport();

        var list = new StructureStore(dir).LoadAll(MakeRegistry(), report);

        Assert.Empty(list);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void LoadAll_InvalidFileName_SkippedWithWarningAndKept()
    {
        var dir = NewDir();
        var path = Path.Combine(dir, "Bad Name.json");
        File.WriteAllText(path, StructureTemplateJson.Serialize(Hut()));
        var report = new LoadReport();

        var list = new StructureStore(dir).LoadAll(MakeRegistry(), report);

        Assert.Empty(list);
        Assert.True(File.Exists(path));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void LoadAll_EntryIdIsUserPrefixedStem()
    {
        var dir = NewDir();
        new StructureStore(dir).Save("hut", Hut());

        var entry = Assert.Single(new StructureStore(dir).LoadAll(MakeRegistry(), new LoadReport()));

        Assert.Equal("user:hut", entry.Id);
        Assert.False(entry.IsReadOnly);
    }

    [Fact]
    public void LoadAll_ForwardsParseWarnings()
    {
        var dir = NewDir();
        // 石（向きを持たないブロック）に向きを書く。正規化で捨てられて警告になる。
        File.WriteAllText(Path.Combine(dir, "hut.json"),
            """{"format":1,"size":[1,1,1],"palette":["base:stone"],"cells":[{"p":[0,0,0],"b":0,"f":"south"}]}""");
        var report = new LoadReport();

        var list = new StructureStore(dir).LoadAll(MakeRegistry(), report);

        Assert.Single(list);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void LoadAll_UpperCaseJsonExtension_IsLoaded()
    {
        var dir = NewDir();
        File.WriteAllText(Path.Combine(dir, "hut.JSON"), StructureTemplateJson.Serialize(Hut()));

        var list = new StructureStore(dir).LoadAll(MakeRegistry(), new LoadReport());

        Assert.Equal("user:hut", Assert.Single(list).Id);
    }
}
