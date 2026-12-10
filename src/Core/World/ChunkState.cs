namespace SandBox.Core;

/// <summary>チャンクのライフサイクル状態。挙動の根拠は Chunk の MeshDirty / SaveDirty フラグ。</summary>
public enum ChunkState
{
    /// <summary>未生成。</summary>
    Empty,
    /// <summary>生成済み。</summary>
    Generated,
    /// <summary>メッシュの再構築が必要。</summary>
    MeshDirty,
    /// <summary>保存が必要。</summary>
    SaveDirty,
    /// <summary>変更なし。</summary>
    Clean,
}
