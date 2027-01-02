using System.Text;

namespace SandBox.Core.Art;

// 絵の保存と読み込みの結果。どちらのファイルが新しくなったかを分けて返す。
// Overwrote は保存の前に JSON か PNG のどちらかがあったことを表す。Error は失敗時の日本語の 1 行。
public sealed record ArtSaveResult(bool Ok, bool Overwrote, bool JsonSaved, bool PngSaved, string Error);

// 絵の保存・読み込み・一覧を、ルートのフォルダの下で行う。Godot なしでテストできるように、ルートは引数で受ける。
// 書き込みは一時ファイル（.tmp）に書いてから置き換える（JSON と PNG の両方が書けたときだけ）。Godot 側は res:// の実パスを渡すだけ。
public sealed class ArtFileStore
{
    private const string JsonSuffix = ".art.json";

    private readonly string _rootDirectory;
    private readonly Action<string, string> _replace;
    private readonly Action<FileStream> _flush;
    private readonly Func<string, IEnumerable<string>> _enumerateFiles;

    // rootDirectory は絶対パス。ArtNames のテクスチャ相対パスをこの下に連結する。
    public ArtFileStore(string rootDirectory)
        : this(rootDirectory, (source, target) => File.Move(source, target, overwrite: true))
    {
    }

    // replace(元, 先) はファイルの置き換え。テストが途中の失敗を起こすために差し替える。
    // flush は書いた一時ファイルをディスクまで書き切る処理。テストが呼ばれた順序を確かめるために差し替える。
    // enumerateFiles(フォルダ) はフォルダの中のファイルを列挙する。テストが列挙の途中で失敗を起こすために差し替える。
    internal ArtFileStore(string rootDirectory, Action<string, string> replace, Action<FileStream>? flush = null,
        Func<string, IEnumerable<string>>? enumerateFiles = null)
    {
        ArgumentNullException.ThrowIfNull(rootDirectory);
        ArgumentNullException.ThrowIfNull(replace);
        _rootDirectory = rootDirectory;
        _replace = replace;
        _flush = flush ?? (stream => stream.Flush(true));
        _enumerateFiles = enumerateFiles ?? Directory.EnumerateFiles;
    }

    // 名前が無効なら ArgumentException（ArtNames のパス組み立てが投げる）。I/O の失敗は例外にせず Ok=false で返す。
    // 両方を一時ファイルに書けたときだけ、PNG → JSON の順に置き換える。PNG が失敗した時点では JSON は元のままなので、戻す必要がない。
    // JSON の置き換えが失敗したら PNG を控え（.bak）から戻す。それも失敗したら PngSaved=true と Error で知らせ、控えを残す。
    // 保存前に何も無かった場合だけ、PNG が失敗しても JSON を残し、JsonSaved=true で知らせる（描いた絵を失わないため）。
    public ArtSaveResult Save(string name, ArtCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        string jsonPath = FullPath(ArtNames.JsonPath(name));
        string pngPath = FullPath(ArtNames.PngPath(name));
        string jsonTemp = jsonPath + ".tmp";
        string pngTemp = pngPath + ".tmp";
        string pngBackup = pngPath + ".bak";
        // 大文字小文字だけが違う既存のファイルがあると、Windows・macOS では同じファイルを指すので、黙って上書きしない（#284）
        string? clash = CaseOnlyClash(jsonPath) ?? CaseOnlyClash(pngPath);
        if (clash is not null)
        {
            return new ArtSaveResult(false, false, false, false,
                $"同じ名前（大文字小文字だけ違う）の絵のファイルがあるため保存しません: {clash}。別の名前にしてください。");
        }

        bool hadPng = ExactFileExists(pngPath);
        bool overwrote = ExactFileExists(jsonPath) || hadPng;
        bool jsonTempWritten = false;
        bool pngMoved = false;
        bool keepBackup = false;
        string step = "JSON を保存できません: ";

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(jsonPath)!);
            WriteDurably(jsonTemp, Encoding.UTF8.GetBytes(ArtProjectJson.Save(canvas)));
            jsonTempWritten = true;
            step = "PNG を保存できません: ";
            WriteDurably(pngTemp, PngEncoder.Encode(canvas));
            if (hadPng)
            {
                WriteDurably(pngBackup, File.ReadAllBytes(pngPath));
            }

            _replace(pngTemp, pngPath);
            pngMoved = true;
            step = "JSON を保存できません: ";
            _replace(jsonTemp, jsonPath);
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            if (pngMoved)
            {
                string? restoreError = TryRestorePng(pngPath, hadPng ? pngBackup : null);
                keepBackup = hadPng && restoreError is not null;
                string detail = restoreError is null
                    ? ""
                    : $"（PNG を元に戻せません。PNG だけが新しい内容です: {restoreError}）";
                return new ArtSaveResult(false, overwrote, false, restoreError is not null, step + exception.Message + detail);
            }

            bool jsonSaved = jsonTempWritten && !overwrote && TryReplace(jsonTemp, jsonPath);
            string prefix = jsonSaved ? "JSON は保存済み・PNG は未保存です: " : step;
            return new ArtSaveResult(false, overwrote, jsonSaved, false, prefix + exception.Message);
        }
        finally
        {
            TryDelete(jsonTemp);
            TryDelete(pngTemp);
            if (!keepBackup)
            {
                TryDelete(pngBackup);
            }
        }

        return new ArtSaveResult(true, overwrote, true, true, "");
    }

    // JSON を読んで絵を作る。名前が無効・ファイルが無い・読めない・壊れている場合は false（例外は投げない）。
    // 失敗時は canvas を null にし、呼び出し側が持つ絵には触らない。
    public bool TryLoad(string name, out ArtCanvas? canvas, out string error)
    {
        canvas = null;
        string? problem = ArtNames.DescribeProblem(name);
        if (problem is not null)
        {
            error = problem;
            return false;
        }

        string path = FullPath(ArtNames.JsonPath(name));
        if (!ExactFileExists(path))
        {
            error = $"保存された絵がありません: {name}";
            return false;
        }

        string json;
        try
        {
            json = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (IOException exception)
        {
            error = "絵のファイルを読めません: " + exception.Message;
            return false;
        }
        catch (UnauthorizedAccessException exception)
        {
            error = "絵のファイルを読めません: " + exception.Message;
            return false;
        }

        return ArtProjectJson.TryLoad(json, out canvas, out error);
    }

    // 保存されている絵の名前を昇順で返す。*.art.json のうち名前が有効なものだけ。フォルダが無い・読めないなら空。
    public IReadOnlyList<string> ListNames()
    {
        string directory = FullPath(ArtNames.TextureDirectory);
        var names = new List<string>();
        if (!Directory.Exists(directory))
        {
            return names;
        }

        try
        {
            foreach (string file in _enumerateFiles(directory))
            {
                string fileName = Path.GetFileName(file);
                if (!fileName.EndsWith(JsonSuffix, StringComparison.Ordinal))
                {
                    continue;
                }

                string name = fileName[..^JsonSuffix.Length];
                if (ArtNames.IsValid(name))
                {
                    names.Add(name);
                }
            }
        }
        catch (IOException)
        {
            // 列挙の途中で失敗したら、そこまでに読めた名前は残す（一つの壊れた項目で一覧全体を空にしない）。
        }
        catch (UnauthorizedAccessException)
        {
            // 上と同じ。読めた名前は残し、列挙はそこで止める。
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    // 置き換えの前に中身をディスクまで書き切る（電源断で空や途中までのファイルが残らないように）。
    private void WriteDurably(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
        _flush(stream);
    }

    // ルートからの相対パス（/ 区切り）を OS のパスにする。
    private string FullPath(string relative)
    {
        return Path.Combine(_rootDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    // path と同じフォルダにあるファイル名の一覧。フォルダが無い・読めないなら空（保存や読み込みを例外で止めない）。
    private IEnumerable<string> SiblingFileNames(string path)
    {
        string directory = Path.GetDirectoryName(path)!;
        if (!Directory.Exists(directory))
        {
            return Array.Empty<string>();
        }

        try
        {
            return _enumerateFiles(directory).Select(f => Path.GetFileName(f)!).ToList();
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    // path と名前が完全に一致するファイルがあるか。File.Exists は Windows・macOS で大文字小文字を区別せず、
    // Stone.art.json を stone.art.json と同じものとして扱うので、使わない（#284）。
    private bool ExactFileExists(string path)
    {
        string fileName = Path.GetFileName(path);
        return SiblingFileNames(path).Any(n => string.Equals(n, fileName, StringComparison.Ordinal));
    }

    // 大文字小文字だけが違う（完全一致ではない）既存のファイル名。無ければ null。
    private string? CaseOnlyClash(string path)
    {
        string fileName = Path.GetFileName(path);
        return SiblingFileNames(path).FirstOrDefault(n =>
            !string.Equals(n, fileName, StringComparison.Ordinal)
            && string.Equals(n, fileName, StringComparison.OrdinalIgnoreCase));
    }

    // 置き換え済みの PNG を保存前の状態（backupPath が null なら無し）に戻す。戻せなければ理由を返す。
    private string? TryRestorePng(string pngPath, string? backupPath)
    {
        try
        {
            if (backupPath is null)
            {
                File.Delete(pngPath);
            }
            else
            {
                _replace(backupPath, pngPath);
            }

            return null;
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            return exception.Message;
        }
    }

    private bool TryReplace(string source, string target)
    {
        try
        {
            _replace(source, target);
            return true;
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            return false;
        }
    }

    private static bool IsFileError(Exception exception) => exception is IOException or UnauthorizedAccessException;

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
