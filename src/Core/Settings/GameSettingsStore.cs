using System.Text.Json;

namespace SandBox.Core;

/// <summary>ゲーム設定を JSON ファイルとして保存・読み込みする（Issue #307）。</summary>
public static class GameSettingsStore
{
    // PROVISIONAL: JSON のキー名は未決定。
    private const string MouseSensitivityKey = "mouseSensitivity";

    /// <summary>
    /// 指定パスへ保存する。ディレクトリが無ければ作る。
    /// 範囲外・NaN の値は、読み込みと同じ規則で既定値にして書く（#364。NaN のまま書くと例外になり、範囲外は次の読み込みで既定値に戻るため）。
    /// </summary>
    public static void Save(string path, GameSettings settings)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var value = IsValidMouseSensitivity(settings.MouseSensitivity) ? settings.MouseSensitivity : new GameSettings().MouseSensitivity;
        var json = JsonSerializer.Serialize(
            new Dictionary<string, double> { [MouseSensitivityKey] = value });
        File.WriteAllText(path, json);
    }

    // Load と同じ有効範囲の検査（NaN と無限大も範囲外）
    private static bool IsValidMouseSensitivity(double value) =>
        !double.IsNaN(value) && value >= GameSettings.MinMouseSensitivity && value <= GameSettings.MaxMouseSensitivity;

    /// <summary>
    /// 指定パスから読む。ファイルが無い・読めない・範囲外の値のときは既定値を返す。例外は外へ投げない。
    /// </summary>
    public static GameSettings Load(string path)
    {
        var def = new GameSettings();
        if (!File.Exists(path)) return def;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return def;
            if (!root.TryGetProperty(MouseSensitivityKey, out var p)
                || p.ValueKind != JsonValueKind.Number
                || !p.TryGetDouble(out var value))
                return def;

            if (!IsValidMouseSensitivity(value)) return def;
            return new GameSettings(value);
        }
        catch (JsonException) { return def; }
        catch (IOException) { return def; }
        catch (UnauthorizedAccessException) { return def; }
    }
}
