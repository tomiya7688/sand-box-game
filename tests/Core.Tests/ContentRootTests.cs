using SandBox.Core;

namespace Core.Tests;

// #532: 出力した実行ファイルでは res:// の中身を System.IO で読めないので、mods は実行ファイルの横に置く。
public class ContentRootTests
{
    private static string P(params string[] parts) => Path.GetFullPath(Path.Combine(parts));

    [Fact]
    public void Editor_UsesProjectRoot()
    {
        Assert.Equal("/project/", ContentRoot.Resolve(isExported: false, isMacOS: false, "/usr/bin/godot", "/project/"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Exported_UsesFolderNextToExecutable_OrBundleResources(bool isMacOS)
    {
        var exe = P("game", "Contents", "MacOS", "SandBoxGame");
        var expected = isMacOS ? P("game", "Contents", "Resources") : P("game", "Contents", "MacOS");

        Assert.Equal(expected, ContentRoot.Resolve(isExported: true, isMacOS, exe, ""));
    }
}
