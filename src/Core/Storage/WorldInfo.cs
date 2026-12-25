using System.Text.Json.Serialization;

namespace SandBox.Core;

/// <summary>
/// ワールド全体の保存情報。チャンク以外で再開に必要な最小限の値。
/// Generator は任意項目（省略時は null）。未知の名前は起動時に警告し、flat で起動する（world.json は書き換えない）。
/// </summary>
public sealed record WorldInfo(long Seed, double PlayerX, double PlayerY, double PlayerZ, long TickCount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Generator = null);
