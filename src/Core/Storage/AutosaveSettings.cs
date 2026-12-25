using System.IO;
using System.Text.Json;

namespace SandBox.Core;

/// <summary>定期保存（自動保存）の設定。Godot に依存しない。</summary>
public static class AutosaveSettings
{
    /// <summary>既定の保存間隔（秒）。</summary>
    public const double DefaultIntervalSeconds = 30.0;

    /// <summary>保存間隔の最小値（秒）。毎フレームの保存で重くなるのを防ぐ。</summary>
    public const double MinIntervalSeconds = 1.0;

    /// <summary>
    /// 保存間隔の値を有効な範囲にする。0 以下・非有限（NaN、無限大）は既定値に戻す。
    /// 正の値でも最小値（1 秒）未満は最小値に切り上げる。
    /// </summary>
    public static double NormalizeIntervalSeconds(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return DefaultIntervalSeconds;
        return seconds < MinIntervalSeconds ? MinIntervalSeconds : seconds;
    }

    /// <summary>
    /// 保存された設定（JSON: {"saveIntervalSeconds": 数値}）から保存間隔を読む。
    /// ファイルが無い・読めない・形式が違う・値が範囲外のときは既定値を返す（例外は投げない）。
    /// </summary>
    public static double LoadIntervalSeconds(string path)
    {
        try
        {
            if (!File.Exists(path)) return DefaultIntervalSeconds;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("saveIntervalSeconds", out var v)
                && v.ValueKind == JsonValueKind.Number
                && v.TryGetDouble(out var seconds))
            {
                return NormalizeIntervalSeconds(seconds);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }
        return DefaultIntervalSeconds;
    }
}
