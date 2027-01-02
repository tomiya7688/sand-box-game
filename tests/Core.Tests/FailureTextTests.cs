using System;
using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class FailureTextTests
{
    [Fact]
    public void Describe_WithException_NamesTheExceptionTypeMessageAndPath()
    {
        var text = FailureText.Describe("ワールド情報の保存に失敗した", new IOException("disk full"), "/save/world.json");
        Assert.Contains("ワールド情報の保存に失敗した", text);
        Assert.Contains("IOException: disk full", text);
        Assert.Contains("/save/world.json", text);
    }

    [Fact]
    public void Describe_WithReason_KeepsTheReasonAndPath()
    {
        var text = FailureText.Describe("容器の中身の保存に失敗した", "JSON 不正", "/save/chests.json");
        Assert.Contains("理由: JSON 不正", text);
        Assert.Contains("ファイル: /save/chests.json", text);
    }

    [Fact]
    public void Describe_WithUnauthorized_NamesTheType()
    {
        var text = FailureText.Describe("x", new UnauthorizedAccessException("denied"), "/p");
        Assert.Contains("UnauthorizedAccessException", text);
    }

    // #511: 読み取り専用の場所や権限の無い場所への保存は、理由を日本語で言う（英語の例外文だけにしない）
    [Fact]
    public void Describe_WithUnauthorized_SaysItIsReadOnlyOrNotPermitted()
    {
        var text = FailureText.Describe("ワールド情報の保存に失敗した", new UnauthorizedAccessException("denied"), "/p/world.json");
        Assert.Contains("読み取り専用", text);
        Assert.Contains("書き込みが許可されていない", text);
        Assert.Contains("UnauthorizedAccessException: denied", text);
        Assert.Contains("ファイル: /p/world.json", text);
    }

    [Fact]
    public void Reason_ForIoException_KeepsTypeAndMessage()
    {
        Assert.Equal("IOException: disk full", FailureText.Reason(new IOException("disk full")));
    }
}
