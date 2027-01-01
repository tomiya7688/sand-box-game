using System.IO;
using SandBox.Core;

namespace SandBox.Core.Tests;

public class DevEntryIsolatedSaveTests
{
    [Fact]
    public void Isolated_SaveRoot_IsUnderTempFolder()
    {
        var temp = Path.Combine(Path.GetTempPath(), "devkit-test-temp");

        var root = IsolatedSaveRoot.Choose(temp, "run-1");

        var fullRoot = Path.GetFullPath(root);
        var fullTemp = Path.GetFullPath(temp) + Path.DirectorySeparatorChar;
        Assert.StartsWith(fullTemp, fullRoot);
    }

    [Fact]
    public void Isolated_SaveRoot_DiffersPerRun()
    {
        var temp = Path.Combine(Path.GetTempPath(), "devkit-test-temp");

        var a = IsolatedSaveRoot.Choose(temp, "run-a");
        var b = IsolatedSaveRoot.Choose(temp, "run-b");

        Assert.NotEqual(Path.GetFullPath(a), Path.GetFullPath(b));
    }

    private static readonly SaveRoots Real = new("/real/user", "/real/project", "/real/user/art");

    [Fact]
    public void Resolve_NotIsolated_UsesRealRoots()
    {
        var roots = IsolatedSaveRoots.Resolve(isolated: false, tempRoot: "/tmp/isolated", Real);

        Assert.Equal(Real, roots);
    }

    [Fact]
    public void Resolve_Isolated_UsesTempRootForWorldArtAndFallback()
    {
        var temp = Path.Combine(Path.GetTempPath(), "devkit-test-temp", "run-art");

        var roots = IsolatedSaveRoots.Resolve(isolated: true, tempRoot: temp, Real);

        Assert.Equal(new SaveRoots(temp, temp, temp), roots);
    }

    [Fact]
    public void Resolve_Isolated_WithExplicitArtDir_SavesArtThereAndWorldStaysTemp()
    {
        // SANDBOX_ART_DIR を明示したときは、隔離モードでも絵はその場所へ行く（#452: 台本の expect_files が読む）。
        // 世界と退避先は一時フォルダのまま。
        var temp = Path.Combine(Path.GetTempPath(), "devkit-test-temp", "run-art-explicit");
        var artDir = Path.Combine(Path.GetTempPath(), "devkit-test-art");

        var roots = IsolatedSaveRoots.Resolve(isolated: true, tempRoot: temp, Real, explicitArtDir: artDir);

        Assert.Equal(new SaveRoots(temp, artDir, temp), roots);
    }

    [Fact]
    public void Resolve_Isolated_BlankExplicitArtDir_FallsBackToTemp()
    {
        var temp = Path.Combine(Path.GetTempPath(), "devkit-test-temp", "run-art-blank");

        var roots = IsolatedSaveRoots.Resolve(isolated: true, tempRoot: temp, Real, explicitArtDir: " ");

        Assert.Equal(new SaveRoots(temp, temp, temp), roots);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Resolve_IsolatedWithoutTempRoot_ThrowsInvalidOperationWithClearMessage(string? temp)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => IsolatedSaveRoots.Resolve(isolated: true, temp, Real));

        Assert.Contains("一時フォルダ", ex.Message);
        Assert.Contains("隔離モード", ex.Message);
    }
}
