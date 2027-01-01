using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureRotatorTests
{
    private static StructureTemplate Make(StructureSize size, string? name = null,
        IEnumerable<string>? replaceable = null, params StructureCell[] cells)
    {
        var ok = StructureTemplate.TryCreate(name, size, cells, replaceable, out var t, out var error);
        Assert.True(ok, error);
        return t!;
    }

    // 共通の箱: 大きさ (4,2,3)。角のセル (3,1,0) はブロック名で探す。
    private static StructureTemplate Box() => Make(
        new StructureSize(4, 2, 3),
        null,
        null,
        new StructureCell(3, 1, 0, "base:corner", null),
        new StructureCell(0, 0, 0, "base:stone", null),
        new StructureCell(1, 0, 1, "base:stone", null));

    private static StructureCell FindCorner(StructureTemplate t) =>
        t.Cells.Single(c => c.Block == "base:corner");

    [Theory]
    [InlineData(0, 3, 1, 0)]
    [InlineData(1, 2, 1, 3)]
    [InlineData(2, 0, 1, 2)]
    [InlineData(3, 0, 1, 0)]
    public void Rotate_MapsCornerCell(int turns, int x, int y, int z)
    {
        var rotated = StructureRotator.Rotate(Box(), turns);
        var c = FindCorner(rotated);
        Assert.Equal((x, y, z), (c.X, c.Y, c.Z));
    }

    [Theory]
    [InlineData(0, 4, 2, 3)]
    [InlineData(1, 3, 2, 4)]
    [InlineData(2, 4, 2, 3)]
    [InlineData(3, 3, 2, 4)]
    public void Rotate_SwapsSizeForOddTurns(int turns, int sx, int sy, int sz)
    {
        var rotated = StructureRotator.Rotate(Box(), turns);
        Assert.Equal(new StructureSize(sx, sy, sz), rotated.Size);
    }

    [Fact]
    public void Rotate_NorthNeighbourBecomesEast()
    {
        // 検算: 北向きは (0,-1) で、90 度回すと東 (1,0) になる。
        var t = Make(new StructureSize(3, 1, 3), null, null,
            new StructureCell(1, 0, 1, "base:center", null),
            new StructureCell(1, 0, 0, "base:north", null));

        var rotated = StructureRotator.Rotate(t, 1);
        var north = rotated.Cells.Single(c => c.Block == "base:north");
        var center = rotated.Cells.Single(c => c.Block == "base:center");

        Assert.Equal((2, 0, 1), (north.X, north.Y, north.Z));
        Assert.Equal((1, 0, 1), (center.X, center.Y, center.Z));
    }

    [Fact]
    public void Rotate_FourTurnsReturnsOriginalCells()
    {
        var original = Box();

        var stepped = original;
        for (var i = 0; i < 4; i++)
            stepped = StructureRotator.Rotate(stepped, 1);

        var direct = StructureRotator.Rotate(original, 4);

        Assert.Equal(original.Size, stepped.Size);
        Assert.Equal(original.Cells, stepped.Cells);
        Assert.Equal(original.Size, direct.Size);
        Assert.Equal(original.Cells, direct.Cells);
    }

    [Fact]
    public void Rotate_NegativeAndLargeTurnsWrap()
    {
        var t = Box();

        var minusOne = StructureRotator.Rotate(t, -1);
        var three = StructureRotator.Rotate(t, 3);
        Assert.Equal(three.Size, minusOne.Size);
        Assert.Equal(three.Cells, minusOne.Cells);

        var five = StructureRotator.Rotate(t, 5);
        var one = StructureRotator.Rotate(t, 1);
        Assert.Equal(one.Size, five.Size);
        Assert.Equal(one.Cells, five.Cells);
    }

    [Theory]
    [InlineData((int)Facing.North, 1, (int)Facing.East)]
    [InlineData((int)Facing.East, 1, (int)Facing.South)]
    [InlineData((int)Facing.West, 1, (int)Facing.North)]
    [InlineData((int)Facing.South, 3, (int)Facing.East)]
    public void Rotate_FacingAdvancesByTurns(int from, int turns, int expected)
    {
        var t = Make(new StructureSize(2, 1, 2), null, null,
            new StructureCell(0, 0, 0, "base:stairs", (Facing)from));

        var rotated = StructureRotator.Rotate(t, turns);

        Assert.Equal((Facing)expected, rotated.Cells.Single().Facing);
    }

    [Fact]
    public void Rotate_LeavesNullFacingNull()
    {
        var t = Make(new StructureSize(2, 1, 2), null, null,
            new StructureCell(0, 0, 0, "base:stone", null));

        for (var turns = 0; turns < 4; turns++)
            Assert.Null(StructureRotator.Rotate(t, turns).Cells.Single().Facing);
    }

    [Fact]
    public void Rotate_DoesNotMutateOriginal()
    {
        var t = Box();
        var size = t.Size;
        var cells = t.Cells.ToList();

        StructureRotator.Rotate(t, 1);
        StructureRotator.Rotate(t, 3);

        Assert.Equal(size, t.Size);
        Assert.Equal(cells, t.Cells);
    }

    [Fact]
    public void Rotate_KeepsAllCellsInsideNewBox()
    {
        var t = Box();

        for (var turns = 0; turns < 4; turns++)
        {
            var rotated = StructureRotator.Rotate(t, turns);
            var s = rotated.Size;
            foreach (var c in rotated.Cells)
            {
                Assert.InRange(c.X, 0, s.X - 1);
                Assert.InRange(c.Y, 0, s.Y - 1);
                Assert.InRange(c.Z, 0, s.Z - 1);
            }
        }
    }

    [Fact]
    public void Rotate_KeepsNameAndReplaceable()
    {
        var t = Make(new StructureSize(2, 1, 2), "house", new[] { "base:grass" },
            new StructureCell(0, 0, 0, "base:stone", null));

        var rotated = StructureRotator.Rotate(t, 1);

        Assert.Equal("house", rotated.Name);
        Assert.Contains("base:grass", rotated.Replaceable);
    }

    // #274: 単一セル・非対称の大きさを 1 回回す。箱 (3,2,2)、セル (2,1,0) -> 大きさ (2,2,3)、セル (1,1,2)。
    [Fact]
    public void Rotate_SingleCellAsymmetricBox_OneTurnMovesCellAndSwapsSize()
    {
        var t = Make(new StructureSize(3, 2, 2), null, null,
            new StructureCell(2, 1, 0, "base:stone", null));

        var rotated = StructureRotator.Rotate(t, 1);

        Assert.Equal(new StructureSize(2, 2, 3), rotated.Size);
        var c = Assert.Single(rotated.Cells);
        Assert.Equal((1, 1, 2), (c.X, c.Y, c.Z));
    }

    // #242: 向きの付いた箱（stairs の向きを含む）。
    private static StructureTemplate FacedBox() => Make(
        new StructureSize(4, 2, 3),
        null,
        null,
        new StructureCell(3, 1, 0, "base:corner", Facing.East),
        new StructureCell(0, 0, 0, "base:stairs", Facing.North),
        new StructureCell(1, 0, 1, "base:stone", null),
        new StructureCell(2, 1, 2, "base:stairs", Facing.West));

    // #242: 4 回（1 回ずつ・一度に）回すと、向き（Facing）も元に戻る。
    [Fact]
    public void Rotate_FourTurnsRestoresFacing()
    {
        var original = FacedBox();

        var stepped = original;
        for (var i = 0; i < 4; i++)
            stepped = StructureRotator.Rotate(stepped, 1);
        var direct = StructureRotator.Rotate(original, 4);

        Assert.Equal(original.Cells, stepped.Cells);
        Assert.Equal(original.Cells, direct.Cells);
    }

    // #242: 開始の向きごとに、1・2・3 回の結果を全部検査する（+1 mod 4 の規則）。
    [Theory]
    [InlineData(0, 0, 0)] [InlineData(0, 1, 1)] [InlineData(0, 2, 2)] [InlineData(0, 3, 3)]
    [InlineData(1, 0, 1)] [InlineData(1, 1, 2)] [InlineData(1, 2, 3)] [InlineData(1, 3, 0)]
    [InlineData(2, 0, 2)] [InlineData(2, 1, 3)] [InlineData(2, 2, 0)] [InlineData(2, 3, 1)]
    [InlineData(3, 0, 3)] [InlineData(3, 1, 0)] [InlineData(3, 2, 1)] [InlineData(3, 3, 2)]
    public void Rotate_FacingAdvancesByEveryTurnCountFromEveryStart(int from, int turns, int expected)
    {
        var t = Make(new StructureSize(2, 1, 2), null, null,
            new StructureCell(0, 0, 0, "base:stairs", (Facing)from));

        var rotated = StructureRotator.Rotate(t, turns);

        Assert.Equal((Facing)expected, rotated.Cells.Single().Facing);
    }

    // #242: 逆回転と往復。1 回と -1 回、1 回と 3 回で、セルと大きさが元に戻る。
    [Fact]
    public void Rotate_ForwardThenBackwardRestoresOriginal()
    {
        var original = FacedBox();

        var back = StructureRotator.Rotate(StructureRotator.Rotate(original, 1), -1);
        var viaThree = StructureRotator.Rotate(StructureRotator.Rotate(original, 1), 3);

        Assert.Equal(original.Size, back.Size);
        Assert.Equal(original.Cells, back.Cells);
        Assert.Equal(original.Size, viaThree.Size);
        Assert.Equal(original.Cells, viaThree.Cells);
    }

    // #242: 回転した stairs の腕。北向きの stairs を 1 回回して東向きにし、南側に東向きの stairs を置いた形が、
    // 最初から東向きに置いた stairs と同じ形になる（腕は向きから決まるので、回転で向きが正しく移ることを確かめる）。
    [Fact]
    public void Rotate_StairsArmsAfterRotationMatchDirectPlacementWithSameFacing()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var stairs = blocks.IdOf("base:stairs");
        var origin = new WorldPos(5, 5, 5);
        var neighbour = new WorldPos(5, 5, 6);

        // 回転させた構造物（北向き → 1 回 → 東向き）を置く
        var (placedWorld, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        var north = StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stairs", Facing.North));
        placedWorld.SetBlock(neighbour, stairs, Facing.East);
        var placed = StructurePlacer.Place(placedWorld, north, 1, origin);
        Assert.Equal(PlaceReason.Ok, placed.Reason);
        Assert.Equal(Facing.East, placedWorld.GetFacing(origin));

        // 同じ形を最初から東向きで置く
        var (directWorld, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        directWorld.SetBlock(neighbour, stairs, Facing.East);
        directWorld.SetBlock(origin, stairs, Facing.East);

        var fromRotation = ShapeResolver.Resolve(placedWorld, origin, blocks);
        var fromDirect = ShapeResolver.Resolve(directWorld, origin, blocks);

        Assert.Equal(fromDirect, fromRotation);
    }
}
