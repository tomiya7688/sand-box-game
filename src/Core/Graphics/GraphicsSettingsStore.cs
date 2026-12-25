using System.Text.Json;

namespace SandBox.Core;

/// <summary>graphics.json の読込結果の種類。</summary>
public enum GraphicsSettingsLoadStatus
{
    /// <summary>ファイルが無い。</summary>
    Missing,
    /// <summary>preset を読めた（version の警告はあり得る）。</summary>
    Ok,
    /// <summary>JSON としては読めたが preset が使えない。ファイルは退避しない。</summary>
    ValueRejected,
    /// <summary>JSON として読めない、またはルートが object でない。退避する。</summary>
    Unreadable,
}

/// <summary>読込結果。BackupPath は Unreadable のときの退避先（失敗時は null）。</summary>
public sealed record GraphicsSettingsLoadResult(
    GraphicsSettingsLoadStatus Status, GraphicsPresetId Preset,
    IReadOnlyList<string> Warnings, string? BackupPath = null);

/// <summary>グラフィック設定を JSON ファイルとして保存・読込する。</summary>
public static class GraphicsSettingsStore
{
    private const int CurrentVersion = 1;

    /// <summary>
    /// 一時ファイル経由で保存する。既存のファイル（手で書いた値を含む）は書き換えない。
    /// 失敗時は元のファイルに触れず例外を投げる。
    /// </summary>
    public static void Save(string path, GraphicsPresetId preset)
    {
        if (File.Exists(path)) return;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        try
        {
            File.WriteAllText(tmp, $"{{\"version\":{CurrentVersion},\"preset\":\"{preset}\"}}");
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>設定を読む。例外は外へ投げない。now はテスト用。</summary>
    public static GraphicsSettingsLoadResult Load(string path, DateTime? now = null)
    {
        var def = GraphicsPresets.Default;
        if (!File.Exists(path))
            return new GraphicsSettingsLoadResult(GraphicsSettingsLoadStatus.Missing, def, Array.Empty<string>());

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Unreadable(path, now);

            var warnings = new List<string>();
            // 重複キーは後の値を使うことを警告する（BlockJson と同じ規則）
            if (JsonKeys.TryFindDuplicate(root, out var dupKey))
                warnings.Add($"キーが重複しています: {dupKey}（後の値を使います）");

            if (!root.TryGetProperty("version", out var ver)
                || ver.ValueKind != JsonValueKind.Number
                || !ver.TryGetInt32(out var v) || v != CurrentVersion)
            {
                var shown = root.TryGetProperty("version", out var vv) ? vv.GetRawText() : "(無し)";
                warnings.Add($"version が不正です（{shown}、期待値 {CurrentVersion}）。");
            }

            if (!root.TryGetProperty("preset", out var p))
            {
                warnings.Add("preset がありません。");
                return new GraphicsSettingsLoadResult(GraphicsSettingsLoadStatus.ValueRejected, def, warnings);
            }
            if (p.ValueKind != JsonValueKind.String || !GraphicsPresets.TryParse(p.GetString(), out var id))
            {
                warnings.Add($"preset の値が不正です（{p.GetRawText()}）。");
                return new GraphicsSettingsLoadResult(GraphicsSettingsLoadStatus.ValueRejected, def, warnings);
            }
            return new GraphicsSettingsLoadResult(GraphicsSettingsLoadStatus.Ok, id, warnings);
        }
        catch (JsonException) { return Unreadable(path, now); }
        catch (IOException) { return Unreadable(path, now); }
        catch (UnauthorizedAccessException) { return Unreadable(path, now); }
    }

    private static GraphicsSettingsLoadResult Unreadable(string path, DateTime? now) =>
        new(GraphicsSettingsLoadStatus.Unreadable, GraphicsPresets.Default, Array.Empty<string>(),
            CorruptFileBackup.TryMove(path, now ?? DateTime.Now));
}
