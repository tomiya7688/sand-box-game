namespace SandBox.Core;

/// <summary>画面に出す数値の 1 行。定義の ID の順に「名前 現在値/最大」を並べる。定義が無ければ空文字。</summary>
public static class StatText
{
    /// <summary>死亡中に末尾へ足す文。</summary>
    public const string DeadSuffix = "（倒れた。まもなく復帰）";

    public static string Line(PlayerState player)
    {
        var line = string.Join("  ", player.DefinedStats.Select(s => $"{s.Def.Label ?? s.Def.Id} {s.Value}/{s.Def.Max}"));
        return line.Length > 0 && player.IsDead ? line + DeadSuffix : line;
    }
}
