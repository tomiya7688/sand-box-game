using System.IO;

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
}
