using SandBox.Core.Art;

namespace Core.Tests;

// 線（ブレゼンハム）とストロークを守る。期待値は移植元 stroke.py を実行して得た値。
public class ArtStrokeTests
{
    private static readonly ArtColor Red = new(255, 0, 0);

    private static int CountOpaque(ArtCanvas canvas)
    {
        int count = 0;
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                if (!canvas.Sample(x, y).IsTransparent)
                {
                    count++;
                }
            }
        }
        return count;
    }

    [Theory]
    [InlineData(0, 0, 3, 0, "0,0;1,0;2,0;3,0")]
    [InlineData(3, 0, 0, 0, "3,0;2,0;1,0;0,0")]
    [InlineData(2, 1, 2, 4, "2,1;2,2;2,3;2,4")]
    [InlineData(0, 0, 3, 3, "0,0;1,1;2,2;3,3")]
    [InlineData(5, 5, 5, 5, "5,5")]
    [InlineData(0, 0, 4, 2, "0,0;1,0;2,1;3,1;4,2")]
    [InlineData(4, 2, 0, 0, "4,2;3,2;2,1;1,1;0,0")]
    [InlineData(0, 0, 2, 4, "0,0;0,1;1,2;1,3;2,4")]
    [InlineData(15, 15, 12, 13, "15,15;14,14;13,14;12,13")]
    [InlineData(0, 0, -1, 0, "0,0;-1,0")]
    public void LineCells_MatchesReference(int x0, int y0, int x1, int y1, string expected)
    {
        string actual = string.Join(";", LineRasterizer.Cells(x0, y0, x1, y1).Select(c => $"{c.X},{c.Y}"));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Move_FirstCall_PaintsOneCell()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        Assert.Equal(1, stroke.Move(2, 2));
        Assert.Equal(Red, canvas.Sample(2, 2));
        Assert.True(stroke.IsActive);
    }

    [Fact]
    public void Move_Second_PaintsLineWithoutRepaintingStart()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(2, 2);
        Assert.Equal(3, stroke.Move(5, 2));
        for (int x = 2; x <= 5; x++)
        {
            Assert.Equal(Red, canvas.Sample(x, 2));
        }
        Assert.Equal(4, CountOpaque(canvas));
    }

    [Fact]
    public void Move_SameCell_ReturnsZero()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(2, 2);
        Assert.Equal(0, stroke.Move(2, 2));
    }

    [Fact]
    public void Move_LeavingCanvas_ClipsWithoutError()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(14, 5);
        stroke.Move(18, 5);
        Assert.Equal(Red, canvas.Sample(14, 5));
        Assert.Equal(Red, canvas.Sample(15, 5));
        Assert.Equal(2, CountOpaque(canvas));
    }

    [Fact]
    public void EraseStroke_WritesTransparent()
    {
        var canvas = new ArtCanvas(16);
        for (int x = 0; x <= 5; x++)
        {
            canvas.Paint(x, 3, Red);
        }
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Erase, Red);
        stroke.Move(1, 3);
        stroke.Move(4, 3);
        for (int x = 1; x <= 4; x++)
        {
            Assert.True(canvas.Sample(x, 3).IsTransparent);
        }
        Assert.Equal(Red, canvas.Sample(0, 3));
        Assert.Equal(Red, canvas.Sample(5, 3));
    }

    [Fact]
    public void Move_ReverseDirection_PaintsAllCells()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(5, 5);
        Assert.Equal(3, stroke.Move(2, 5));
        for (int x = 2; x <= 5; x++)
        {
            Assert.Equal(Red, canvas.Sample(x, 5));
        }
    }

    [Fact]
    public void End_ReturnsTrueOnceAndBlocksFurtherMoves()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(1, 1);
        Assert.True(stroke.End());
        Assert.False(stroke.End());
        Assert.False(stroke.IsActive);
        Assert.Throws<InvalidOperationException>(() => stroke.Move(0, 0));
    }
}
