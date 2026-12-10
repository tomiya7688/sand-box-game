using System.Globalization;
using System.Text.Json;

namespace SandBox.Core;

/// <summary>world.json の読込結果の種類。</summary>
public enum WorldInfoLoadStatus
{
    /// <summary>ファイルが無い（新規ワールド）。</summary>
    Missing,
    /// <summary>正常に読み込めた。</summary>
    Ok,
    /// <summary>ファイルはあるが、読めない・壊れている。</summary>
    Unreadable,
}

/// <summary>
/// world.json の読込結果。Info は Status が Ok のときだけ非 null。
/// BackupPath は Unreadable のとき、元のファイルを退避した先（退避に失敗した場合は null）。
/// Error は Unreadable の理由（ログ用）。
/// </summary>
public sealed record WorldInfoLoadResult(
    WorldInfoLoadStatus Status, WorldInfo? Info, string? BackupPath = null, string? Error = null);

/// <summary>WorldInfo を JSON ファイルとして保存・読込する。</summary>
public static class WorldInfoStore
{
    /// <summary>一時ファイル経由で原子的に保存する。失敗時は元のファイルに触れず例外を投げる。</summary>
    public static void Save(string path, WorldInfo info)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(info));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>
    /// world.json を読み込む。「無い」と「あるが読めない」を区別して返す。
    /// 読めない場合は元のファイルを <c>world.json.corrupt-yyyyMMddHHmmss</c> へ名前変更して退避する（削除はしない）。
    /// 例外は外へ投げない。now はテスト用で、省略時は現在のローカル時刻。
    /// </summary>
    public static WorldInfoLoadResult Load(string path, DateTime? now = null)
    {
        if (!File.Exists(path)) return new WorldInfoLoadResult(WorldInfoLoadStatus.Missing, null);

        string error;
        try
        {
            var info = JsonSerializer.Deserialize<WorldInfo>(File.ReadAllText(path));
            if (info != null) return new WorldInfoLoadResult(WorldInfoLoadStatus.Ok, info);
            // JSON の null リテラルは読めないものとして扱う
            error = "world.json の内容が null だった。";
        }
        catch (JsonException e) { error = e.Message; }
        catch (IOException e) { error = e.Message; }
        catch (UnauthorizedAccessException e) { error = e.Message; }

        return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, TryBackup(path, now ?? DateTime.Now), error);
    }

    /// <summary>読めないファイルを退避名へ移す。同じ名前が既にあれば連番を付ける。失敗したら null。</summary>
    private static string? TryBackup(string path, DateTime now)
    {
        var baseName = path + ".corrupt-" + now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        try
        {
            var target = baseName;
            for (int n = 1; File.Exists(target); n++) target = $"{baseName}-{n}";
            File.Move(path, target, overwrite: false);
            return target;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}
