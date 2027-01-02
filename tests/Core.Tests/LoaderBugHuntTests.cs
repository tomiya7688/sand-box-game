using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 読み込みの境界のバグ探し。ここにある失敗は、現在の動作が明らかに誤っていることを示す（再現テスト）。
public class LoaderBugHuntTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "loader_bughunt_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // 一時 mod の blocks フォルダに生のバイト列を 1 ファイル書いて読み込み、レポートを返す
    private LoadReport LoadRawBlock(byte[] bytes)
    {
        var dir = Path.Combine(_tmp, "x", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "a.json"), bytes);
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report).LoadMods(_tmp);
        return report;
    }

    // UTF-8 として不正なバイト列を name の値に入れる。
    // 0xFF は UTF-8 のどこにも現れない。0x90 0xCE は Shift_JIS の「石」で、UTF-8 では継続バイトが単独で現れるため不正。
    public static TheoryData<string, byte[]> InvalidUtf8Names => new()
    {
        { "0xFF", new byte[] { 0xFF } },
        { "Shift_JIS の 石", new byte[] { 0x90, 0xCE } },
    };

    [Theory]
    [MemberData(nameof(InvalidUtf8Names))]
    public void InvalidUtf8InBlockName_IsNotSilentlyReplaced(string _, byte[] badBytes)
    {
        // 不正なバイトを黙って U+FFFD に置き換えて読むと、利用者の表示名が書き換わっても何も伝わらない。
        // 読み込みは警告を 1 件以上残すこと。
        var prefix = Encoding.UTF8.GetBytes("{\"id\":\"x:a\",\"color\":[1,2,3],\"name\":\"");
        var suffix = Encoding.UTF8.GetBytes("\"}");
        var bytes = prefix.Concat(badBytes).Concat(suffix).ToArray();

        var report = LoadRawBlock(bytes);

        Assert.NotEmpty(report.Warnings);
    }
}
