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
        var canvas = new ArtCanvas(16);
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
        var pixels = new ArtColor[canvas.Size * canvas.Size];
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                pixels[y * canvas.Size + x] = canvas.SampleLayer(layerName, x, y);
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
        canvas.Paint(1, 1, Red); // 変化を見るための下準備（layer2 の (1,1) を赤に）
        if (operation == "SelectLayer")
        {
            canvas.SelectLayer("layer1"); // 選択の変化を見るため、先に別のレイヤーを選ぶ
        }
        if (operation == "SetLayerVisible")
        {
            canvas.SetLayerVisible(false, "layer2"); // 表示の変化を見るため、先に非表示にする
        }

        Apply(canvas, operation);

        // 操作の結果（書き込み後の値、または変更後の状態）を確かめる
        switch (operation)
        {
            case "Paint":
                Assert.Equal(Blue, canvas.SampleLayer("layer2", 1, 1));
                break;
            case "Erase":
                Assert.Equal(ArtColor.Transparent, canvas.SampleLayer("layer2", 1, 1));
                break;
            case "Fill":
                Assert.Equal(Blue, canvas.SampleLayer("layer2", 1, 1));
                Assert.Equal(ArtColor.Transparent, canvas.SampleLayer("layer2", 0, 0));
                break;
            case "AddLayer":
                Assert.Contains("layer3", canvas.LayerNames);
                break;
            case "RemoveLayer":
                Assert.Equal(new[] { "layer1" }, canvas.LayerNames);
                break;
            case "RenameLayer":
                Assert.Equal(new[] { "layer1", "renamed" }, canvas.LayerNames);
                break;
            case "MoveLayer":
                Assert.Equal(new[] { "layer2", "layer1" }, canvas.LayerNames);
                break;
            case "SetLayerVisible":
                Assert.True(canvas.IsLayerVisible("layer2"));
                break;
            case "SelectLayer":
                Assert.Equal("layer2", canvas.ActiveLayerName);
                break;
            default:
                throw new ArgumentException($"未知の操作: {operation}", nameof(operation));
        }
    }

    [Fact]
    public void ReadOnlyCalls_DuringOpenStroke_StillWork()
    {
        var (canvas, stroke) = OpenStroke();
        int undoBefore = canvas.UndoCount;

        // 白紙のキャンバスなので、読み取りの値は透明・既定の状態になる
        Assert.Equal(ArtColor.Transparent, canvas.Sample(0, 0));
        Assert.Equal(ArtColor.Transparent, canvas.SampleLayer("layer1", 0, 0));
        Assert.Equal(new byte[16 * 16 * 4], canvas.CompositeRgba());
        Assert.Equal(ArtColor.Transparent, canvas.CompositePixel(0, 0));
        Assert.True(canvas.IsLayerVisible());
        Assert.Equal(new[] { "layer1", "layer2" }, canvas.LayerNames);
        Assert.Equal("layer2", canvas.ActiveLayerName);
        Assert.Equal(undoBefore, canvas.UndoCount);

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
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);

        Assert.Throws<InvalidOperationException>(() => canvas.Paint(1, 1, Blue));
        Assert.Throws<InvalidOperationException>(() => canvas.BeginStroke(ArtTool.Paint, Blue));

        stroke.End();

        Assert.True(canvas.Paint(1, 1, Blue));
    }
}
