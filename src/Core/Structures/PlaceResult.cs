namespace SandBox.Core;

public enum PlaceReason { Ok, TooLarge, UnknownBlock, OutOfHeight, ChunkNotLoaded, Blocked, InvalidFacing, Overflow }

/// <summary>Ok のとき PlacedCount が置いた数。拒否のとき FirstPos と BlockName が最初に失敗したセル、FailedCount がその項目で失敗した総数。</summary>
public sealed record PlaceResult(PlaceReason Reason, int PlacedCount, WorldPos? FirstPos, string? BlockName, int FailedCount)
{
    public bool IsOk => Reason == PlaceReason.Ok;

    /// <summary>HUD とログ用の日本語 1 行。例: 「置けません: (10, 9, 11) に base:stone があります」</summary>
    public string Describe()
    {
        var at = FirstPos is { } p ? $"({p.X}, {p.Y}, {p.Z})" : "";
        var more = FailedCount > 1 ? $"（ほか {FailedCount - 1} 件）" : "";
        return Reason switch
        {
            PlaceReason.Ok => $"{PlacedCount} 個のブロックを置きました",
            PlaceReason.TooLarge => "置けません: 構造物が大きすぎます",
            PlaceReason.UnknownBlock => $"置けません: 未登録のブロック {BlockName} があります{more}",
            PlaceReason.OutOfHeight => $"置けません: {at} が高さの範囲外です{more}",
            PlaceReason.ChunkNotLoaded => $"置けません: {at} のチャンクが読み込まれていません{more}",
            PlaceReason.Blocked => $"置けません: {at} に {BlockName} があります{more}",
            PlaceReason.InvalidFacing => $"置けません: {at} の向きが範囲外です{more}",
            PlaceReason.Overflow => "置けません: 座標が整数の範囲を超えます",
            _ => "置けません",
        };
    }
}
