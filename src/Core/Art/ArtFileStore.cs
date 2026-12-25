using System.Text;

namespace SandBox.Core.Art;

// 絵の保存と読込の結果。どちらのファイルが新しくなったかを分けて返す。
// Overwrote は保存の前に JSON か PNG のどちらかがあったことを表す。Error は失敗時の日本語の 1 行。
public sealed record ArtSaveResult(bool Ok, bool Overwrote, bool JsonSaved, bool PngSaved, string Error);

// 絵の保存・読込・一覧を、ルートのフォルダの下で行う。Godot なしでテストできるように、ルートは引数で受ける。
// 書き込みは一時ファイル（.tmp）に書いてから置き換える（JSON と PNG の両方が書けたときだけ）。Godot 側は res:// の実パスを渡すだけ。
public sealed class ArtFileStore
{
    private const string JsonSuffix = ".art.json";

    private readonly string _rootDirectory;

    // rootDirectory は絶対パス。ArtNames のテクスチャ相対パスをこの下に連結する。
    public ArtFileStore(string rootDirectory)
    {
        ArgumentNullException.ThrowIfNull(rootDirectory);
        _rootDirectory = rootDirectory;
    }

    // 名前が無効なら ArgumentException（ArtNames のパス組み立てが投げる）。I/O の失敗は例外にせず Ok=false で返す。
    // JSON と PNG を両方とも一時ファイルに書けたときだけ、JSON → PNG の順に置き換える。
    // 置き換えで PNG が失敗し、保存前のファイルがあった場合は、JSON を保存前の状態に戻す。
    public ArtSaveResult Save(string name, ArtCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        string jsonPath = FullPath(ArtNames.JsonPath(name));
        string pngPath = FullPath(ArtNames.PngPath(name));
        string jsonTemp = jsonPath + ".tmp";
        string pngTemp = pngPath + ".tmp";
        bool overwrote = File.Exists(jsonPath) || File.Exists(pngPath);
        byte[]? oldJson = null;
        bool jsonMoved = false;
        string step = "JSON を保存できません: ";

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(jsonPath)!);
            File.WriteAllBytes(jsonTemp, Encoding.UTF8.GetBytes(ArtProjectJson.Save(canvas)));
            step = "PNG を保存できません: ";
            File.WriteAllBytes(pngTemp, PngEncoder.Encode(canvas));
            step = "JSON を保存できません: ";
            oldJson = File.Exists(jsonPath) ? File.ReadAllBytes(jsonPath) : null;
            File.Move(jsonTemp, jsonPath, overwrite: true);
            jsonMoved = true;
            step = "PNG を保存できません: ";
            File.Move(pngTemp, pngPath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // 保存前に何も無ければ、書けた JSON は残して、その状態を明記する。
            bool jsonSaved = jsonMoved && (!overwrote || !TryRestore(jsonPath, oldJson));
            string prefix = jsonSaved ? "JSON は保存済み・PNG は未保存です: " : step;
            return new ArtSaveResult(false, overwrote, jsonSaved, false, prefix + exception.Message);
        }
        finally
        {
            TryDelete(jsonTemp);
            TryDelete(pngTemp);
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
        if (!File.Exists(path))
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
            foreach (string file in Directory.EnumerateFiles(directory))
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
            return new List<string>();
        }
        catch (UnauthorizedAccessException)
        {
            return new List<string>();
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    // ルートからの相対パス（/ 区切り）を OS のパスにする。
    private string FullPath(string relative)
    {
        return Path.Combine(_rootDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    // 置き換え済みの JSON を保存前の状態（null なら無し）に戻す。戻せなければ false。
    private static bool TryRestore(string path, byte[]? oldBytes)
    {
        try
        {
            if (oldBytes is null)
            {
                File.Delete(path);
            }
            else
            {
                File.WriteAllBytes(path, oldBytes);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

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
