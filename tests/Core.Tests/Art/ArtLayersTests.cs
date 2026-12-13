using SandBox.Core.Art;

namespace Core.Tests;

// レイヤー操作（追加・選択・削除・改名・並べ替え・表示切替）と、その履歴を守る。
public class ArtLayersTests
{
    private static readonly ArtColor Red = new(255, 0, 0);
    private static readonly ArtColor Blue = new(0, 0, 255);

    // layer1、layer2、layer3 を追加した状態（選択は layer3）。
    private static ArtCanvas Three()
    {
        var canvas = new ArtCanvas(16);
        canvas.AddLayer("layer2");
        canvas.AddLayer("layer3");
        return canvas;
    }

    [Fact]
    public void AddLayer_AppendsAndSelects()
    {
        var canvas = new ArtCanvas(16);

        canvas.AddLayer("layer2");

        Assert.Equal(new[] { "layer1", "layer2" }, canvas.LayerNames);
        Assert.Equal("layer2", canvas.ActiveLayerName);
        Assert.True(canvas.IsLayerVisible());
        Assert.Equal(1, canvas.UndoCount);
    }

    [Fact]
    public void AddLayer_TrimsName()
    {
        var canvas = new ArtCanvas(16);

        canvas.AddLayer("  ink ");

        Assert.Equal("ink", canvas.LayerNames[1]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("layer1")]
    public void AddLayer_InvalidName_Throws(string name)
    {
        var canvas = new ArtCanvas(16);

        Assert.Throws<ArgumentException>(() => canvas.AddLayer(name));
        Assert.Equal(1, canvas.LayerCount);
        Assert.Equal(0, canvas.UndoCount);
    }

    [Fact]
    public void AddLayer_OverMaxLayers_Throws()
    {
        var canvas = new ArtCanvas(16);
        for (int i = 2; i <= ArtCanvas.MaxLayers; i++)
        {
            canvas.AddLayer($"layer{i}");
        }
        Assert.Equal(ArtCanvas.MaxLayers, canvas.LayerCount);

        Assert.Throws<InvalidOperationException>(() => canvas.AddLayer("overflow"));
    }

    [Fact]
    public void SelectLayer_Unknown_Throws()
    {
        var canvas = new ArtCanvas(16);

        Assert.Throws<KeyNotFoundException>(() => canvas.SelectLayer("nope"));
    }

    [Fact]
    public void SelectLayer_ChangesActiveWithoutHistory()
    {
        var canvas = Three();
        int undoBefore = canvas.UndoCount;

        canvas.SelectLayer("layer1");

        Assert.Equal("layer1", canvas.ActiveLayerName);
        Assert.Equal(undoBefore, canvas.UndoCount);
    }

    [Fact]
    public void RemoveLayer_LastLayer_Throws()
    {
        var canvas = new ArtCanvas(16);

        Assert.Throws<InvalidOperationException>(() => canvas.RemoveLayer());
        Assert.Equal(1, canvas.LayerCount);
    }

    [Fact]
    public void RemoveLayer_Unknown_Throws()
    {
        var canvas = Three();

        Assert.Throws<KeyNotFoundException>(() => canvas.RemoveLayer("nope"));
    }

    [Fact]
    public void RemoveLayer_Active_SelectsFirst()
    {
        var canvas = Three();

        canvas.RemoveLayer();

        Assert.Equal(new[] { "layer1", "layer2" }, canvas.LayerNames);
        Assert.Equal("layer1", canvas.ActiveLayerName);
    }

    [Fact]
    public void RemoveLayer_NonActive_KeepsSelection()
    {
        var canvas = Three();
        canvas.SelectLayer("layer3");

        canvas.RemoveLayer("layer1");

        Assert.Equal("layer3", canvas.ActiveLayerName);
        Assert.Equal(new[] { "layer2", "layer3" }, canvas.LayerNames);
    }

    [Fact]
    public void Undo_AfterRemoveLayer_RestoresPixelsOrderVisibilityAndActive()
    {
        var canvas = Three();
        canvas.SelectLayer("layer2");
        canvas.Paint(4, 4, Red);
        canvas.SetLayerVisible(false, "layer2");
        canvas.SelectLayer("layer3");
        canvas.RemoveLayer("layer2");

        bool undone = canvas.Undo();

        Assert.True(undone);
        Assert.Equal(new[] { "layer1", "layer2", "layer3" }, canvas.LayerNames);
        Assert.Equal("layer3", canvas.ActiveLayerName);
        Assert.False(canvas.IsLayerVisible("layer2"));
        Assert.Equal(Red, canvas.SampleLayer("layer2", 4, 4));
    }

    [Fact]
    public void Undo_RestoresAllLayersAndSelection()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Red);
        canvas.AddLayer("layer2");
        canvas.Paint(1, 1, Blue);

        canvas.Undo();
        canvas.Undo();

        // 1 回目で layer2 への描画を戻し、2 回目で AddLayer を戻す。layer1 の赤は残る。
        Assert.Equal(1, canvas.LayerCount);
        Assert.Equal(Red, canvas.SampleLayer("layer1", 0, 0));

        canvas.Redo();
        canvas.Redo();

        Assert.Equal("layer2", canvas.ActiveLayerName);
        Assert.Equal(Blue, canvas.SampleLayer("layer2", 1, 1));
    }

    [Fact]
    public void RenameLayer_KeepsOrderAndSelection()
    {
        var canvas = Three();

        bool renamed = canvas.RenameLayer("top", "layer3");

        Assert.True(renamed);
        Assert.Equal(new[] { "layer1", "layer2", "top" }, canvas.LayerNames);
        Assert.Equal("top", canvas.ActiveLayerName);

        canvas.Undo();

        Assert.Equal("layer3", canvas.ActiveLayerName);
    }

    [Fact]
    public void RenameLayer_SameName_ReturnsFalseWithoutHistory()
    {
        var canvas = Three();
        int undoBefore = canvas.UndoCount;

        bool renamed = canvas.RenameLayer("layer3", "layer3");

        Assert.False(renamed);
        Assert.Equal(undoBefore, canvas.UndoCount);
    }

    [Fact]
    public void RenameLayer_DuplicateOrEmpty_Throws()
    {
        var canvas = Three();

        Assert.Throws<ArgumentException>(() => canvas.RenameLayer("layer1", "layer2"));
        Assert.Throws<ArgumentException>(() => canvas.RenameLayer(" "));
    }

    [Fact]
    public void MoveLayer_UpAndDown_SwapsAndKeepsSelection()
    {
        var canvas = Three();
        canvas.SelectLayer("layer2");

        bool up = canvas.MoveLayer(LayerMove.Up);

        Assert.True(up);
        Assert.Equal(new[] { "layer1", "layer3", "layer2" }, canvas.LayerNames);
        Assert.Equal("layer2", canvas.ActiveLayerName);

        bool down = canvas.MoveLayer(LayerMove.Down, "layer3");

        Assert.True(down);
        Assert.Equal(new[] { "layer3", "layer1", "layer2" }, canvas.LayerNames);
        Assert.Equal("layer2", canvas.ActiveLayerName);
    }

    [Fact]
    public void MoveLayer_AtEdge_ReturnsFalseWithoutHistory()
    {
        var canvas = Three();
        int undoBefore = canvas.UndoCount;

        Assert.False(canvas.MoveLayer(LayerMove.Up, "layer3"));
        Assert.False(canvas.MoveLayer(LayerMove.Down, "layer1"));
        Assert.Equal(undoBefore, canvas.UndoCount);
    }

    [Fact]
    public void SetLayerVisible_ToggleIsUndoable()
    {
        var canvas = new ArtCanvas(16);

        bool changed = canvas.SetLayerVisible(false);

        Assert.True(changed);
        Assert.False(canvas.IsLayerVisible());

        canvas.Undo();

        Assert.True(canvas.IsLayerVisible());
    }

    [Fact]
    public void SetLayerVisible_SameValue_ReturnsFalseWithoutHistory()
    {
        var canvas = new ArtCanvas(16);

        bool changed = canvas.SetLayerVisible(true);

        Assert.False(changed);
        Assert.Equal(0, canvas.UndoCount);
    }

    [Fact]
    public void LayerQueries_UnknownName_Throw()
    {
        var canvas = new ArtCanvas(16);

        Assert.Throws<KeyNotFoundException>(() => canvas.IsLayerVisible("x"));
        Assert.Throws<KeyNotFoundException>(() => canvas.SampleLayer("x", 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => canvas.SampleLayer("layer1", 16, 0));
    }

    [Fact]
    public void Paint_AffectsOnlyActiveLayer()
    {
        var canvas = new ArtCanvas(16);
        canvas.Paint(0, 0, Red);
        canvas.AddLayer("layer2");
        canvas.Paint(1, 0, Blue);

        Assert.Equal(ArtColor.Transparent, canvas.SampleLayer("layer1", 1, 0));
        Assert.Equal(ArtColor.Transparent, canvas.SampleLayer("layer2", 0, 0));
    }

    [Fact]
    public void Fill_UsesActiveLayerOnly_NotComposite()
    {
        var canvas = new ArtCanvas(16);
        Assert.Equal(256, canvas.Fill(0, 0, Red));
        canvas.AddLayer("layer2");

        int changed = canvas.Fill(0, 0, Blue);

        Assert.Equal(256, changed);
        Assert.Equal(Red, canvas.SampleLayer("layer1", 0, 0));
    }

    [Fact]
    public void Redo_RestoresRemovedLayerState()
    {
        var canvas = Three();
        canvas.RemoveLayer("layer2");
        canvas.Undo();

        bool redone = canvas.Redo();

        Assert.True(redone);
        Assert.Equal(new[] { "layer1", "layer3" }, canvas.LayerNames);
    }

    [Fact]
    public void HiddenLayer_StillReceivesEdits()
    {
        var canvas = new ArtCanvas(16);
        canvas.SetLayerVisible(false);

        bool painted = canvas.Paint(2, 2, Red);

        Assert.True(painted);
        Assert.Equal(Red, canvas.SampleLayer("layer1", 2, 2));
    }
}
