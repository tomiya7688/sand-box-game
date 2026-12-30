using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests;

/// <summary>
/// PlayerController が特定のブロック ID（base:stone など）を C# に直書きしていないことを固定する（#530 / §8b）。
/// </summary>
public class PlayerControllerBlockIdTests
{
    private static string SourceRaw(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "PlayerController.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, relative));
    }

    [Fact]
    public void PlayerController_DoesNotHardcodeBaseBlockIds()
    {
        var code = MainSaveGateWiringTests.Code(SourceRaw(Path.Combine("src", "Godot", "PlayerController.cs")));
        Assert.DoesNotMatch(new Regex("\"base:[a-z0-9_]+\""), code);
    }
}
