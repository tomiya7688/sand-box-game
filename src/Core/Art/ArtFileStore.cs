using System.Text;

namespace SandBox.Core.Art;

// 絵の保存と読込の結果。Save は JSON → PNG の順に書き、どちらが済んだかを分けて返す。
// Overwrote は保存の前に JSON か PNG のどちらかがあったことを表す。Error は失敗時の日本語の 1 行。
public sealed record ArtSaveResult(bool Ok, bool Overwrote, bool JsonSaved, bool PngSaved, string Error);

// 絵の保存・読込・一覧を、ルートのフォルダの下で行う。Godot なしでテストできるように、ルートは引数で受ける。
// 書き込みは一時ファイル（.tmp）に書いてから置き換える。Godot 側は res:// の実パスを渡すだけ。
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
    // 順序は JSON → PNG。JSON が確定してから PNG を書くので、PNG だけが新しく JSON が古い、という状態は作らない。
    public ArtSaveResult Save(string name, ArtCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        string jsonPath = FullPath(ArtNames.JsonPath(name));
        string pngPath = FullPath(ArtNames.PngPath(name));
        bool overwrote = File.Exists(jsonPath) || File.Exists(pngPath);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(jsonPath)!);
            WriteAtomically(jsonPath, Encoding.UTF8.GetBytes(ArtProjectJson.Save(canvas)));
        }
        catch (IOException exception)
        {
            return new ArtSaveResult(false, overwrote, false, false, "JSON を保存できません: " + exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            return new ArtSaveResult(false, overwrote, false, false, "JSON を保存できません: " + exception.Message);
        }

        // ここまでで JSON は保存済み。PNG が失敗したら、その状態を明記する。
        try
        {
            WriteAtomically(pngPath, PngEncoder.Encode(canvas));
        }
        catch (IOException exception)
        {
            return new ArtSaveResult(false, overwrote, true, false,
                "JSON は保存済み・PNG は未保存です: " + exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            return new ArtSaveResult(false, overwrote, true, false,
                "JSON は保存済み・PNG は未保存です: " + exception.Message);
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

    // 一時ファイルへ書いてから置き換える。失敗時は一時ファイルを消し、元のファイルには触れない。
    private static void WriteAtomically(string path, byte[] bytes)
    {
        string temp = path + ".tmp";
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            TryDelete(temp);
            throw;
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
