using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #165 項目 2: 常に成り立つ遷移の輪は、読み込み時に知らせる（定義は捨てない）。
public class BehaviorAlwaysCycleWarningTests
{
    private static List<string> Notes(string aWhen, string bWhen)
    {
        var json = "{ \"id\": \"test:blink\", \"initial\": \"a\", \"states\": {"
            + "\"a\": { \"transitions\": [ { \"when\": " + aWhen + ", \"to\": \"b\" } ] },"
            + "\"b\": { \"transitions\": [ { \"when\": " + bWhen + ", \"to\": \"a\" } ] } } }";
        var notes = new List<string>();
        var def = BehaviorJson.Parse(json, out var error, notes);
        Assert.True(def is not null, error);
        return notes;
    }

    [Fact]
    public void AlwaysTrueCycle_IsWarnedOnce()
    {
        var notes = Notes("{ \"signal_at_least\": 0 }", "{ \"signal_at_least\": 0 }");

        var note = Assert.Single(notes);
        Assert.Contains("a -> b -> a", note);
    }

    [Fact]
    public void TimedCycle_IsNotWarned() =>
        Assert.Empty(Notes("{ \"signal_at_least\": 0 }", "{ \"timer\": 10 }"));
}
