using System.Globalization;

namespace SandBox.Core;

/// <summary>読めないファイルを退避名へ移す。</summary>
internal static class CorruptFileBackup
{
    /// <summary>path を path.corrupt-yyyyMMddHHmmss（重複時は -n）へ移す。失敗したら null。</summary>
    public static string? TryMove(string path, DateTime now)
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
