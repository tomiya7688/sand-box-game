namespace SandBox.Core;

/// <summary>保存先の組。World は world フォルダの親、Art は絵の保存先、Fallback は絵を保存できないときの退避先。</summary>
public sealed record SaveRoots(string World, string Art, string Fallback);

/// <summary>保存先を決める。隔離モードでは実データに触れさせない。</summary>
public static class IsolatedSaveRoots
{
    /// <summary>隔離モードなら 3 つとも一時フォルダ（tempRoot）。通常時は real をそのまま返す。</summary>
    /// <param name="explicitArtDir">隔離モードでも、絵の保存先を明示した場合（SANDBOX_ART_DIR。台本の expect_files が読む）だけ、その場所へ保存する（#452）。</param>
    public static SaveRoots Resolve(bool isolated, string? tempRoot, SaveRoots real, string? explicitArtDir = null)
    {
        if (!isolated) return real;
        // 隔離モードで保存先が無いのは起動の設定の誤り。実データへ黙って落とさず、ここで止める。
        if (string.IsNullOrWhiteSpace(tempRoot))
        {
            throw new InvalidOperationException("隔離モードでは保存先の一時フォルダが必要です（隔離モードの起動設定を確認してください）。");
        }
        // 絵の保存先を明示したときは、その場所へ保存する（退避先は一時フォルダのまま）。
        // 明示が無ければ、絵も一時フォルダへ行く（実データの mods/ には触れない）。
        var art = string.IsNullOrWhiteSpace(explicitArtDir) ? tempRoot : explicitArtDir;
        return new SaveRoots(tempRoot, art, tempRoot);
    }
}
