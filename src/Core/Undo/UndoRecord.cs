namespace SandBox.Core;

/// <summary>1 セルの変更。Before は変更前、After は変更後の値（取り消しの確認に使う）。向き無しの形は null。BeforeState は変更前の動きの状態（動きの無いブロックは null）。</summary>
public readonly record struct CellChange(
    WorldPos Pos,
    ushort BeforeId,
    Facing? BeforeFacing,
    ushort AfterId,
    Facing? AfterFacing,
    BlockBehaviorState? BeforeState = null);

/// <summary>1 回のプレイヤー操作にあたる記録の単位。説明文は表示用。</summary>
public sealed record UndoRecord(string Description, IReadOnlyList<CellChange> Changes);
