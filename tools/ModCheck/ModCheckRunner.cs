using System.IO;
using SandBox.Core;

namespace ModCheck;

/// <summary>
/// mods フォルダを読み、警告を表示する。警告が無ければ 0、あれば 1、引数の誤り（存在しないフォルダを含む）は 2 を返す。
/// "new" で MOD の雛形を作る（ModScaffold、#232）。
/// </summary>
public static class ModCheckRunner
{
    public static int Run(string[] args, TextWriter output)
    {
        if (args.Length >= 1 && args[0] == "new")
            return ModScaffold.Run(args.Skip(1).ToArray(), output);

        if (args.Length != 1)
        {
            output.WriteLine("使い方: ModCheck <mods フォルダ>");
            output.WriteLine("        ModCheck new <名前> [--from <名前空間:ID>] [出力先=mods]");
            return 2;
        }

        return Check(args[0], output);
    }

    /// <summary>mods フォルダを読んで警告を表示する。警告が無ければ 0、あれば 1。</summary>
    public static int Check(string modsRoot, TextWriter output)
    {
        // 存在しないフォルダは引数の誤り（2）。読めない・中身が無い場合の警告（1）と区別する（#203）。
        if (!Directory.Exists(modsRoot))
        {
            output.WriteLine($"mods フォルダがありません: {modsRoot}");
            return 2;
        }

        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry());
        loader.LoadMods(modsRoot);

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
