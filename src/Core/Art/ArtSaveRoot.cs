namespace SandBox.Core.Art;

/// <summary>アートの保存先のルートを決める。隔離モードでは実データ（res://）に触れさせない。</summary>
public static class ArtSaveRoot
{
    /// <summary>
    /// 隔離モードなら世界の保存と同じ一時フォルダ（isolatedRoot）を返す。
    /// 通常時は realRoot（null なら呼び出し側が res:// の実パスを使う）を返す。
    /// </summary>
    public static string? Choose(bool isolated, string? isolatedRoot, string? realRoot)
    {
        if (!isolated) return realRoot;
        // 隔離モードで保存先が無いのは起動の設定の誤り。実データへ黙って落とさず、ここで止める。
        if (string.IsNullOrWhiteSpace(isolatedRoot))
        {
            throw new ArgumentException("隔離モードでは保存先の一時フォルダが必要", nameof(isolatedRoot));
        }
        return isolatedRoot;
    }
}
