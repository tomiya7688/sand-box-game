using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #164 / 残り: graphics.json・構造物・world.json の保存は、一時ファイルへ書き切ってから置き換える。
// 読み込みで一時的に読めなかったファイルは退避せず残す（#164）。異常終了で残った古い一時ファイルは次の保存で消す。
public class SaveReplaceDurabilityTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sdur-" + Guid.NewGuid().ToString("N"));

    public SaveReplaceDurabilityTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private string Graphics => Path.Combine(_dir, "graphics.json");

    // 32 桁の 16 進の一時ファイル名（異常終了で残ったもの）を作る。書き込み時刻を古くして「古い」ものにする
    private string MakeStaleTemp(string target, DateTime written)
    {
        var tmp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tmp, "partial");
        File.SetLastWriteTimeUtc(tmp, written);
        return tmp;
    }

    [Fact]
    public void GraphicsSave_Success_LeavesNoTempFile()
    {
        GraphicsSettingsStore.Save(Graphics, GraphicsPresetId.High);
        Assert.Equal(GraphicsPresetId.High, GraphicsSettingsStore.Load(Graphics).Preset);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void GraphicsSave_RemovesOldStaleTempButKeepsRecentOne()
    {
        var old = MakeStaleTemp(Graphics, DateTime.UtcNow.AddHours(-1));
        var recent = MakeStaleTemp(Graphics, DateTime.UtcNow);

        GraphicsSettingsStore.Save(Graphics, GraphicsPresetId.Low);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
    }

    [Fact]
    public void GraphicsLoad_LockedFile_IsReadFailed_KeptAndNotMovedAside()
    {
        File.WriteAllText(Graphics, "{\"version\":1,\"preset\":\"High\"}");

        GraphicsSettingsLoadResult r;
        using (new FileStream(Graphics, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            r = GraphicsSettingsStore.Load(Graphics, new DateTime(2026, 1, 2, 3, 4, 5));
        }

        Assert.Equal(GraphicsSettingsLoadStatus.ReadFailed, r.Status);
        Assert.Equal(GraphicsPresets.Default, r.Preset);
        Assert.Null(r.BackupPath);
        Assert.True(File.Exists(Graphics));
        Assert.Empty(Directory.GetFiles(_dir, "graphics.json.corrupt-*"));
        Assert.Contains(r.Warnings, w => w.Contains("ファイルは残します"));
    }

    [Fact]
    public void GraphicsSave_InvalidPath_ThrowsIOExceptionNotArgumentException()
    {
        // OS で使えない文字（NUL）を含む保存先。ArgumentException ではなく I/O の例外として投げる（#164）
        var bad = Path.Combine(_dir, "bad\0name", "graphics.json");
        var ex = Assert.Throws<IOException>(() => GraphicsSettingsStore.Save(bad, GraphicsPresetId.Low));
        Assert.IsType<ArgumentException>(ex.InnerException);
    }

    [Fact]
    public void StructureSave_Success_LeavesOnlyTheJsonFile()
    {
        var store = new StructureStore(_dir);
        var template = StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null));
        var path = store.Save("hut", template);

        Assert.True(File.Exists(path));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void StructureSave_RemovesOldStaleTempOfSameName()
    {
        var target = Path.Combine(_dir, "hut.json");
        var old = MakeStaleTemp(target, DateTime.UtcNow.AddHours(-1));
        var template = StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null));

        new StructureStore(_dir).Save("hut", template);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(target));
    }

    [Fact]
    public void Replace_FailureBeforeMove_KeepsExistingFileAndRemovesTemp()
    {
        var target = Path.Combine(_dir, "hut.json");
        File.WriteAllText(target, "original");

        Assert.Throws<InvalidOperationException>(() =>
            DurableFile.Replace(target, "new"u8.ToArray(), _ => throw new InvalidOperationException("disk full")));

        Assert.Equal("original", File.ReadAllText(target));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void RemoveStaleTemps_DoesNotTouchUnrelatedFiles()
    {
        var target = Path.Combine(_dir, "hut.json");
        var other = Path.Combine(_dir, "other.json.tmp");
        File.WriteAllText(other, "x");
        File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddHours(-1));
        var oldOfOtherName = MakeStaleTemp(Path.Combine(_dir, "other.json"), DateTime.UtcNow.AddHours(-1));

        DurableFile.RemoveStaleTemps(target);

        Assert.True(File.Exists(other));
        Assert.True(File.Exists(oldOfOtherName));
    }
}
