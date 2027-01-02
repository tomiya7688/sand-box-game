namespace SandBox.Core;

/// <summary>
/// mod 読み込み中の警告を集めるレポート。
/// 同じ文の警告は 1 行にまとめ（「（同じ警告 N 件）」を付ける）、一覧は <see cref="MaxWarnings"/> 行までにする。
/// 上限を超えた分は数えるだけで、最後に「ほか N 件の警告は省略した」の 1 行を出す（#169）。
/// </summary>
public class LoadReport
{
    /// <summary>一覧に出す異なる警告の上限（行数）。不正なファイルが大量にあっても、警告の表示と GD.PushWarning の件数を抑える。</summary>
    public const int MaxWarnings = 200;

    private readonly List<string> _lines = new();
    private readonly List<int> _counts = new();
    private readonly Dictionary<string, int> _index = new(StringComparer.Ordinal);
    private int _omitted;

    /// <summary>集めた警告の一覧（重複はまとめ、上限を超えた分は省略の 1 行にする）。</summary>
    public IReadOnlyList<string> Warnings
    {
        get
        {
            var result = new List<string>(_lines.Count + 1);
            for (int i = 0; i < _lines.Count; i++)
                result.Add(_counts[i] > 1 ? $"{_lines[i]}（同じ警告 {_counts[i]} 件）" : _lines[i]);
            if (_omitted > 0)
                result.Add($"ほか {_omitted} 件の警告は省略した（一覧は {MaxWarnings} 件まで）");
            return result;
        }
    }

    /// <summary>省略されずに一覧へ入った、異なる警告の行数。</summary>
    public int DistinctCount => _lines.Count;

    /// <summary>上限を超えて省略された警告の件数。</summary>
    public int OmittedCount => _omitted;

    public void Warn(string message)
    {
        if (_index.TryGetValue(message, out int i)) { _counts[i]++; return; }
        if (_lines.Count >= MaxWarnings) { _omitted++; return; }
        _index[message] = _lines.Count;
        _lines.Add(message);
        _counts.Add(1);
    }
}
