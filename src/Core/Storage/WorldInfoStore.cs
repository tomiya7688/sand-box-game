using System.Text.Json;

namespace SandBox.Core;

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

    /// <summary>ファイルが無い・壊れている・読めない場合は null。ファイルは削除しない。</summary>
    public static WorldInfo? Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<WorldInfo>(File.ReadAllText(path));
        }
        catch (JsonException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }
}
