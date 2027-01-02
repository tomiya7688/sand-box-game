using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #511: 読み取り専用の場所への world.json の保存は、失敗として扱う（例外を投げる。設計 §5.1 の「入出力の失敗は例外」）。
// 既存の world.json は変えず、一時ファイル（.tmp）を残さない。呼び出し側の AutosaveRunner が失敗として数える（#172 / #331）。
// Ruling: 読み取り専用は WorldInfoSaveResult(false) ではなく例外のまま。理由: 範囲外などの「書けない値」と違い、
// I/O の失敗は一時的なことがあり、AutosaveRunner の失敗数と警告に既に乗っている。間違っていた場合の費用: 利用者への表示が保存失敗の警告と同じ文言になる程度。
public class Issue511ReadOnlySaveTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "i511-" + Guid.NewGuid().ToString("N"));

    public Issue511ReadOnlySaveTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
                File.SetUnixFileMode(_dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private string WorldJson => Path.Combine(_dir, "world.json");

    private static IEnumerable<string> TempFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.tmp", SearchOption.TopDirectoryOnly);

    // 一時ファイルを作ったあとに書き込みが拒否された状況を、決定的に再現する（権限に依らない）
    [Fact]
    public void WriteRefused_AfterTempCreated_ThrowsAndKeepsWorldJsonAndRemovesTemp()
    {
        var original = "{\"Seed\":7,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100}";
        File.WriteAllText(WorldJson, original);

        var ex = Record.Exception(() => WorldInfoStore.Save(WorldJson, new WorldInfo(7, 1, 2, 3, 100),
            _ => throw new UnauthorizedAccessException("読み取り専用（テスト）")));

        Assert.IsType<UnauthorizedAccessException>(ex);
        Assert.Equal(original, File.ReadAllText(WorldJson));
        Assert.Empty(TempFiles(_dir));
    }

    // 実際に読み取り専用のディレクトリへ保存する。root で実行すると権限が効かないので、その場合は試験をしない
    [Fact]
    public void ReadOnlyDirectory_SaveFails_WorldJsonUnchanged_NoTempLeft()
    {
        if (!(OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())) return;

        var original = "{\"Seed\":7,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100}";
        File.WriteAllText(WorldJson, original);
        File.SetUnixFileMode(_dir, UnixFileMode.UserRead | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

        // 権限が効かない（root など）環境では、読み取り専用の前提が成り立たないので、この試験は行わない
        if (CanWriteIn(_dir)) return;

        var ex = Record.Exception(() => WorldInfoStore.Save(WorldJson, new WorldInfo(7, 1, 2, 3, 100)));

        Assert.True(ex is UnauthorizedAccessException or IOException, $"期待した例外ではありません: {ex?.GetType().FullName}");
        Assert.Equal(original, File.ReadAllText(WorldJson));
        Assert.Empty(TempFiles(_dir));
    }

    private static bool CanWriteIn(string dir)
    {
        var probe = Path.Combine(dir, "probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (File.Create(probe)) { }
            File.Delete(probe);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }
}
