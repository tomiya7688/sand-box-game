using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureLibraryPlayerTests : IDisposable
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

    private static StructureLibrary LibraryWithModHut()
    {
        var lib = new StructureLibrary();
        Assert.True(lib.AddMod(new StructureEntry("base:hut", "hut", Hut(), IsReadOnly: true)));
        return lib;
    }

    [Fact]
    public void RefreshPlayer_ListsSavedTemplates()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("alpha", Hut());
        store.Save("beta", Hut());
        var lib = LibraryWithModHut();

        lib.RefreshPlayer(store, MakeRegistry(), new LoadReport());

        var ids = lib.Entries.Select(e => e.Id).ToList();
        Assert.Contains("user:alpha", ids);
        Assert.Contains("user:beta", ids);
    }

    [Fact]
    public void RefreshPlayer_SeesNewlySavedFileAfterRefresh()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("alpha", Hut());
        var lib = LibraryWithModHut();
        var registry = MakeRegistry();

        lib.RefreshPlayer(store, registry, new LoadReport());
        var before = lib.Entries.Count;

        store.Save("gamma", Hut());
        lib.RefreshPlayer(store, registry, new LoadReport());

        Assert.Equal(before + 1, lib.Entries.Count);
        Assert.Contains(lib.Entries, e => e.Id == "user:gamma");
    }

    [Fact]
    public void RefreshPlayer_MissingDirectory_LeavesOnlyModEntries()
    {
        var store = new StructureStore(Path.Combine(NewDir(), "does-not-exist"));
        var lib = LibraryWithModHut();

        var ex = Record.Exception(() => lib.RefreshPlayer(store, MakeRegistry(), new LoadReport()));

        Assert.Null(ex);
        Assert.Single(lib.Entries);
        Assert.Equal("base:hut", lib.Entries[0].Id);
    }

    [Fact]
    public void RefreshPlayer_KeepsModEntries()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("alpha", Hut());
        var lib = LibraryWithModHut();
        var registry = MakeRegistry();

        lib.RefreshPlayer(store, registry, new LoadReport());
        lib.RefreshPlayer(store, registry, new LoadReport());
        lib.RefreshPlayer(store, registry, new LoadReport());

        var ids = lib.Entries.Select(e => e.Id).ToList();
        Assert.Equal(new[] { "user:alpha", "base:hut" }, ids);
    }

    [Fact]
    public void RefreshPlayer_CorruptFile_WarnsAndAddsNothing()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        File.WriteAllText(Path.Combine(dir, "broken.json"), "{ this is not valid json");
        var lib = LibraryWithModHut();
        var report = new LoadReport();

        lib.RefreshPlayer(store, MakeRegistry(), report);

        Assert.Single(report.Warnings);
        Assert.DoesNotContain(lib.Entries, e => e.Id == "user:broken");
        Assert.Single(lib.Entries);
        Assert.Equal("base:hut", lib.Entries[0].Id);
    }

    [Fact]
    public void ModReadFirst_ThenRefreshPlayer_SameId_ListsOnceAndPlayerWins()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("alpha", Hut());
        var lib = new StructureLibrary();
        Assert.True(lib.AddMod(new StructureEntry("user:alpha", "alpha", Hut(), IsReadOnly: true)));

        lib.RefreshPlayer(store, MakeRegistry(), new LoadReport());

        Assert.Single(lib.Entries, e => e.Id == "user:alpha");
        Assert.True(lib.TryGet("user:alpha", out var entry));
        Assert.False(entry.IsReadOnly);
    }

    [Fact]
    public void PlayerReadFirst_ThenModSameId_TryGetReturnsPlayerAndListsOnce()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("alpha", Hut());
        var lib = new StructureLibrary();
        lib.RefreshPlayer(store, MakeRegistry(), new LoadReport());

        lib.AddMod(new StructureEntry("user:alpha", "alpha", Hut(), IsReadOnly: true));

        Assert.True(lib.TryGet("user:alpha", out var entry));
        Assert.False(entry.IsReadOnly);
        Assert.Single(lib.Entries, e => e.Id == "user:alpha");
    }

    [Fact]
    public void Entries_SameStemFromPlayerAndMod_BothListed()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("hut", Hut());
        var lib = LibraryWithModHut();

        lib.RefreshPlayer(store, MakeRegistry(), new LoadReport());

        var ids = lib.Entries.Select(e => e.Id).ToList();
        Assert.Contains("user:hut", ids);
        Assert.Contains("base:hut", ids);
    }

    [Fact]
    public void RefreshPlayer_SameIdAsMod_WarnsAndPlayerWins()
    {
        var dir = NewDir();
        var store = new StructureStore(dir);
        store.Save("hut", StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null)));
        var lib = new StructureLibrary();
        lib.AddMod(new StructureEntry("user:hut", "mod hut", StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null)), true));
        var report = new LoadReport();

        lib.RefreshPlayer(store, MakeRegistry(), report);

        Assert.Single(report.Warnings);
        Assert.Single(lib.Entries);
        Assert.False(lib.Entries[0].IsReadOnly);
    }
}
