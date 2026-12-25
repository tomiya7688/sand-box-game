using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 設定と世界情報の入力の不具合（再現テスト）。直すまで落ちる。src/ は変更しない。
public class InputBugHuntTests
{
    // 1 件ごとに専用のフォルダを作り、テスト後に丸ごと消す（退避ファイルも同じフォルダに残るため）
    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_bughunt_" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static WorldInfoLoadResult LoadWorldJson(string json, out string dir)
    {
        dir = NewDir();
        var path = Path.Combine(dir, "world.json");
        File.WriteAllText(path, json);
        return WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));
    }

    // 負の Seed が long の範囲外（-2^63 - 1）のとき、読めないものとして扱わず、黙って long.MinValue に変えて Ok で読む
    [Fact]
    public void WorldJson_SeedBelowLongMin_IsUnreadable_NotSilentlyClamped()
    {
        var r = LoadWorldJson("{\"Seed\":-9223372036854775809,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}", out var dir);
        try
        {
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        }
        finally { Directory.Delete(dir, true); }
    }

    // 整数値の小数 Seed（9007199254740993.0）は double で丸まり、黙って 9007199254740992 になって Ok で読まれる
    [Fact]
    public void WorldJson_SeedDecimalNotRepresentable_IsNotSilentlyRounded()
    {
        var r = LoadWorldJson("{\"Seed\":9007199254740993.0,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}", out var dir);
        try
        {
            Assert.True(r.Status == WorldInfoLoadStatus.Unreadable || r.Info!.Seed == 9007199254740993L,
                $"Seed が黙って {r.Info?.Seed} に丸められた（status={r.Status}）");
        }
        finally { Directory.Delete(dir, true); }
    }

    // graphics.json に preset が 2 つあるとき、先のキー（Ultra）を黙って無視し、警告も出さずに High で Ok になる。
    // 後のキーだけ不正なら ValueRejected になるので、結果がキーの順番で変わる。重複は警告すべき。
    [Fact]
    public void GraphicsJson_DuplicatePresetKey_WarnsInsteadOfSilentlyUsingFirst()
    {
        var dir = NewDir();
        try
        {
            var path = Path.Combine(dir, "graphics.json");
            File.WriteAllText(path, "{\"version\":1,\"preset\":\"Ultra\",\"preset\":\"High\"}");
            var r = GraphicsSettingsStore.Load(path);
            Assert.NotEmpty(r.Warnings);
        }
        finally { Directory.Delete(dir, true); }
    }
}
