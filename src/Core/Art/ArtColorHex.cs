namespace SandBox.Core.Art;

// 色の 16 進表現（保存形式の色）。移植元 project_json.rs の encoded_color と project_json_import.rs の color に当たる。
// 書式: null（透明）、#RRGGBB（不透明）、#RRGGBBAA（半透明）。16 進は大文字で書き、読むときは大小どちらも可。
public static class ArtColorHex
{
    // 色を保存用の文字列にする。透明は null、A=255 は 6 桁、それ以外は 8 桁。
    public static string? Encode(ArtColor color)
    {
        if (color.IsTransparent)
        {
            return null;
        }

        if (color.A == 255)
        {
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }

        return $"#{color.R:X2}{color.G:X2}{color.B:X2}{color.A:X2}";
    }

    // 保存用の文字列を色へ戻す。null は透明。失敗時は false を返し、color は透明にする。
    // アルファが 0 の値は、RGB がどうであっても透明 (0,0,0,0) に正規化する。
    public static bool TryDecode(string? text, out ArtColor color)
    {
        color = ArtColor.Transparent;

        if (text is null)
        {
            return true;
        }

        // 長さは 7（#RRGGBB）か 9（#RRGGBBAA）だけ。
        if (text.Length != 7 && text.Length != 9)
        {
            return false;
        }

        if (text[0] != '#')
        {
            return false;
        }

        // 残りは ASCII の 16 進だけ（全角の数字などは拒否する）。
        for (int i = 1; i < text.Length; i++)
        {
            if (!IsAsciiHexDigit(text[i]))
            {
                return false;
            }
        }

        byte red = ParseByte(text, 1);
        byte green = ParseByte(text, 3);
        byte blue = ParseByte(text, 5);
        byte alpha = text.Length == 9 ? ParseByte(text, 7) : (byte)255;

        if (alpha == 0)
        {
            color = ArtColor.Transparent;
            return true;
        }

        color = new ArtColor(red, green, blue, alpha);
        return true;
    }

    // ASCII の 16 進の 1 文字か。
    private static bool IsAsciiHexDigit(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
    }

    // 2 文字の 16 進を 1 バイトへ（検査済みの前提）。
    private static byte ParseByte(string text, int index)
    {
        return (byte)(HexValue(text[index]) * 16 + HexValue(text[index + 1]));
    }

    // 1 文字の 16 進の値。
    private static int HexValue(char c)
    {
        if (c >= '0' && c <= '9')
        {
            return c - '0';
        }

        if (c >= 'a' && c <= 'f')
        {
            return c - 'a' + 10;
        }

        return c - 'A' + 10;
    }
}
