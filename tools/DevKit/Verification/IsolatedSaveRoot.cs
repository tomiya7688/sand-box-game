namespace SandBox.Core;

/// <summary>隔離モード（確認用の起動）の保存先を決める。実データ（user:// の world）には触れさせない。</summary>
public static class IsolatedSaveRoot
{
    /// <summary>一時フォルダの下に作る、隔離用の親フォルダ名。</summary>
    public const string FolderName = "sandbox-devkit-isolated";

    /// <summary>隔離モードの保存先を返す。一時フォルダの下に実行ごとの専用フォルダを作る。</summary>
    public static string Choose(string tempDir, string runId)
    {
        return System.IO.Path.Combine(tempDir, FolderName, runId);
    }
}
