using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class MouseCaptureStateTests
{
    [Fact]
    public void Default_IsCapturedAndTimeRuns()
    {
        var state = new MouseCaptureState();
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
        Assert.False(state.Editing);
        Assert.False(state.Paused);
        Assert.False(state.TimeStopped);
    }

    [Fact]
    public void Escape_OpensPause_ReleasesMouseAndStopsTime()
    {
        // #513 / #484: Esc はポーズのメニューを開く。時間を止め、マウスを出す（Minecraft と同じ）
        var state = new MouseCaptureState();
        state.Escape();
        Assert.True(state.Paused);
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
        Assert.True(state.TimeStopped);
    }

    [Fact]
    public void Escape_WhilePaused_ResumesAndCapturesAgain()
    {
        var state = new MouseCaptureState();
        state.Escape();
        state.Escape();
        Assert.False(state.Paused);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
        Assert.False(state.TimeStopped);
    }

    [Fact]
    public void Resume_FromPause_CapturesAndRunsTime()
    {
        // メニューの「再開」ボタンは Esc と同じ結果にする
        var state = new MouseCaptureState();
        state.Escape();
        state.Resume();
        Assert.False(state.Paused);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
        Assert.False(state.TimeStopped);
    }

    [Fact]
    public void Resume_WhenNotPaused_KeepsCaptured()
    {
        var state = new MouseCaptureState();
        state.Resume();
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
        Assert.False(state.TimeStopped);
    }

    [Fact]
    public void EditorOpenThenClose_FromCaptured_ReturnsToCaptured()
    {
        var state = new MouseCaptureState();
        state.SetEditing(true);
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
        Assert.True(state.TimeStopped);
        state.SetEditing(false);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
        Assert.False(state.TimeStopped);
    }

    [Fact]
    public void EditorClose_WhilePaused_StaysPaused()
    {
        // ポーズ中は、アートエディタを閉じてもポーズのまま（再開するまでマウスは出たまま、時間は止まる）
        var state = new MouseCaptureState();
        state.Escape();
        state.SetEditing(true);
        state.SetEditing(false);
        Assert.True(state.Paused);
        Assert.Equal(MouseCaptureMode.Visible, state.Mode);
        Assert.True(state.TimeStopped);
    }

    [Fact]
    public void Escape_WhileEditing_DoesNotPause()
    {
        var state = new MouseCaptureState();
        state.SetEditing(true);
        state.Escape();
        Assert.False(state.Paused);
        state.SetEditing(false);
        Assert.Equal(MouseCaptureMode.Captured, state.Mode);
    }
}
