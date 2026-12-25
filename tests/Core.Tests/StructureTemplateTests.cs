using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureTemplateTests
{
    private static bool TryMake(StructureSize size, IEnumerable<StructureCell> cells, out string error,
        string? name = null, IEnumerable<string>? replaceable = null)
    {
        var ok = StructureTemplate.TryCreate(name, size, cells, replaceable, out _, out error);
        return ok;
    }

    [Fact]
    public void Limits_MatchSpec()
    {
        Assert.Equal(32, StructureLimits.MaxX);
        Assert.Equal(16, StructureLimits.MaxY);
        Assert.Equal(32, StructureLimits.MaxZ);
        Assert.Equal(4096, StructureLimits.MaxCells);
    }

    [Fact]
    public void TryCreate_SortsCellsByYThenZThenX()
    {
        var cells = new[]
        {
            new StructureCell(0, 0, 1, "base:stone", null),
            new StructureCell(1, 1, 0, "base:stone", null),
            new StructureCell(2, 0, 0, "base:stone", null),
        };

        Assert.True(StructureTemplate.TryCreate(null, new StructureSize(3, 2, 3), cells, null,
            out var template, out _));

        Assert.NotNull(template);
        Assert.Equal(new[] { 2, 0, 1 }, template!.Cells.Select(c => c.X).ToArray());
        Assert.Equal(new[] { 0, 0, 1 }, template.Cells.Select(c => c.Y).ToArray());
        Assert.Equal(new[] { 0, 1, 0 }, template.Cells.Select(c => c.Z).ToArray());
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 0)]
    public void TryCreate_RejectsNonPositiveSize(int x, int y, int z)
    {
        var cells = new[] { new StructureCell(0, 0, 0, "base:stone", null) };
        Assert.False(StructureTemplate.TryCreate(null, new StructureSize(x, y, z), cells, null,
            out var template, out var error));
        Assert.Null(template);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData(33, 1, 1)]
    [InlineData(1, 17, 1)]
    [InlineData(1, 1, 33)]
    public void TryCreate_RejectsOversizeBox(int x, int y, int z)
    {
        var cells = new[] { new StructureCell(0, 0, 0, "base:stone", null) };
        Assert.False(StructureTemplate.TryCreate(null, new StructureSize(x, y, z), cells, null,
            out var template, out _));
        Assert.Null(template);
    }

    [Fact]
    public void TryCreate_RejectsMoreThan4096Cells()
    {
        var cells = new List<StructureCell>();
        for (var i = 0; i < 4097; i++)
            cells.Add(new StructureCell(i % 32, i / 1024, i / 32 % 32, "base:stone", null));

        var ok = StructureTemplate.TryCreate(null, new StructureSize(32, 16, 32), cells, null,
            out var template, out var error);

        Assert.False(ok);
        Assert.Null(template);
        Assert.Contains("4096", error);
    }

    [Fact]
    public void TryCreate_RejectsCellOutsideBox()
    {
        var cells = new[] { new StructureCell(3, 0, 0, "base:stone", null) };
        Assert.False(TryMake(new StructureSize(3, 2, 3), cells, out _));
    }

    [Fact]
    public void TryCreate_RejectsDuplicateCoordinate()
    {
        var cells = new[]
        {
            new StructureCell(0, 0, 0, "base:stone", null),
            new StructureCell(0, 0, 0, "base:stone", null),
        };
        Assert.False(TryMake(new StructureSize(3, 2, 3), cells, out _));
    }

    [Fact]
    public void TryCreate_RejectsAirBlock()
    {
        var cells = new[] { new StructureCell(0, 0, 0, "base:air", null) };
        Assert.False(TryMake(new StructureSize(3, 2, 3), cells, out _));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public void TryCreate_RejectsFacingOutsideZeroToThree(int facing)
    {
        var cells = new[] { new StructureCell(0, 0, 0, "base:stairs", (Facing)facing) };
        Assert.False(TryMake(new StructureSize(3, 2, 3), cells, out _));
    }

    [Fact]
    public void TryCreate_RejectsZeroCells()
    {
        Assert.False(TryMake(new StructureSize(3, 2, 3), Array.Empty<StructureCell>(), out _));
    }

    [Fact]
    public void TryCreate_AcceptsMaximumBox()
    {
        var cells = new[] { new StructureCell(0, 0, 0, "base:stone", null) };
        Assert.True(TryMake(new StructureSize(32, 16, 32), cells, out _));
    }

    [Fact]
    public void TryCreate_KeepsNameAndReplaceable()
    {
        var cells = new[] { new StructureCell(0, 0, 0, "base:stone", null) };

        Assert.True(StructureTemplate.TryCreate("hut", new StructureSize(3, 2, 3), cells,
            new[] { "base:grass" }, out var template, out _));

        Assert.NotNull(template);
        Assert.Equal("hut", template!.Name);
        Assert.Contains("base:grass", template.Replaceable);
    }
}
