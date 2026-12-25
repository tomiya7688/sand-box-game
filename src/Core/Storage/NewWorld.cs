using System.Text.Json;

namespace SandBox.Core;

/// <summary>新しいワールドの判定と、新しいワールドで使う生成器の指定（world-generation-design §5.1）。Godot に依存しない。</summary>
public static class NewWorld
{
    /// <summary>
    /// 保存フォルダに world.json も、その退避ファイルも、保存済みチャンク（退避を含む）も無ければ true。
    /// フォルダが無ければ true。調べられない場合は false（既存のワールドとして扱う）。
    /// </summary>
    public static bool IsNew(string saveDir)
    {
        try
        {
            if (!Directory.Exists(saveDir)) return !File.Exists(saveDir);
            foreach (var path in Directory.EnumerateFileSystemEntries(saveDir))
            {
                var name = Path.GetFileName(path);
                if (name == "world.json" || name.StartsWith("world.json.corrupt-", StringComparison.Ordinal)) return false;
                if (name.StartsWith("chunk_", StringComparison.Ordinal) && name.Contains(".sbch", StringComparison.Ordinal)) return false;
            }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// 指定ファイル（JSON: {"Generator": "terrain-1"}）から生成器の名前を読む。ファイルが無ければ null。
    /// 読めない・形式が違う・未知の名前のときは null を返し、warning に理由を入れる（例外は投げない）。
    /// </summary>
    public static string? LoadRequestedGenerator(string path, out string? warning)
    {
        warning = null;
        try
        {
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("Generator", out var v)
                && v.ValueKind == JsonValueKind.String
                && v.GetString() is { } name
                && WorldGeneratorNames.IsKnown(name))
            {
                return name;
            }
            warning = $"{path} の Generator が無いか未知の名前のため flat で作る。";
        }
        catch (IOException e) { warning = $"{path} を読めないため flat で作る: {e.Message}"; }
        catch (UnauthorizedAccessException e) { warning = $"{path} を読めないため flat で作る: {e.Message}"; }
        catch (JsonException e) { warning = $"{path} を読めないため flat で作る: {e.Message}"; }
        return null;
    }
}
