using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class GraphicsSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "gss-" + Guid.NewGuid().ToString("N"));
    private string P => Path.Combine(_dir, "graphics.json");

    public GraphicsSettingsStoreTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private string[] Corrupts() => Directory.GetFiles(_dir, "graphics.json.corrupt-*");

    [Theory]
    [InlineData(GraphicsPresetId.Low)]
    [InlineData(GraphicsPresetId.Medium)]
    [InlineData(GraphicsPresetId.High)]
    public void Save_Load_RoundTrip_AllPresets(GraphicsPresetId id)
    {
        GraphicsSettingsStore.Save(P, id);
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.Ok, r.Status);
        Assert.Equal(id, r.Preset);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Save_WritesExpectedJson()
    {
        GraphicsSettingsStore.Save(P, GraphicsPresetId.Medium);
        Assert.Equal("{\"version\":1,\"preset\":\"Medium\"}", File.ReadAllText(P));
    }

    [Fact]
    public void Load_Missing_ReturnsDefault_AndDoesNotCreateFile()
    {
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.Missing, r.Status);
        Assert.Equal(GraphicsPresets.Default, r.Preset);
        Assert.False(File.Exists(P));
    }

    [Fact]
    public void Load_BrokenJson_KeepsContentInCorruptFile_AndReturnsDefault()
    {
        File.WriteAllText(P, "{ not json");
        var r = GraphicsSettingsStore.Load(P, new DateTime(2026, 1, 2, 3, 4, 5));
        Assert.Equal(GraphicsSettingsLoadStatus.Unreadable, r.Status);
        Assert.Equal(GraphicsPresets.Default, r.Preset);
        Assert.False(File.Exists(P));
        Assert.NotNull(r.BackupPath);
        Assert.EndsWith("graphics.json.corrupt-20260102030405", r.BackupPath);
        Assert.Equal("{ not json", File.ReadAllText(r.BackupPath!));
    }

    [Theory]
    [InlineData("[1,2]")]
    [InlineData("null")]
    [InlineData("\"High\"")]
    public void Load_NonObjectRoot_IsUnreadable(string json)
    {
        File.WriteAllText(P, json);
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.Unreadable, r.Status);
        Assert.Equal(GraphicsPresets.Default, r.Preset);
        Assert.Single(Corrupts());
    }

    [Fact]
    public void Load_UnknownPreset_WarnsWithKeyName_AndKeepsFile()
    {
        File.WriteAllText(P, "{\"version\":1,\"preset\":\"Ultra\"}");
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.ValueRejected, r.Status);
        Assert.Equal(GraphicsPresets.Default, r.Preset);
        Assert.Contains(r.Warnings, w => w.Contains("preset") && w.Contains("Ultra"));
        Assert.True(File.Exists(P));
        Assert.Empty(Corrupts());
        Assert.Null(r.BackupPath);
    }

    [Fact]
    public void Load_MissingPreset_IsValueRejected()
    {
        File.WriteAllText(P, "{\"version\":1}");
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.ValueRejected, r.Status);
        Assert.Contains(r.Warnings, w => w.Contains("preset"));
        Assert.True(File.Exists(P));
    }

    [Fact]
    public void Load_PresetIsNumber_WarnsWithKeyName()
    {
        File.WriteAllText(P, "{\"version\":1,\"preset\":2}");
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.ValueRejected, r.Status);
        Assert.Equal(GraphicsPresets.Default, r.Preset);
        Assert.Contains(r.Warnings, w => w.Contains("preset") && w.Contains("2"));
        Assert.True(File.Exists(P));
    }

    [Fact]
    public void Load_PresetIsCaseInsensitive()
    {
        File.WriteAllText(P, "{\"version\":1,\"preset\":\"hIgH\"}");
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.Ok, r.Status);
        Assert.Equal(GraphicsPresetId.High, r.Preset);
    }

    [Theory]
    [InlineData("{\"version\":2,\"preset\":\"Low\"}")]
    [InlineData("{\"version\":\"1\",\"preset\":\"Low\"}")]
    [InlineData("{\"version\":1.5,\"preset\":\"Low\"}")]
    [InlineData("{\"preset\":\"Low\"}")]
    public void Load_BadVersion_WarnsWithKeyName_ButUsesPreset(string json)
    {
        File.WriteAllText(P, json);
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsPresetId.Low, r.Preset);
        Assert.Contains(r.Warnings, w => w.Contains("version"));
        Assert.True(File.Exists(P));
    }

    [Fact]
    public void Load_UnknownKeysIgnored()
    {
        File.WriteAllText(P, "{\"version\":1,\"preset\":\"Low\",\"future\":{\"a\":1}}");
        var r = GraphicsSettingsStore.Load(P);
        Assert.Equal(GraphicsSettingsLoadStatus.Ok, r.Status);
        Assert.Equal(GraphicsPresetId.Low, r.Preset);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Save_ExistingValidFile_IsNotOverwritten()
    {
        const string hand = "{\"version\":1,\"preset\":\"High\",\"note\":\"mine\"}";
        File.WriteAllText(P, hand);
        GraphicsSettingsStore.Save(P, GraphicsPresetId.Low);
        Assert.Equal(hand, File.ReadAllText(P));
    }

    [Fact]
    public void Save_ExistingRejectedValueFile_IsNotOverwritten()
    {
        const string hand = "{\"version\":1,\"preset\":\"Ultra\"}";
        File.WriteAllText(P, hand);
        GraphicsSettingsStore.Save(P, GraphicsPresetId.Low);
        Assert.Equal(hand, File.ReadAllText(P));
    }

    [Fact]
    public void Save_DoesNotLeaveTmpFile()
    {
        GraphicsSettingsStore.Save(P, GraphicsPresetId.High);
        Assert.False(File.Exists(P + ".tmp"));
        Assert.True(File.Exists(P));
    }
}
