namespace SandBox.Core;

/// <summary>確認用モードの引数（--visual-check と --out）。</summary>
public sealed record VisualCheckArgs(string ScenarioPath, string OutDir)
{
    private const string Flag = "--visual-check";
    private const string OutFlag = "--out";
    private const string DefaultOutDir = "tests/visual/out";

    /// <summary>
    /// OS.GetCmdlineUserArgs() の値から確認用の引数を読む。
    /// --visual-check が無ければ通常起動として null を返す（error は ""）。
    /// 台本のパスが無い、未知の引数がある場合は null と理由を返す。
    /// </summary>
    public static VisualCheckArgs? Parse(IReadOnlyList<string> args, out string error)
    {
        error = "";
        if (!args.Contains(Flag)) return null;

        string? scenarioPath = null;
        string? outDir = null;
        for (var i = 0; i < args.Count; i++)
        {
            var a = args[i];
            if (a == Flag)
            {
                if (scenarioPath is not null) { error = $"{Flag} が重複しています"; return null; }
                if (!TryValue(args, i, out scenarioPath, out error)) return null;
                i++;
            }
            else if (a == OutFlag)
            {
                if (outDir is not null) { error = $"{OutFlag} が重複しています"; return null; }
                if (!TryValue(args, i, out outDir, out error)) return null;
                i++;
            }
            else
            {
                error = $"未知の引数です: {a}";
                return null;
            }
        }
        return new VisualCheckArgs(scenarioPath!, outDir ?? DefaultOutDir);
    }

    /// <summary>flag の次の値を取る。無い・空・別のフラグなら error を入れて false を返す。</summary>
    private static bool TryValue(IReadOnlyList<string> args, int flagIndex, out string? value, out string error)
    {
        var flag = args[flagIndex];
        var next = flagIndex + 1;
        if (next >= args.Count || string.IsNullOrWhiteSpace(args[next]) || args[next].StartsWith("--", StringComparison.Ordinal))
        {
            value = null;
            error = flag == Flag ? $"{Flag} の次に台本のパスが必要です" : $"{OutFlag} の次に出力先が必要です";
            return false;
        }
        value = args[next];
        error = "";
        return true;
    }
}
