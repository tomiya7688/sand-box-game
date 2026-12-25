namespace SandBox.Core;

/// <summary>保存先の組。World は world フォルダの親、Art は絵の保存先、Fallback は絵を保存できないときの退避先。</summary>
public sealed record SaveRoots(string World, string Art, string Fallback);

/// <summary>保存先を決める。隔離モードでは実データに触れさせない。</summary>
public static class IsolatedSaveRoots
{
    /// <summary>隔離モードなら 3 つとも一時フォルダ（tempRoot）。通常時は real をそのまま返す。</summary>
    public static SaveRoots Resolve(bool isolated, string? tempRoot, SaveRoots real)
    {
        if (!isolated) return real;
        // 隔離モードで保存先が無いのは起動の設定の誤り。実データへ黙って落とさず、ここで止める。
        if (string.IsNullOrWhiteSpace(tempRoot))
        {
            throw new InvalidOperationException("隔離モードでは保存先の一時フォルダが必要です（隔離モードの起動設定を確認してください）。");
        }
        return new SaveRoots(tempRoot, tempRoot, tempRoot);
    }
}
