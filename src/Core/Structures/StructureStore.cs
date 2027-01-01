
namespace SandBox.Core;

/// <summary>ユーザーの構造物テンプレートを <c>&lt;directory&gt;/名前.json</c> として保存・読込する。</summary>
public sealed class StructureStore
{
    private const string Extension = ".json";

    public StructureStore(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        Directory = directory;
    }

    public string Directory { get; }

    /// <summary>名前が不正なら ArgumentException。一時ファイル経由。失敗時は既存のファイルに触れず例外を投げる。フォルダが無ければ作る。</summary>
    public string Save(string name, StructureTemplate template)
    {
        if (!StructureNames.IsValidName(name))
            throw new ArgumentException($"構造物の名前が不正です: {name}", nameof(name));
        ArgumentNullException.ThrowIfNull(template);

        System.IO.Directory.CreateDirectory(Directory);
        var path = Path.Combine(Directory, name + Extension);
        var tmp = path + ".tmp";
        try
        {
            File.WriteAllText(tmp, StructureTemplateJson.Serialize(template));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
        return path;
    }

    /// <summary>
    /// *.json だけを名前（ファイル名の幹）の ordinal 順に読む。.tmp と .corrupt-* は対象外。
    /// 壊れたファイルは <c>.corrupt-yyyyMMddHHmmss</c> へ退避して外す。解決できないファイルは移さず外す。
    /// 警告は report へ入れる。now はテスト用で、省略時は現在のローカル時刻。
    /// </summary>
    public IReadOnlyList<StructureEntry> LoadAll(BlockRegistry registry, LoadReport report, DateTime? now = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(report);
        if (!System.IO.Directory.Exists(Directory)) return Array.Empty<StructureEntry>();

        // 拡張子は大文字小文字を区別しない（Linux の "*.json" は .JSON に一致しないため、全件列挙して絞る）。ModLoader の JsonFiles と揃える。
        var files = System.IO.Directory.GetFiles(Directory)
            .Where(p => string.Equals(Path.GetExtension(p), Extension, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => Path.GetFileNameWithoutExtension(p), StringComparer.Ordinal);

        var entries = new List<StructureEntry>();
        foreach (var path in files)
        {
            var fileName = Path.GetFileName(path);
            var stem = Path.GetFileNameWithoutExtension(path);
            if (!StructureNames.IsValidName(stem))
            {
                report.Warn($"構造物 {fileName}: 名前が不正なので読み飛ばしました。");
                continue;
            }

            // 読む前にサイズを判定する。大きすぎるファイルは読まず、移さずに残す（#265）。
            if (StructureLimits.IsFileTooLarge(path, out var bytes))
            {
                report.Warn($"構造物 {fileName}: 大きすぎるので読み飛ばしました（ファイルは残します）: {bytes} バイト。上限 {StructureLimits.MaxFileBytes} バイト");
                continue;
            }

            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (IOException e)
            {
                // 一時的なロックなどで読めなかっただけなので、健全なファイルは移さず残す（警告のみ）
                report.Warn($"構造物 {fileName}: 読めなかったので読み飛ばしました（ファイルは残します）: {e.Message}");
                continue;
            }
            catch (UnauthorizedAccessException e)
            {
                report.Warn($"構造物 {fileName}: 読めなかったので読み飛ばしました（ファイルは残します）: {e.Message}");
                continue;
            }

            var parsed = StructureTemplateJson.Parse(json, registry);
            switch (parsed.Kind)
            {
                case StructureParseKind.Corrupt:
                    QuarantineCorrupt(path, fileName, parsed.Error, report, now);
                    break;

                case StructureParseKind.Unresolved:
                    report.Warn($"構造物 {fileName}: 解決できないので読み飛ばしました（ファイルは残します）: {parsed.Error}");
                    break;

                default:
                    foreach (var w in parsed.Warnings) report.Warn($"構造物 {fileName}: {w}");
                    var id = StructureNames.UserId(stem);
                    entries.Add(new StructureEntry(id, parsed.Template!.Name ?? id, parsed.Template, IsReadOnly: false));
                    break;
            }
        }
        return entries;
    }

    private static void QuarantineCorrupt(string path, string fileName, string error, LoadReport report, DateTime? now)
    {
        var moved = CorruptFileBackup.TryMove(path, now ?? DateTime.Now);
        report.Warn(moved is null
            ? $"構造物 {fileName}: 壊れているため読み飛ばしました。退避できませんでした（Error）: {error}"
            : $"構造物 {fileName}: 壊れているため読み飛ばしました。{moved} に退避しました: {error}");
    }
}
