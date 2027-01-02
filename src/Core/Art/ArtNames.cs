namespace SandBox.Core.Art;

// 絵の名前の検証と、その名前から作るテクスチャのパス。
// 名前は小文字の英字で始まり、以降は小文字・数字・アンダースコアだけ（最大 32 文字）。
// 正規表現の $ は末尾の改行にも一致するので使わず、ASCII の範囲を 1 文字ずつ見る。
// 移植元にはない規則で、根拠は仕様書 §7。パスは検証済みの名前からだけ組み立てる。
public static class ArtNames
{
    public const int MaxLength = 32;

    public const string TextureDirectory = "mods/base/textures";

    // Windows の予約名（小文字で比べる。規則の名前は小文字だけなので、大文字の比較は不要）。
    // これを絵の名前にすると、Windows では JSON・PNG を保存も読み込みもできない（#206）。
    private static readonly string[] WindowsReservedNames =
    {
        "con", "prn", "aux", "nul",
        "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
    };

    // 名前が規則に合うかを返す。null・空・長さ超過・規則外の文字・Windows の予約名は false。
    public static bool IsValid(string? name)
    {
        if (name is null || name.Length < 1 || name.Length > MaxLength)
        {
            return false;
        }

        if (!IsLowerAscii(name[0]))
        {
            return false;
        }

        for (int i = 1; i < name.Length; i++)
        {
            char c = name[i];
            if (!IsLowerAscii(c) && !IsDigit(c) && c != '_')
            {
                return false;
            }
        }

        return !IsWindowsReserved(name);
    }

    private static bool IsWindowsReserved(string name) => Array.IndexOf(WindowsReservedNames, name) >= 0;

    // 名前の規則違反を日本語の 1 行で返す。有効なら null。IsValid と同じ規則を使う。
    public static string? DescribeProblem(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "絵の名前を入力してください。";
        }

        if (name.Length > MaxLength)
        {
            return $"絵の名前は {MaxLength} 文字以内にしてください（今は {name.Length} 文字）。";
        }

        if (!IsLowerAscii(name[0]))
        {
            return "絵の名前は英小文字で始めてください。";
        }

        for (int i = 1; i < name.Length; i++)
        {
            char c = name[i];
            if (!IsLowerAscii(c) && !IsDigit(c) && c != '_')
            {
                return "絵の名前に使えるのは英小文字・数字・アンダースコアだけです。";
            }
        }

        if (IsWindowsReserved(name))
        {
            return "その名前は Windows の予約名（con・nul・aux・prn・com1〜9・lpt1〜9）なので使えません。";
        }

        return null;
    }

    // テクスチャ（PNG）の相対パス。例: mods/base/textures/stone2.png
    public static string PngPath(string name)
    {
        RequireValid(name);
        return $"{TextureDirectory}/{name}.png";
    }

    // 絵の保存ファイル（sandbox-art JSON）の相対パス。例: mods/base/textures/stone2.art.json
    public static string JsonPath(string name)
    {
        RequireValid(name);
        return $"{TextureDirectory}/{name}.art.json";
    }

    // 規則に合わない名前はパスを作らせない。
    private static void RequireValid(string name)
    {
        if (!IsValid(name))
        {
            throw new ArgumentException("絵の名前が規則に合いません。", nameof(name));
        }
    }

    private static bool IsLowerAscii(char c)
    {
        return c >= 'a' && c <= 'z';
    }

    private static bool IsDigit(char c)
    {
        return c >= '0' && c <= '9';
    }
}
