using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class EscapeKeyFilterTests
{
    [Fact]
    public void Press_WithoutEcho_IsHandled()
    {
        Assert.True(EscapeKeyFilter.ShouldHandle(pressed: true, echo: false));
    }

    [Fact]
    public void Press_WithEcho_IsIgnored()
    {
        // 押しっぱなしによる繰り返し入力では、Esc を再び処理しない。
        Assert.False(EscapeKeyFilter.ShouldHandle(pressed: true, echo: true));
    }

    [Fact]
    public void Release_IsIgnored()
    {
        Assert.False(EscapeKeyFilter.ShouldHandle(pressed: false, echo: false));
    }

    [Fact]
    public void Release_WithEcho_IsIgnored()
    {
        Assert.False(EscapeKeyFilter.ShouldHandle(pressed: false, echo: true));
    }
}
