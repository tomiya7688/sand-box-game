using System.IO;
using SandBox.Core;

namespace ModCheck;

/// <summary>mods フォルダを読み、警告を表示する。警告が無ければ 0、あれば 1、引数の誤りは 2 を返す。</summary>
public static class ModCheckRunner
{
    public static int Run(string[] args, TextWriter output)
    {
        if (args.Length != 1)
        {
            output.WriteLine("使い方: ModCheck <mods フォルダ>");
            return 2;
        }

        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry());
        loader.LoadMods(args[0]);

        if (report.Warnings.Count == 0)
        {
            output.WriteLine("問題はありません");
            return 0;
        }

        foreach (var warning in report.Warnings)
            output.WriteLine($"警告: {warning}");
        output.WriteLine($"警告 {report.Warnings.Count} 件");
        return 1;
    }
}
