using Xunit;

namespace Core.Tests;

// Main.cs は Godot に依存して実行できないため、持ち物の保存の配線はソースの文で確かめる（Main 自体は実行しない）。
// world.json の Inventory は、読んだ値を PlayerState に渡すだけでは次の保存で消える。保存時にも持ち物を渡す必要がある。
public class MainSaveInventoryWiringTests
{
    private static string MainSourceRaw()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "src", "Godot", "Main.cs"));
    }

    [Fact]
    public void Main_KeepsThePlayerStateThatHoldsTheInventory()
    {
        var source = MainSaveGateWiringTests.Code(MainSourceRaw());

        // 読み込んだ持ち物を持つ PlayerState を、フィールドに残す（保存時に参照するため）
        Assert.Matches(@"_playerState\s*=\s*new PlayerState\(", source);
        Assert.Matches(@"_player\.Setup\([^;]*_playerState\b[^;]*\)\s*;", source);
    }

    [Fact]
    public void SaveWorldInfo_CarriesThePlayersInventory()
    {
        var source = MainSaveGateWiringTests.Code(MainSourceRaw());

        int start = source.IndexOf("private WorldInfoSaveOutcome SaveWorldInfo(", StringComparison.Ordinal);
        Assert.True(start >= 0, "Main.SaveWorldInfo が見つからない");
        // 保存する WorldInfo に Inventory を渡す。渡さないと、読んだ持ち物が world.json から消える
        Assert.Matches(@"new WorldInfo\([^;]*\bInventory:\s*_playerState\?\.Inventory", source[start..]);
    }
}
