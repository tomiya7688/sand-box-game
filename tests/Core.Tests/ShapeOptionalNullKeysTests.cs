using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>形（shape）の任意キーに null を書いたとき、キーを省略した場合と同じ結果になること（Issue #60）。</summary>
public class ShapeOptionalNullKeysTests
{
    private const string Center = "\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}";
    private const string Arm = "\"min\":[0,0,0],\"max\":[0.5,1,0.5]";

    private static string Block(string shape) =>
        "{\"id\":\"t:x\",\"opaque\":false,\"color\":[1,2,3],\"shape\":{" + shape + "}}";

    private static string Project(BlockShape? s) =>
        s is null ? "null"
        : s.Group + "|" + s.HasFacing + "|" + s.Center + "|"
          + string.Join(";", s.Arms.Select(a => a.When + "/" + a.Part));

    private static void AssertNullIsSameAsOmitted(string nullShape, string omittedShape)
    {
        var omitted = BlockJson.Parse(Block(omittedShape), out var omittedError);
        var withNull = BlockJson.Parse(Block(nullShape), out var nullError);

        Assert.Equal("", omittedError);
        Assert.Equal("", nullError);
        Assert.NotNull(omitted);
        Assert.NotNull(withNull);
        Assert.Equal(Project(omitted!.Shape), Project(withNull!.Shape));
    }

    [Fact]
    public void Facing_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(
            "\"group\":\"g\",\"facing\":null," + Center,
            "\"group\":\"g\"," + Center);

    [Fact]
    public void Arms_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(
            "\"group\":\"g\"," + Center + ",\"arms\":null",
            "\"group\":\"g\"," + Center);

    [Fact]
    public void ArmWhen_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(
            "\"group\":\"g\"," + Center + ",\"arms\":[{\"when\":null," + Arm + "}]",
            "\"group\":\"g\"," + Center + ",\"arms\":[{" + Arm + "}]");

    [Fact]
    public void WhenFacing_Null_IsSameAsOmitted()
        => AssertNullIsSameAsOmitted(
            "\"group\":\"g\"," + Center + ",\"arms\":[{\"when\":{\"neighbor_group\":\"g\",\"dir\":\"north\",\"facing\":null}," + Arm + "}]",
            "\"group\":\"g\"," + Center + ",\"arms\":[{\"when\":{\"neighbor_group\":\"g\",\"dir\":\"north\"}," + Arm + "}]");
}
