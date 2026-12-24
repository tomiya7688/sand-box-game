using SandBox.Core.Art;

namespace Core.Tests;

// 画像の取込（ArtCanvas.ImportRgba / ArtEditorSession.ImportRgba）を守る。
// 縮小は最近傍、大きい辺を揃えて中央に置く、拡大はしない、1 回の取り消しで戻る。
public class ArtCanvasImportTests
{
    private static readonly ArtColor Red = new(255, 0, 0, 255);

    // 幅 w 高さ h の RGBA。画素 (x, y) の色は colorAt(x, y) で決める。
    private static byte[] MakeImage(int w, int h, Func<int, int, ArtColor> colorAt)
    {
        var rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                ArtColor c = colorAt(x, y);
                int i = (y * w + x) * 4;
                rgba[i] = c.R;
                rgba[i + 1] = c.G;
                rgba[i + 2] = c.B;
                rgba[i + 3] = c.A;
            }
        }
        return rgba;
    }

    // 不透明で、色の成分に座標を入れた画像（取り込み位置の検査用）。
    private static byte[] OpaqueCoordinateImage(int w, int h)
    {
        return MakeImage(w, h, (x, y) => new ArtColor((byte)x, (byte)y, 0, 255));
    }

    // キャンバス全画素を行優先で読む（不変の検査用）。
    private static ArtColor[] ReadAll(ArtCanvas canvas)
    {
        var pixels = new ArtColor[canvas.Size * canvas.Size];
        for (int y = 0; y < canvas.Size; y++)
        {
            for (int x = 0; x < canvas.Size; x++)
            {
                pixels[y * canvas.Size + x] = canvas.Sample(x, y);
            }
        }
        return pixels;
    }

    [Fact]
    public void SameSize_CopiesPixelsOneToOne()
    {
        var canvas = new ArtCanvas(16);
        byte[] rgba = OpaqueCoordinateImage(16, 16);

        bool changed = canvas.ImportRgba(rgba, 16, 16);

        Assert.True(changed);
        Assert.Equal(new ArtColor(3, 5, 0, 255), canvas.Sample(3, 5));
        Assert.Equal(new ArtColor(15, 15, 0, 255), canvas.Sample(15, 15));
    }

    [Fact]
    public void TransparentSourcePixel_BecomesTransparent()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(2, 2, Red);
        byte[] rgba = MakeImage(16, 16, (x, y) => x == 2 && y == 2 ? new ArtColor(9, 9, 9, 0) : Red);

        canvas.ImportRgba(rgba, 16, 16);

        Assert.True(canvas.Sample(2, 2).IsTransparent);
        Assert.Equal(ArtColor.Transparent, canvas.Sample(2, 2));
        Assert.Equal(Red, canvas.Sample(3, 2));
    }

    [Fact]
    public void Larger_IsShrunkByNearestAndCentered()
    {
        var canvas = new ArtCanvas(16);
        byte[] rgba = OpaqueCoordinateImage(32, 32);

        canvas.ImportRgba(rgba, 32, 32);

        // 各セルの中心を元画像へ写す: dest (3, 4) は source (7, 9)。
        Assert.Equal(new ArtColor(7, 9, 0, 255), canvas.Sample(3, 4));
        Assert.Equal(new ArtColor(31, 31, 0, 255), canvas.Sample(15, 15));
    }

    [Fact]
    public void WideImage_IsShrunkAndCenteredVertically()
    {
        var canvas = new ArtCanvas(16);
        byte[] rgba = OpaqueCoordinateImage(32, 16);

        canvas.ImportRgba(rgba, 32, 16);

        // 32×16 → 16×8。上下 4 行ずつが透明、左右は全幅に広がる。
        for (int x = 0; x < 16; x++)
        {
            Assert.True(canvas.Sample(x, 0).IsTransparent);
            Assert.True(canvas.Sample(x, 3).IsTransparent);
            Assert.True(canvas.Sample(x, 12).IsTransparent);
            Assert.True(canvas.Sample(x, 15).IsTransparent);
            Assert.False(canvas.Sample(x, 4).IsTransparent);
            Assert.False(canvas.Sample(x, 11).IsTransparent);
        }
    }

    [Fact]
    public void SmallerImage_IsNotEnlarged_AndCentered()
    {
        var canvas = new ArtCanvas(16);
        byte[] rgba = OpaqueCoordinateImage(4, 4);

        canvas.ImportRgba(rgba, 4, 4);

        // 4×4 は拡大せず、中央の 4×4（座標 6〜9）に 1:1 で置く。
        Assert.Equal(new ArtColor(0, 0, 0, 255), canvas.Sample(6, 6));
        Assert.Equal(new ArtColor(3, 3, 0, 255), canvas.Sample(9, 9));
        Assert.True(canvas.Sample(5, 6).IsTransparent);
        Assert.True(canvas.Sample(10, 6).IsTransparent);
    }

    [Fact]
    public void SizeMismatch_ThrowsAndLeavesCanvasUnchanged()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(1, 1, Red);
        ArtColor[] before = ReadAll(canvas);
        int undoBefore = canvas.UndoCount;

        Assert.Throws<ArgumentException>(() => canvas.ImportRgba(new byte[10], 4, 4));

        Assert.Equal(undoBefore, canvas.UndoCount);
        Assert.Equal(before, ReadAll(canvas));
    }

    [Fact]
    public void SameImageTwice_SecondIsNoChange_AndAddsNoHistory()
    {
        var canvas = new ArtCanvas(16);
        byte[] rgba = OpaqueCoordinateImage(16, 16);
        canvas.ImportRgba(rgba, 16, 16);
        int undoAfterFirst = canvas.UndoCount;

        bool changed = canvas.ImportRgba(rgba, 16, 16);

        Assert.False(changed);
        Assert.Equal(undoAfterFirst, canvas.UndoCount);
    }

    [Fact]
    public void Import_IsOneUndoStep()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(4, 4, Red);
        ArtColor[] before = ReadAll(canvas);
        int undoBefore = canvas.UndoCount;

        canvas.ImportRgba(OpaqueCoordinateImage(16, 16), 16, 16);
        Assert.Equal(undoBefore + 1, canvas.UndoCount);

        Assert.True(canvas.Undo());
        Assert.Equal(before, ReadAll(canvas));
    }

    [Fact]
    public void Import_DuringStroke_Throws()
    {
        var canvas = new ArtCanvas(16);
        ArtStroke stroke = canvas.BeginStroke(ArtTool.Paint, Red);
        stroke.Move(0, 0);

        Assert.Throws<InvalidOperationException>(() => canvas.ImportRgba(OpaqueCoordinateImage(16, 16), 16, 16));

        stroke.End();
    }

    [Fact]
    public void EditorSession_ImportClosesOpenStrokeFirst()
    {
        var session = new ArtEditorSession(new ArtCanvas(16));
        session.SetColor(Red);
        session.PointerDown(0, 0);
        Assert.True(session.IsDrawing);

        bool changed = session.ImportRgba(OpaqueCoordinateImage(16, 16), 16, 16);

        Assert.True(changed);
        Assert.False(session.IsDrawing);
        // 開いていたストロークが 1 件、取り込みが 1 件。
        Assert.Equal(2, session.Canvas.UndoCount);
        Assert.Equal(new ArtColor(5, 5, 0, 255), session.Canvas.Sample(5, 5));
    }

    [Fact]
    public void EditorSession_SizeMismatch_ThrowsWithoutTouchingOpenStroke()
    {
        var session = new ArtEditorSession(new ArtCanvas(16));
        session.SetColor(Red);
        session.PointerDown(0, 0);
        Assert.True(session.IsDrawing);
        ArtColor[] before = ReadAll(session.Canvas);
        int undoBefore = session.Canvas.UndoCount;

        Assert.Throws<ArgumentException>(() => session.ImportRgba(new byte[10], 4, 4));

        // 失敗時は一切変えない: 開いているストロークは閉じず、履歴も増えず、画素も変わらない。
        Assert.True(session.IsDrawing);
        Assert.Equal(undoBefore, session.Canvas.UndoCount);
        Assert.Equal(before, ReadAll(session.Canvas));
    }
}
