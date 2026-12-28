namespace SandBox.Core;

/// <summary>
/// チャンクが、保存形式で表せない内容を含むため保存を拒否された（#445, #491）。
/// 想定内の失敗（ディスクの I/O とは別）。ChunkManager はこれを、そのチャンクの保存失敗として扱う。
/// </summary>
public sealed class ChunkNotSavableException : Exception
{
    public ChunkNotSavableException(string message) : base(message) { }
}
