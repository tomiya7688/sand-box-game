using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// shape 直下と when オブジェクトで重複キーがあれば拒否する（後勝ちで片方を黙って捨てないため）。
public class ShapeDuplicateKeyTests
{
    [Theory]
    [InlineData("{\"group\":\"g\",\"group\":\"h\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}")]
    [InlineData("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"center\":{\"min\":[0,0,0],\"max\":[0.5,1,1]}}")]
    [InlineData("{\"group\":\"g\",\"facing\":true,\"facing\":false,\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}")]
    public void DuplicateKey_InShapeTopLevel_IsRejected(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var shape = ShapeJson.Parse(doc.RootElement, out var error);
        Assert.Null(shape);
        Assert.Contains("重複", error);
    }

    [Theory]
    [InlineData("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[{\"when\":{\"neighbor_group\":\"g\",\"neighbor_group\":\"g\",\"dir\":\"north\"},\"min\":[0,0,0],\"max\":[1,1,1]}]}")]
    [InlineData("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[{\"when\":{\"neighbor_group\":\"g\",\"dir\":\"north\",\"dir\":\"south\"},\"min\":[0,0,0],\"max\":[1,1,1]}]}")]
    [InlineData("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[{\"when\":{\"neighbor_group\":\"g\",\"dir\":\"north\",\"facing\":\"east\",\"facing\":\"west\"},\"min\":[0,0,0],\"max\":[1,1,1]}]}")]
    public void DuplicateKey_InWhen_IsRejected(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var shape = ShapeJson.Parse(doc.RootElement, out var error);
        Assert.Null(shape);
        Assert.Contains("重複", error);
    }
}
