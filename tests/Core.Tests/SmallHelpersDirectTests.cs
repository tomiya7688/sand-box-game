using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #216: テストの無かった public static（内部）メソッドを直接検査する。
public class SmallHelpersDirectTests
{
    // ---- JsonPath.Prop ----

    [Fact]
    public void JsonPath_Prop_EmptyParent_ReturnsNameOnly()
    {
        Assert.Equal("push", JsonPath.Prop("", "push"));
    }

    [Fact]
    public void JsonPath_Prop_NestedParent_JoinsWithDot()
    {
        Assert.Equal("states.s.on_enter[0].push", JsonPath.Prop("states.s.on_enter[0]", "push"));
    }

    // ---- JsonKeys.TryFindUnknown ----

    private static JsonElement Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void JsonKeys_TryFindUnknown_AllAllowed_ReturnsFalse()
    {
        var obj = Parse("{\"a\":1,\"b\":2}");

        Assert.False(JsonKeys.TryFindUnknown(obj, new[] { "a", "b", "c" }, out var unknown));
        Assert.Equal("", unknown);
    }

    [Fact]
    public void JsonKeys_TryFindUnknown_TypoKey_ReturnsItsName()
    {
        var obj = Parse("{\"a\":1,\"colour\":2}");

        Assert.True(JsonKeys.TryFindUnknown(obj, new[] { "a", "color" }, out var unknown));
        Assert.Equal("colour", unknown);
    }

    [Fact]
    public void JsonKeys_TryFindUnknown_EmptyObject_ReturnsFalse()
    {
        Assert.False(JsonKeys.TryFindUnknown(Parse("{}"), Array.Empty<string>(), out _));
    }

    // ---- JsonKeys.TryFindDuplicate ----

    [Fact]
    public void JsonKeys_TryFindDuplicate_NoDuplicates_ReturnsFalse()
    {
        Assert.False(JsonKeys.TryFindDuplicate(Parse("{\"a\":1,\"b\":2}"), out var dup));
        Assert.Equal("", dup);
    }

    [Fact]
    public void JsonKeys_TryFindDuplicate_RepeatedKey_ReturnsThatKey()
    {
        // System.Text.Json は後勝ちで読むため、重複は読み込み前にここで見つける必要がある。
        Assert.True(JsonKeys.TryFindDuplicate(Parse("{\"a\":1,\"color\":2,\"color\":3}"), out var dup));
        Assert.Equal("color", dup);
    }

    // ---- CorruptFileBackup.TryMove ----

    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbcorrupt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void CorruptFileBackup_TryMove_MovesFileToTimestampedName()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "chunk.sbch");
            File.WriteAllText(path, "broken");
            var now = new DateTime(2026, 12, 31, 23, 59, 58, DateTimeKind.Utc);

            var target = CorruptFileBackup.TryMove(path, now);

            Assert.Equal(path + ".corrupt-20261231235958", target);
            Assert.False(File.Exists(path));
            Assert.Equal("broken", File.ReadAllText(target!));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void CorruptFileBackup_TryMove_SameSecondAgain_AddsSuffix()
    {
        var dir = NewTempDir();
        try
        {
            var now = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            var path = Path.Combine(dir, "a.sbch");
            File.WriteAllText(path, "first");
            var first = CorruptFileBackup.TryMove(path, now);
            File.WriteAllText(path, "second");

            var second = CorruptFileBackup.TryMove(path, now);

            Assert.Equal(path + ".corrupt-20260102030405", first);
            Assert.Equal(path + ".corrupt-20260102030405-1", second);
            Assert.Equal("first", File.ReadAllText(first!));
            Assert.Equal("second", File.ReadAllText(second!));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void CorruptFileBackup_TryMove_MissingSource_ReturnsNull()
    {
        var dir = NewTempDir();
        try
        {
            var path = Path.Combine(dir, "none.sbch");

            Assert.Null(CorruptFileBackup.TryMove(path, DateTime.UtcNow));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
