namespace SandBox.Core;

/// <summary>16x256x16 のブロックデータを保持するチャンク。</summary>
public sealed class Chunk
{
    public const int SizeXZ = 16;
    public const int Height = 256;

    private readonly ushort[] _blocks = new ushort[SizeXZ * Height * SizeXZ];

    public Chunk(ChunkPos pos)
    {
        Pos = pos;
        // 新規チャンクは再メッシュの対象とする。
        // 保存は不要（生成は決定論的で、ファイルが無くても同じ内容を作り直せる）。
        // SaveDirty を true にするのは World.SetBlock による編集だけ（R37）
        MeshDirty = true;
        SaveDirty = false;
    }

    public ChunkPos Pos { get; }

    /// <summary>ライフサイクル状態（参考情報。挙動はフラグで決まる）。</summary>
    public ChunkState State { get; set; } = ChunkState.Generated;

    public bool MeshDirty { get; set; }
    public bool SaveDirty { get; set; }

    /// <summary>ブロックごとの動きの状態。キーはブロック配列と同じチャンク内インデックス。</summary>
    public IDictionary<int, BlockBehaviorState> BehaviorStates { get; } = new Dictionary<int, BlockBehaviorState>();

    private static int Index(int lx, int y, int lz)
    {
        if ((uint)lx >= SizeXZ) throw new ArgumentOutOfRangeException(nameof(lx));
        if ((uint)y >= Height) throw new ArgumentOutOfRangeException(nameof(y));
        if ((uint)lz >= SizeXZ) throw new ArgumentOutOfRangeException(nameof(lz));
        return (y * SizeXZ + lz) * SizeXZ + lx;
    }

    /// <summary>その位置の動きの状態を消す。</summary>
    public void ClearBehaviorState(int lx, int y, int lz) => BehaviorStates.Remove(Index(lx, y, lz));

    public ushort Get(int lx, int y, int lz) => _blocks[Index(lx, y, lz)];

    /// <summary>ブロックを書き込む。ダーティフラグは呼び出し側（World）が管理する。</summary>
    public void Set(int lx, int y, int lz, ushort id) => _blocks[Index(lx, y, lz)] = id;

    /// <summary>動きの状態を取得する。保存されていなければ null。</summary>
    public BlockBehaviorState? GetBehaviorState(int lx, int y, int lz)
        => BehaviorStates.TryGetValue(Index(lx, y, lz), out var s) ? s : null;

    /// <summary>動きの状態を書き込む。ブロックIDは変更しない。保存対象なので SaveDirty を立てる。</summary>
    public void SetBehaviorState(int lx, int y, int lz, BlockBehaviorState state)
    {
        BehaviorStates[Index(lx, y, lz)] = state;
        SaveDirty = true;
    }
}
