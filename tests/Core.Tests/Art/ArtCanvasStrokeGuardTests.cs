using SandBox.Core.Art;

namespace Core.Tests;

// ストローク中の描画・塗り・レイヤー操作の拒否（R-11、Issue #11）と、
// ストローク未終了の放置からの回復（Issue #10）を守る。
public class ArtCanvasStrokeGuardTests
{
    private static readonly ArtColor Red = new(255, 0, 0);
    private static readonly ArtColor Blue = new(0, 0, 255);

    // 2 枚目のレイヤー "layer2" を足してから、ストロークを開く（選択は layer2）。
    private static (ArtCanvas Canvas, ArtStroke Stroke) OpenStroke()
    {
        var canvas = new ArtCanvas();
        canvas.AddLayer("layer2");
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        return (canvas, stroke);
    }

    // 名前で指定した操作を 1 回行う。引数は通常なら成功する値。
    private static void Apply(ArtCanvas canvas, string operation)
    {
        switch (operation)
        {
            case "Paint":
                canvas.Paint(1, 1, Blue);
                break;
            case "Erase":
                canvas.Erase(1, 1);
                break;
            case "Fill":
                canvas.Fill(1, 1, Blue);
                break;
            case "AddLayer":
                canvas.AddLayer("layer3");
                break;
            case "RemoveLayer":
                canvas.RemoveLayer("layer2");
                break;
            case "RenameLayer":
                canvas.RenameLayer("renamed", "layer2");
                break;
            case "MoveLayer":
                canvas.MoveLayer(LayerMove.Down, "layer2");
                break;
            case "SetLayerVisible":
                // 現在値と同じ値でも拒否されること。
                canvas.SetLayerVisible(true, "layer2");
                break;
            case "SelectLayer":
                canvas.SelectLayer("layer2");
                break;
            default:
                throw new ArgumentException($"未知の操作: {operation}", nameof(operation));
        }
    }

    // 指定レイヤーの全画素（行優先）。
    private static ArtColor[] AllPixels(ArtCanvas canvas, string layerName)
    {
        var pixels = new ArtColor[ArtCanvas.Size * ArtCanvas.Size];
        for (int y = 0; y < ArtCanvas.Size; y++)
        {
            for (int x = 0; x < ArtCanvas.Size; x++)
            {
                pixels[y * ArtCanvas.Size + x] = canvas.SampleLayer(layerName, x, y);
            }
        }
        return pixels;
    }

    [Theory]
    [InlineData("Paint")]
    [InlineData("Erase")]
    [InlineData("Fill")]
    [InlineData("AddLayer")]
    [InlineData("RemoveLayer")]
    [InlineData("RenameLayer")]
    [InlineData("MoveLayer")]
    [InlineData("SetLayerVisible")]
    [InlineData("SelectLayer")]
    public void Operation_DuringOpenStroke_Throws(string operation)
    {
        var (canvas, stroke) = OpenStroke();

        Assert.Throws<InvalidOperationException>(() => Apply(canvas, operation));

        stroke.End();
    }

    [Theory]
    [InlineData("Paint")]
    [InlineData("Erase")]
    [InlineData("Fill")]
    [InlineData("AddLayer")]
    [InlineData("RemoveLayer")]
    [InlineData("RenameLayer")]
    [InlineData("MoveLayer")]
    [InlineData("SetLayerVisible")]
    [InlineData("SelectLayer")]
    public void Operation_DuringOpenStroke_LeavesStateUnchanged(string operation)
    {
        var (canvas, stroke) = OpenStroke();
        string[] namesBefore = canvas.LayerNames.ToArray();
        string activeBefore = canvas.ActiveLayerName;
        int undoBefore = canvas.UndoCount;
        ArtColor[] layer1Before = AllPixels(canvas, "layer1");
        ArtColor[] layer2Before = AllPixels(canvas, "layer2");
        bool visibleBefore = canvas.IsLayerVisible("layer2");

        Assert.Throws<InvalidOperationException>(() => Apply(canvas, operation));

        Assert.Equal(namesBefore, canvas.LayerNames);
        Assert.Equal(activeBefore, canvas.ActiveLayerName);
        Assert.Equal(undoBefore, canvas.UndoCount);
        Assert.Equal(layer1Before, AllPixels(canvas, "layer1"));
        Assert.Equal(layer2Before, AllPixels(canvas, "layer2"));
        Assert.Equal(visibleBefore, canvas.IsLayerVisible("layer2"));

        stroke.End();
    }

    [Theory]
    [InlineData("Paint")]
    [InlineData("Erase")]
    [InlineData("Fill")]
    [InlineData("AddLayer")]
    [InlineData("RemoveLayer")]
    [InlineData("RenameLayer")]
    [InlineData("MoveLayer")]
    [InlineData("SetLayerVisible")]
    [InlineData("SelectLayer")]
    public void Operation_AfterStrokeEnd_Works(string operation)
    {
        var (canvas, stroke) = OpenStroke();
        stroke.End();

        Apply(canvas, operation);
    }

    [Fact]
    public void ReadOnlyCalls_DuringOpenStroke_StillWork()
    {
        var (canvas, stroke) = OpenStroke();

        _ = canvas.Sample(0, 0);
        _ = canvas.SampleLayer("layer1", 0, 0);
        _ = canvas.CompositeRgba();
        _ = canvas.CompositePixel(0, 0);
        _ = canvas.IsLayerVisible();
        _ = canvas.LayerNames;
        _ = canvas.ActiveLayerName;

        stroke.End();
    }

    [Fact]
    public void StrokeMove_DuringOpenStroke_StillPaints()
    {
        var (canvas, stroke) = OpenStroke();

        Assert.Equal(1, stroke.Move(2, 3));
        Assert.Equal(Red, canvas.Sample(2, 3));

        stroke.End();
    }

    [Fact]
    public void UndoRedo_DuringOpenStroke_StillThrows()
    {
        var (canvas, stroke) = OpenStroke();

        Assert.Throws<InvalidOperationException>(() => canvas.Undo());
        Assert.Throws<InvalidOperationException>(() => canvas.Redo());

        stroke.End();
    }

    // Issue #10 の再現: ストロークを End() せずに放置すると、編集が止まったままになる。
    // End() を呼べば回復することを確かめる（UI は離しで必ず End() を呼ぶ）。
    [Fact]
    public void UnendedStroke_BlocksEditsUntilEnd_ThenRecovers()
    {
        var canvas = new ArtCanvas();
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);

        Assert.Throws<InvalidOperationException>(() => canvas.Paint(1, 1, Blue));
        Assert.Throws<InvalidOperationException>(() => canvas.BeginStroke(ArtTool.Paint, Blue));

        stroke.End();

        Assert.True(canvas.Paint(1, 1, Blue));
    }
}
