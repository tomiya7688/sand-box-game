using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class PauseStateTests
{
    [Fact]
    public void EscapeOpensPauseWhileCaptured()
    {
        var state = new PauseState();
        Assert.False(state.Paused);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);

        state.Escape();

        Assert.True(state.Paused);
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
    }

    [Fact]
    public void EscapeClosesPauseAndRecaptures()
    {
        var state = new PauseState();
        state.Escape();
        state.Escape();

        Assert.False(state.Paused);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }

    [Fact]
    public void EscapeIgnoredWhileEditing()
    {
        var state = new PauseState();
        state.SetEditing(true);

        state.Escape();

        Assert.False(state.Paused);
        Assert.True(state.Editing);
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
    }

    [Fact]
    public void ResumeAfterEscapeKeepsEditorClosed()
    {
        var state = new PauseState();
        state.Escape();
        state.Escape();

        Assert.False(state.Editing);
        Assert.False(state.Paused);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }
}
