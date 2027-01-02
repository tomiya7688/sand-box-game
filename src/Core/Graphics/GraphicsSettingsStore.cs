using System.Text;
using System.Text.Json;

namespace SandBox.Core;

/// <summary>graphics.json の読み込み結果の種類。</summary>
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
    /// <summary>読み込み中の一時的な I/O 例外（ロックなど）。ファイルは退避せず残す（#164）。既定値で起動し、保存はしない。</summary>
    ReadFailed,
}

/// <summary>読み込み結果。BackupPath は Unreadable のときの退避先（失敗時は null）。</summary>
public sealed record GraphicsSettingsLoadResult(
    GraphicsSettingsLoadStatus Status, GraphicsPresetId Preset,
    IReadOnlyList<string> Warnings, string? BackupPath = null);

/// <summary>グラフィック設定を JSON ファイルとして保存・読み込みする。</summary>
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
        // 不正なパス（OS で使えない文字など）は、呼び出し側が扱う I/O の例外として投げる（#164）
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            DurableFile.Replace(path, Encoding.UTF8.GetBytes($"{{\"version\":{CurrentVersion},\"preset\":\"{preset}\"}}"));
        }
        catch (ArgumentException e) { throw new IOException($"保存先のパスが不正です: {e.Message}", e); }
        catch (NotSupportedException e) { throw new IOException($"保存先のパスが不正です: {e.Message}", e); }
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
        // 読めなかっただけのファイルは壊れていない。移さず残す（#164）
        catch (IOException e) { return ReadFailed(e); }
        catch (UnauthorizedAccessException e) { return ReadFailed(e); }
    }

    private static GraphicsSettingsLoadResult ReadFailed(Exception e) =>
        new(GraphicsSettingsLoadStatus.ReadFailed, GraphicsPresets.Default,
            new[] { $"graphics.json を読めなかったので既定値で起動する。ファイルは残します: {e.Message}" });

    private static GraphicsSettingsLoadResult Unreadable(string path, DateTime? now) =>
        new(GraphicsSettingsLoadStatus.Unreadable, GraphicsPresets.Default, Array.Empty<string>(),
            CorruptFileBackup.TryMove(path, now ?? DateTime.Now));
}
