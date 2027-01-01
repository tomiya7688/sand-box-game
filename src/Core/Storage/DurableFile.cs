using System.Text.RegularExpressions;

namespace SandBox.Core;

/// <summary>
/// 小さなファイルを、一時ファイルへ書き切ってから正式な名前へ置き換える。
/// 一時ファイルはディスクまで flush してから移すので、電源断や異常終了の後も正式なファイルが空や途中にならない。
/// 一時ファイル名は <c>名前.&lt;32 桁の16進&gt;.tmp</c>（保存ごとに一意）。
/// </summary>
internal static class DurableFile
{
    // 異常終了で残った一時ファイルだけを対象にする。書きかけの別の保存を消さないよう、これより新しいものは残す
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(10);

    /// <summary>
    /// bytes を path へ置き換える。失敗したら一時ファイルを消し、例外を投げる（正式なファイルは元のまま）。
    /// beforeFlush はテスト用: 書いた一時ファイルを flush する直前に呼ぶ。
    /// </summary>
    public static void Replace(string path, byte[] bytes, Action<FileStream>? beforeFlush = null)
    {
        RemoveStaleTemps(path);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                beforeFlush?.Invoke(fs);
                fs.Flush(true);
            }
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            TryDelete(tmp);
            throw;
        }
    }

    /// <summary>path の一時ファイルのうち、異常終了で残ったもの（十分に古いもの）を消す。失敗は無視する。</summary>
    internal static void RemoveStaleTemps(string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            var pattern = new Regex("^" + Regex.Escape(Path.GetFileName(path)) + @"\.[0-9a-f]{32}\.tmp\z");
            var cutoff = DateTime.UtcNow - StaleAfter;
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                if (!pattern.IsMatch(Path.GetFileName(file))) continue;
                if (File.GetLastWriteTimeUtc(file) < cutoff) TryDelete(file);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
