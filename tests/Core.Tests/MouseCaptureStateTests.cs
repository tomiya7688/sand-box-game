using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MouseCaptureStateTests
{
    [Fact]
    public void Default_IsCaptured()
    {
        var state = new MouseCaptureState();
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
        Assert.False(state.Editing);
    }

    [Fact]
    public void Escape_FromCaptured_ReleasesMouse()
    {
        var state = new MouseCaptureState();
        state.Escape();
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
    }

    [Fact]
    public void Escape_FromReleased_CapturesMouseAgain()
    {
        var state = new MouseCaptureState();
        state.Escape();
        state.Escape();
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }

    [Fact]
    public void EditorOpenThenClose_FromCaptured_ReturnsToCaptured()
    {
        var state = new MouseCaptureState();
        state.SetEditing(true);
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
        state.SetEditing(false);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }

    [Fact]
    public void EditorClose_AfterEscape_ReturnsToCaptured()
    {
        var state = new MouseCaptureState();
        state.Escape();
        state.SetEditing(true);
        state.SetEditing(false);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }

    [Fact]
    public void Escape_WhileEditing_KeepsMouseVisibleAndDoesNotCapture()
    {
        var state = new MouseCaptureState();
        state.SetEditing(true);
        state.Escape();
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
        state.SetEditing(false);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }

    [Fact]
    public void Click_AfterEscape_CapturesMouseAgain()
    {
        var state = new MouseCaptureState();
        state.Escape();
        state.Click();
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }

    [Fact]
    public void Click_WhileCaptured_StaysCaptured()
    {
        var state = new MouseCaptureState();
        state.Click();
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }

    [Fact]
    public void Click_WhileEditing_DoesNotCapture()
    {
        var state = new MouseCaptureState();
        state.SetEditing(true);
        state.Click();
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
    }
}
