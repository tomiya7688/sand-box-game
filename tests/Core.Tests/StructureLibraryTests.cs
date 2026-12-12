using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureLibraryTests
{
    private static StructureEntry Entry(string id, bool ro = false)
    {
        StructureTemplate.TryCreate(null, new StructureSize(1, 1, 1),
            new[] { new StructureCell(0, 0, 0, "base:stone", null) }, null, out var t, out _);
        return new StructureEntry(id, id, t!, ro);
    }

    [Fact]
    public void Entries_OrdersPlayerByNameThenModsByModThenName()
    {
        var lib = new StructureLibrary();
        lib.AddMod(Entry("zmod:x", true));
        lib.SetPlayer(new[] { Entry("user:b"), Entry("user:a") });
        lib.AddMod(Entry("amod:y", true));
        lib.AddMod(Entry("amod:a", true));

        Assert.Equal(new[] { "user:a", "user:b", "amod:a", "amod:y", "zmod:x" }, lib.Entries.Select(e => e.Id));
        Assert.Equal(lib.Entries.Select(e => e.Id), lib.Entries.Select(e => e.Id));
    }

    [Fact]
    public void AddMod_DuplicateId_ReturnsFalse()
    {
        var lib = new StructureLibrary();
        Assert.True(lib.AddMod(Entry("m:a", true)));
        Assert.False(lib.AddMod(Entry("m:a", true)));
        Assert.Single(lib.Entries);
    }

    [Fact]
    public void TryGet_FindsById()
    {
        var lib = new StructureLibrary();
        lib.AddMod(Entry("m:a", true));
        lib.SetPlayer(new[] { Entry("user:p") });

        Assert.True(lib.TryGet("m:a", out var e));
        Assert.Equal("m:a", e.Id);
        Assert.True(lib.TryGet("user:p", out _));
        Assert.False(lib.TryGet("m:none", out _));
    }

    [Fact]
    public void SetPlayer_ReplacesPreviousPlayerEntries()
    {
        var lib = new StructureLibrary();
        lib.AddMod(Entry("m:a", true));
        lib.SetPlayer(new[] { Entry("user:one") });
        lib.SetPlayer(new[] { Entry("user:two") });

        Assert.Equal(new[] { "user:two", "m:a" }, lib.Entries.Select(e => e.Id));
    }
}
