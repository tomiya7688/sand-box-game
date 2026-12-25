using System.Text.Json;

namespace SandBox.Core;

/// <summary>ゲーム設定を JSON ファイルとして保存・読込する（Issue #307）。</summary>
public static class GameSettingsStore
{
    // PROVISIONAL: JSON のキー名は未決定。
    private const string MouseSensitivityKey = "mouseSensitivity";

    /// <summary>指定パスへ保存する。ディレクトリが無ければ作る。</summary>
    public static void Save(string path, GameSettings settings)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(
            new Dictionary<string, double> { [MouseSensitivityKey] = settings.MouseSensitivity });
        File.WriteAllText(path, json);
    }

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

            if (double.IsNaN(value) || value < GameSettings.MinMouseSensitivity || value > GameSettings.MaxMouseSensitivity)
                return def;
            return new GameSettings(value);
        }
        catch (JsonException) { return def; }
        catch (IOException) { return def; }
        catch (UnauthorizedAccessException) { return def; }
    }
}
