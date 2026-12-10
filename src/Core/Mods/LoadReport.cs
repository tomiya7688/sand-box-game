namespace SandBox.Core;

/// <summary>mod 読込中の警告を集めるレポート。</summary>
public class LoadReport
{
    private readonly List<string> _warnings = new();

    public IReadOnlyList<string> Warnings => _warnings;

    public void Warn(string message) => _warnings.Add(message);
}
