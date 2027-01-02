using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests;

// 世界の底（y=0）の保護をゲーム本体で有効にしているかを、ソースの文で確かめる（Main と PlayerController は Godot に依存して実行できない）
public class MainFloorWiringTests
{
    private static string SourceRaw(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, relative));
    }

    private static string MainCode() => MainSaveGateWiringTests.Code(SourceRaw(Path.Combine("src", "Godot", "Main.cs")));

    private static string PlayerCode() => MainSaveGateWiringTests.Code(SourceRaw(Path.Combine("src", "Godot", "PlayerController.cs")));

    [Fact]
    public void Main_EnablesFloorProtectionForEveryWorld()
    {
        var source = MainCode();

        // 生成器や読み込みの状態の分岐の外で、ちょうど 1 回だけ有効にする
        Assert.Single(Regex.Matches(source, Regex.Escape("_world.ProtectFloor = true;")));
        int world = source.IndexOf("_world = new World(_registry);", StringComparison.Ordinal);
        int protect = source.IndexOf("_world.ProtectFloor = true;", StringComparison.Ordinal);
        int manager = source.IndexOf("new ChunkManager(", StringComparison.Ordinal);
        Assert.True(world >= 0, "_world = new World(_registry) が見つからない");
        Assert.True(protect > world, "ProtectFloor は World を作った後に有効にする");
        Assert.True(protect < manager, "ProtectFloor は ChunkManager を作る前に有効にする");
    }

    [Fact]
    public void Main_SetsSaveRefusalBeforeCreatingWorld()
    {
        var source = MainCode();

        // 読めないワールドの保存停止は、World を作る前に入れる（順序の固定）
        int refusal = source.IndexOf("_save.SaveRefusedReason = load.ChunkSaveRefusedReason;", StringComparison.Ordinal);
        int world = source.IndexOf("new World(_registry)", StringComparison.Ordinal);
        Assert.True(refusal >= 0, "保存停止の代入が見つからない");
        Assert.True(refusal < world, "SaveRefusedReason は World を作る前に入れる");
    }

    [Fact]
    public void Player_ReportsLockedFloorInsteadOfRecording()
    {
        var source = PlayerCode().Replace("\r\n", "\n");

        int start = source.IndexOf("private void EditBlock(bool place)", StringComparison.Ordinal);
        Assert.True(start >= 0, "EditBlock が見つからない");
        var body = source[start..];
        // Code() は // 以降を読み捨てるので、終わりは次の宣言ではなくメソッドの閉じ括弧（インデント 4 の "}"）で決める
        int close = body.IndexOf("\n    }\n", StringComparison.Ordinal);
        Assert.True(close > 0, "EditBlock の終わり（閉じ括弧）が見つからない");
        body = body[..(close + "\n    }".Length)];

        // 底の判定と理由の文は Core の BlockEditRules（BlockEditRulesTests が動作を確かめる）。EditBlock はその結果に従う
        int decide = body.IndexOf("BlockEditRules.Decide(", StringComparison.Ordinal);
        int record = body.IndexOf("RecordUnit(\"ブロックを壊す\"", StringComparison.Ordinal);
        Assert.True(decide >= 0, "EditBlock が Core の規則を使っていない");
        Assert.True(record >= 0, "ブロックを壊す記録が見つからない");
        Assert.True(decide < record, "判定は壊す記録より前にある");
        Assert.Contains("_showMessage(edit.Message!)", body);

        // 保存の案内はプレイヤーの操作から触らない（案内は Main の UpdateGaveUpLabel と SaveAll が出す）
        Assert.DoesNotMatch(@"\bSaveRefusedReason\b", source);
        Assert.DoesNotMatch(@"\b_gaveUpLabel\b", source);
    }
}
