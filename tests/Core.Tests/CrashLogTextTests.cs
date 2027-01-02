using System;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>未捕捉例外の記録文（Issue #322）。時刻・発生場所・型・文・スタックを 1 つの文にする。</summary>
public class CrashLogTextTests
{
    private static Exception Thrown()
    {
        try
        {
            throw new InvalidOperationException("テスト用の例外");
        }
        catch (Exception e)
        {
            return e;
        }
    }

    [Fact]
    public void Describe_contains_time_place_type_message_and_stack()
    {
        var at = new DateTime(2027, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var text = CrashLogText.Describe("_Process", Thrown(), at);

        Assert.StartsWith("[2027-01-02T03:04:05Z] 未捕捉の例外: _Process", text);
        Assert.Contains("InvalidOperationException: テスト用の例外", text);
        Assert.Contains("スタック:", text);
        Assert.Contains("CrashLogTextTests", text);
    }

    [Fact]
    public void Describe_includes_inner_exception_messages()
    {
        var inner = Thrown();
        var outer = new ApplicationException("外側", inner);
        var text = CrashLogText.Describe("_Ready", outer, DateTime.UnixEpoch);

        Assert.Contains("ApplicationException: 外側", text);
        Assert.Contains("内側の例外: InvalidOperationException: テスト用の例外", text);
    }

    [Fact]
    public void Describe_without_stack_still_has_header()
    {
        var text = CrashLogText.Describe("_Ready", new Exception("文だけ"), DateTime.UnixEpoch);

        Assert.StartsWith("[1970-01-01T00:00:00Z] 未捕捉の例外: _Ready", text);
        Assert.Contains("Exception: 文だけ", text);
    }
}
