using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ExpectationEvaluatorTests
{
    /// <summary>偽の IGameProbe。テストごとに値を設定する。</summary>
    private sealed class FakeProbe : IGameProbe
    {
        public string Selected { get; set; } = "base:stone";
        public string? Look { get; set; }
        public Dictionary<WorldPos, string> Blocks { get; } = new();
        public Dictionary<WorldPos, string> States { get; } = new();

        public string SelectedBlock() => Selected;
        public string? LookBlock() => Look;
        public string? BlockAt(WorldPos pos) => Blocks.TryGetValue(pos, out var b) ? b : null;
        public string? StateAt(WorldPos pos) => States.TryGetValue(pos, out var s) ? s : null;
    }

    private static readonly WorldPos Door = new(8, 9, 4);

    [Fact]
    public void SelectedBlock_Passes_WhenSame()
    {
        var probe = new FakeProbe { Selected = "base:stone" };
        var r = ExpectationEvaluator.Evaluate(probe, new SelectedBlockExpect("base:stone"));
        Assert.Equal("selected_block", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("base:stone", r.Expected);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void SelectedBlock_Fails_WithActual()
    {
        var probe = new FakeProbe { Selected = "base:stone" };
        var r = ExpectationEvaluator.Evaluate(probe, new SelectedBlockExpect("base:door"));
        Assert.False(r.Passed);
        Assert.Equal("base:door", r.Expected);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void LookBlock_NullExpected_PassesWhenProbeNull()
    {
        var probe = new FakeProbe { Look = null };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect(null));
        Assert.Equal("look_block", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("(なし)", r.Expected);
        Assert.Null(r.Actual);
    }

    [Fact]
    public void LookBlock_NullExpected_FailsWhenProbeHitsBlock()
    {
        var probe = new FakeProbe { Look = "base:stone" };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect(null));
        Assert.False(r.Passed);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void LookBlock_Expected_FailsWhenProbeNull_ActualNull()
    {
        var probe = new FakeProbe { Look = null };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect("base:door"));
        Assert.False(r.Passed);
        Assert.Equal("base:door", r.Expected);
        Assert.Null(r.Actual);
    }

    [Fact]
    public void LookBlock_Expected_Passes_WhenSame()
    {
        var probe = new FakeProbe { Look = "base:door" };
        var r = ExpectationEvaluator.Evaluate(probe, new LookBlockExpect("base:door"));
        Assert.True(r.Passed);
        Assert.Equal("base:door", r.Actual);
    }

    [Fact]
    public void BlockAt_Passes_WhenSame()
    {
        var probe = new FakeProbe();
        probe.Blocks[Door] = "base:door";
        var r = ExpectationEvaluator.Evaluate(probe, new BlockAtExpect(Door, "base:door"));
        Assert.Equal("block_at", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("(8,9,4)=base:door", r.Expected);
        Assert.Equal("base:door", r.Actual);
    }

    [Fact]
    public void BlockAt_Fails_WithActual()
    {
        var probe = new FakeProbe();
        probe.Blocks[Door] = "base:stone";
        var r = ExpectationEvaluator.Evaluate(probe, new BlockAtExpect(Door, "base:door"));
        Assert.False(r.Passed);
        Assert.Equal("base:stone", r.Actual);
    }

    [Fact]
    public void BlockAt_Unloaded_FailsWithNullActual()
    {
        var probe = new FakeProbe();
        var r = ExpectationEvaluator.Evaluate(probe, new BlockAtExpect(Door, "base:door"));
        Assert.False(r.Passed);
        Assert.Null(r.Actual);
    }

    [Fact]
    public void StateAt_Passes_WhenSame()
    {
        var probe = new FakeProbe();
        probe.States[Door] = "open";
        var r = ExpectationEvaluator.Evaluate(probe, new StateAtExpect(Door, "open"));
        Assert.Equal("state_at", r.Kind);
        Assert.True(r.Passed);
        Assert.Equal("(8,9,4)=open", r.Expected);
        Assert.Equal("open", r.Actual);
    }

    [Fact]
    public void StateAt_Fails_WithActual()
    {
        var probe = new FakeProbe();
        probe.States[Door] = "closed";
        var r = ExpectationEvaluator.Evaluate(probe, new StateAtExpect(Door, "open"));
        Assert.False(r.Passed);
        Assert.Equal("closed", r.Actual);
    }

    [Fact]
    public void StateAt_NoState_FailsWithNullActual()
    {
        var probe = new FakeProbe();
        var r = ExpectationEvaluator.Evaluate(probe, new StateAtExpect(Door, "open"));
        Assert.False(r.Passed);
        Assert.Null(r.Actual);
    }
}
