using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 形の箱（center・arms）で min・max が重複したら拒否する（後勝ちで片方を黙って捨てないため）。
public class ShapeBoxDuplicateKeyTests
{
    [Theory]
    [InlineData("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"min\":[0.5,0,0],\"max\":[1,1,1]}}")]
    [InlineData("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1],\"max\":[0.5,1,1]}}")]
    [InlineData("{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[{\"min\":[0,0,0],\"min\":[0.25,0,0],\"max\":[1,1,1]}]}")]
    public void DuplicateMinOrMax_InShapeBox_IsRejected(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var shape = ShapeJson.Parse(doc.RootElement, out var error);
        Assert.Null(shape);
        Assert.Contains("重複", error);
    }
}
