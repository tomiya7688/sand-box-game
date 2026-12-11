namespace SandBox.Core;

/// <summary>1 つの検査の結果。Kind は selected_block / look_block / block_at / state_at のいずれか。</summary>
public sealed record CheckOutcome(string Kind, bool Passed, string Expected, string? Actual);

/// <summary>Expectation を IGameProbe の値と照らして、結果を返す。</summary>
public static class ExpectationEvaluator
{
    private const string NothingText = "(なし)";

    public static CheckOutcome Evaluate(IGameProbe probe, Expectation e) => e switch
    {
        SelectedBlockExpect s => EvaluateSelected(probe, s),
        LookBlockExpect l => EvaluateLook(probe, l),
        BlockAtExpect b => EvaluateBlockAt(probe, b),
        StateAtExpect st => EvaluateStateAt(probe, st),
        _ => throw new InvalidOperationException($"未対応の検査です: {e.GetType().Name}"),
    };

    private static CheckOutcome EvaluateSelected(IGameProbe probe, SelectedBlockExpect s)
    {
        var actual = probe.SelectedBlock();
        return new CheckOutcome("selected_block", actual == s.Block, s.Block, actual);
    }

    private static CheckOutcome EvaluateLook(IGameProbe probe, LookBlockExpect l)
    {
        var actual = probe.LookBlock();
        var expected = l.Block ?? NothingText;
        var passed = l.Block is null ? actual is null : actual == l.Block;
        return new CheckOutcome("look_block", passed, expected, actual);
    }

    private static CheckOutcome EvaluateBlockAt(IGameProbe probe, BlockAtExpect b)
    {
        var actual = probe.BlockAt(b.Pos);
        return new CheckOutcome("block_at", actual == b.Block, $"{FormatPos(b.Pos)}={b.Block}", actual);
    }

    private static CheckOutcome EvaluateStateAt(IGameProbe probe, StateAtExpect st)
    {
        var actual = probe.StateAt(st.Pos);
        return new CheckOutcome("state_at", actual == st.State, $"{FormatPos(st.Pos)}={st.State}", actual);
    }

    private static string FormatPos(WorldPos p) => $"({p.X},{p.Y},{p.Z})";
}
