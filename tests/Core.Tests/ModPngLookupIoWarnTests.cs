using System.Collections.Generic;
using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #373: textures フォルダを読めないとき、絵が黙って見つからなくならず警告が出る。
public class ModPngLookupIoWarnTests
{
    private static string Dir => Path.Combine(Path.GetTempPath(), "sbg-png-" + System.Guid.NewGuid().ToString("N"));

    [Fact]
    public void ListingFailure_ReturnsNull_AndWarns()
    {
        string dir = Dir;
        Directory.CreateDirectory(dir);
        try
        {
            var warnings = new List<string>();
            string? found = ModLoader.FindPngIn(dir, "dirt",
                _ => throw new UnauthorizedAccessException("denied"),
                warnings.Add);

            Assert.Null(found);
            Assert.Single(warnings);
            Assert.Contains(dir, warnings[0]);
            Assert.Contains("dirt", warnings[0]);
            Assert.Contains("denied", warnings[0]);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void MissingFolder_ReturnsNull_WithoutWarning()
    {
        var warnings = new List<string>();
        Assert.Null(ModLoader.FindPngIn(Path.Combine(Path.GetTempPath(), "sbg-missing-" + System.Guid.NewGuid().ToString("N")), "dirt", d => new[] { "x" }, warnings.Add));
        Assert.Empty(warnings);
    }

    [Fact]
    public void ExactName_WinsOver_UpperCaseExtension()
    {
        string dir = Dir;
        Directory.CreateDirectory(dir);
        try
        {
            string upper = Path.Combine(dir, "dirt.PNG");
            string exact = Path.Combine(dir, "dirt.png");
            var warnings = new List<string>();
            Assert.Equal(exact, ModLoader.FindPngIn(dir, "dirt", _ => new[] { upper, exact }, warnings.Add));
            Assert.Equal(upper, ModLoader.FindPngIn(dir, "dirt", _ => new[] { upper }, warnings.Add));
            Assert.Empty(warnings);
        }
        finally { Directory.Delete(dir, true); }
    }
}
