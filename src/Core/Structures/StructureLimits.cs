namespace SandBox.Core;

/// <summary>構造物テンプレートの大きさの上限。</summary>
public static class StructureLimits
{
    public const int MaxX = 32, MaxY = 16, MaxZ = 32, MaxCells = 4096;

    /// <summary>構造物 .json の上限（バイト）。読む前にこれと比べ、超えたら読まない（#265）。</summary>
    public const long MaxFileBytes = 1024 * 1024;

    /// <summary>ファイルが上限より大きいとき true。サイズを取れなかったときは false（後段の読み込みで失敗として扱う）。</summary>
    public static bool IsFileTooLarge(string path, out long length)
    {
        length = 0;
        try
        {
            length = new FileInfo(path).Length;
            return length > MaxFileBytes;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
