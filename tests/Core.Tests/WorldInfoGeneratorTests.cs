using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>world.json の "Generator"（任意項目）: 未知の名前は警告して flat で起動し、world.json の値は書き換えない。</summary>
public class WorldInfoGeneratorTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void NumericGenerator_SavedAgain_StaysNumber()
    {
        // 文字列でない値は名前 "123" として扱うが、保存時は元の数値のまま書く（文字列に変えない）
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"Generator\":123}");
            var loaded = WorldInfoStore.Load(path);
            backup = loaded.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            WorldInfoStore.Save(path, loaded.Info!);
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var generator = doc.RootElement.GetProperty("Generator");
            Assert.Equal(JsonValueKind.Number, generator.ValueKind);
            Assert.Equal("123", generator.GetRawText());
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void UnknownGeneratorName_WarnsOnce_AndDoesNotRewriteFile()
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            var json = "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"Generator\":\"mystery\"}";
            File.WriteAllText(path, json);
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.Single(r.Warnings);
            Assert.Equal(json, File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void UnknownGeneratorName_ResolvesToFlat()
    {
        Assert.Equal(WorldGeneratorNames.Flat, WorldGeneratorNames.Resolve("mystery"));
        Assert.Equal(WorldGeneratorNames.Flat, WorldGeneratorNames.Resolve(null));
    }

    [Fact]
    public void Save_KeepsGeneratorValueAsRead()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"Generator\":\"mystery\"}");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal("mystery", loaded.Info!.Generator);
            WorldInfoStore.Save(path, new WorldInfo(42, 0, 0, 0, 5, loaded.Info.Generator));
            Assert.Contains("\"Generator\":\"mystery\"", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("123")]
    [InlineData("{\"a\":1}")]
    public void NonStringGenerator_IsTreatedAsUnknown_NotCorrupt(string generator)
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            var json = "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":7,\"Generator\":" + generator + "}";
            File.WriteAllText(path, json);
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.Single(r.Warnings);
            Assert.Equal(42, r.Info!.Seed);
            Assert.Equal(7, r.Info.TickCount);
            Assert.Equal(WorldGeneratorNames.Flat, WorldGeneratorNames.Resolve(r.Info.Generator));
            Assert.Equal(json, File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }
}
