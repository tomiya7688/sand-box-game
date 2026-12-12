using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureNormalizerTests
{
    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:stairs", true, new Color32(128, 96, 64), null,
            new BlockShape("stairs", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>())));
        return reg;
    }

    [Fact]
    public void NormalizeCell_DropsFacingOfBlockWithoutFacingShape()
    {
        var reg = MakeRegistry();
        var cell = new StructureCell(0, 0, 0, "base:stone", Facing.East);

        var result = StructureNormalizer.NormalizeCell(cell, reg, out var warning);

        Assert.NotNull(result);
        Assert.Null(result!.Value.Facing);
        Assert.NotNull(warning);
    }

    [Fact]
    public void NormalizeCell_DefaultsFacingToNorthForFacingShape()
    {
        var reg = MakeRegistry();
        var cell = new StructureCell(0, 0, 0, "base:stairs", null);

        var result = StructureNormalizer.NormalizeCell(cell, reg, out _);

        Assert.NotNull(result);
        Assert.Equal(Facing.North, result!.Value.Facing);
    }

    [Fact]
    public void NormalizeCell_KeepsGivenFacingForFacingShape()
    {
        var reg = MakeRegistry();
        var cell = new StructureCell(0, 0, 0, "base:stairs", Facing.South);

        var result = StructureNormalizer.NormalizeCell(cell, reg, out var warning);

        Assert.NotNull(result);
        Assert.Equal(Facing.South, result!.Value.Facing);
        Assert.Null(warning);
    }

    [Fact]
    public void NormalizeCell_ReportsUnknownBlockName()
    {
        var reg = MakeRegistry();
        var cell = new StructureCell(0, 0, 0, "base:missing", null);

        var result = StructureNormalizer.NormalizeCell(cell, reg, out var warning);

        Assert.Null(result);
        Assert.NotNull(warning);
        Assert.Contains("base:missing", warning);
    }
}
