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
    /// <summary>ReadOnly のチャンクは保存しないので、true にはならない。</summary>
    public bool SaveDirty
    {
        get => _saveDirty;
        set => _saveDirty = value && !ReadOnly;
    }

    private bool _saveDirty;

    /// <summary>
    /// ファイルを読めず、代わりに生成地形を入れたチャンク。編集を拒否し、保存もしない
    /// （保存すると、読めなかったプレイヤーのデータが生成地形に置き換わるため。#143）。
    /// </summary>
    public bool ReadOnly { get; internal set; }

    /// <summary>ブロック・状態・向きが変わった位置（チャンク内インデックス）を World に知らせる。World に入っている間だけ付く。</summary>
    internal Action<Chunk, int>? Changed;

    /// <summary>右クリックの記録など、そのマス自身だけに関係する状態の変化を知らせる。</summary>
    internal Action<Chunk, int>? SelfChanged;

    /// <summary>ブロックごとの動きの状態。キーはブロック配列と同じチャンク内インデックス。</summary>
    public IDictionary<int, BlockBehaviorState> BehaviorStates { get; } = new Dictionary<int, BlockBehaviorState>();

    /// <summary>向きを持つブロックの向き。疎に持ち、キーはブロック配列と同じチャンク内インデックス。</summary>
    public IDictionary<int, Facing> Facings { get; } = new Dictionary<int, Facing>();

    private static int Index(int lx, int y, int lz)
    {
        if ((uint)lx >= SizeXZ) throw new ArgumentOutOfRangeException(nameof(lx));
        if ((uint)y >= Height) throw new ArgumentOutOfRangeException(nameof(y));
        if ((uint)lz >= SizeXZ) throw new ArgumentOutOfRangeException(nameof(lz));
        return (y * SizeXZ + lz) * SizeXZ + lx;
    }

    /// <summary>その位置の動きの状態を消す。消したものがあれば保存対象なので SaveDirty を立てる。</summary>
    public void ClearBehaviorState(int lx, int y, int lz)
    {
        int idx = Index(lx, y, lz);
        if (!BehaviorStates.Remove(idx)) return;
        SaveDirty = true;
        Changed?.Invoke(this, idx);
    }

    public ushort Get(int lx, int y, int lz) => _blocks[Index(lx, y, lz)];

    /// <summary>
    /// 読み込み時に名前が未登録で Air になったセルの、元のブロック名（キーはチャンク内インデックス）。
    /// 保存で Air に置き換えないため、保存時はこの名前を書き戻す。Set で書き換えたセルは消す。
    /// </summary>
    internal IDictionary<int, string> UnknownNames { get; } = new Dictionary<int, string>();

    /// <summary>ブロックを書き込む。ダーティフラグは呼び出し側（World）が管理する。</summary>
    public void Set(int lx, int y, int lz, ushort id)
    {
        int idx = Index(lx, y, lz);
        _blocks[idx] = id;
        if (UnknownNames.Count > 0) UnknownNames.Remove(idx);
        Changed?.Invoke(this, idx);
    }

    /// <summary>動きの状態を取得する。保存されていなければ null。</summary>
    public BlockBehaviorState? GetBehaviorState(int lx, int y, int lz)
        => BehaviorStates.TryGetValue(Index(lx, y, lz), out var s) ? s : null;

    /// <summary>動きの状態を書き込む。ブロックIDは変更しない。保存対象なので SaveDirty を立てる。</summary>
    public void SetBehaviorState(int lx, int y, int lz, BlockBehaviorState state)
    {
        int idx = Index(lx, y, lz);
        bool had = BehaviorStates.TryGetValue(idx, out var old);
        BehaviorStates[idx] = state;
        SaveDirty = true;
        // 隣が読むのは状態の名前だけ（出力する信号も状態で決まる）。経過や受信信号の変化では隣を起こさない
        if (!had || old.CurrentState != state.CurrentState) Changed?.Invoke(this, idx);
        else if (old.InteractPending != state.InteractPending) SelfChanged?.Invoke(this, idx);
    }

    /// <summary>
    /// 読み込み・生成で決まる初期の動きの状態を入れる。SaveDirty は変えない（同じ内容を読み込みのたびに作り直せるので、保存しなくてよい）。
    /// 生成しただけの新しいワールドのチャンクが全部 dirty にならないように、World.RegisterBehaviors だけが使う。
    /// </summary>
    internal void SetInitialBehaviorState(int lx, int y, int lz, BlockBehaviorState state)
        => BehaviorStates[Index(lx, y, lz)] = state;

    /// <summary>向きを取得する。無ければ null。</summary>
    public Facing? GetFacing(int lx, int y, int lz)
        => Facings.TryGetValue(Index(lx, y, lz), out var f) ? f : null;

    /// <summary>向きを書き込む。保存対象なので SaveDirty を立てる。</summary>
    public void SetFacing(int lx, int y, int lz, Facing facing)
    {
        int idx = Index(lx, y, lz);
        Facings[idx] = facing;
        SaveDirty = true;
        Changed?.Invoke(this, idx);
    }

    /// <summary>その位置の向きを消す。</summary>
    public void ClearFacing(int lx, int y, int lz)
    {
        int idx = Index(lx, y, lz);
        if (Facings.Remove(idx)) Changed?.Invoke(this, idx);
    }
}
