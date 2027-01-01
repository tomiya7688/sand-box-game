using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SandBox.Core;

namespace ModCheck;

/// <summary>
/// ModCheck new: MOD 作者の雛形を作り、直後に検査する（#232）。
/// 既定では blocks・items・textures（単色の絵 1 枚）を作る。--from base:stone なら既存ブロックの JSON と絵を複製する。
/// 既存のファイルは上書きしない（1 つでも在れば何も書かず終了コード 2）。
/// </summary>
internal static class ModScaffold
{
    // base の絵と同じ大きさ（mods/base/textures/*.png は 32×32）
    private const int Size = 32;
    private const string Light = "#828282";
    private const string Dark = "#707070";
    private const int Cell = 8;

    /// <summary>args は "new" の後ろ。<名前> [--from <名前空間:ID>] [出力先] の形。</summary>
    public static int Run(string[] args, TextWriter output)
    {
        string? name = null;
        string? from = null;
        string? outDir = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--from")
            {
                if (i + 1 >= args.Length) return Usage(output);
                from = args[++i];
            }
            else if (name is null) name = args[i];
            else if (outDir is null) outDir = args[i];
            else return Usage(output);
        }
        if (name is null) return Usage(output);
        outDir ??= "mods";

        if (!NamespacedId.TryParse(name + ":" + name, out _))
        {
            output.WriteLine($"名前が不正です（英小文字・数字・_ だけ）: {name}");
            return 2;
        }
        var id = name + ":" + name;

        var files = new List<(string Rel, byte[] Bytes)>();
        if (from is null)
        {
            files.Add(($"blocks/{name}.json", Encode($"{{ \"id\": \"{id}\", \"opaque\": true, \"color\": [128, 128, 128], \"texture\": \"art:{name}\" }}\n")));
            files.Add(($"textures/{name}.png", MakePng()));
            files.Add(($"textures/{name}.art.json", Encode(ArtJson())));
        }
        else
        {
            var copied = CopyFrom(outDir, from, name, output);
            if (copied is null) return 2;
            files.AddRange(copied);
        }
        files.Add(($"items/{name}_item.json", Encode($"{{ \"id\": \"{id}_item\", \"places_block\": \"{id}\" }}\n")));

        var modDir = Path.Combine(outDir, name);
        foreach (var (rel, _) in files)
        {
            var path = Path.Combine(modDir, rel);
            if (File.Exists(path))
            {
                output.WriteLine($"既にあるため上書きしません: {path}");
                return 2;
            }
        }
        foreach (var (rel, bytes) in files)
        {
            var path = Path.Combine(modDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
            output.WriteLine($"作成しました: {path}");
        }

        return ModCheckRunner.Check(outDir, output);
    }

    private static int Usage(TextWriter output)
    {
        output.WriteLine("使い方: ModCheck new <名前> [--from <名前空間:ID>] [出力先=mods]");
        return 2;
    }

    // --from の元ブロック（出力先の <名前空間>/blocks/*.json のうち id が一致するもの）から JSON と絵を複製する。
    // 絵の名前は <名前> に付け替える（絵が複数あれば <名前>_2 のように続ける）。元の行動定義の参照は残す。
    // 失敗したら理由を書いて null を返す。
    private static List<(string Rel, byte[] Bytes)>? CopyFrom(string outDir, string from, string name, TextWriter output)
    {
        if (!NamespacedId.TryParse(from, out var src))
        {
            output.WriteLine($"--from の ID が不正です: {from}");
            return null;
        }
        var srcMod = Path.Combine(outDir, src.Namespace);
        var blockFile = FindBlockFile(srcMod, from);
        if (blockFile is null)
        {
            output.WriteLine($"--from のブロックが見つかりません: {from}（{srcMod} の blocks を探しました）");
            return null;
        }

        JsonObject root;
        try { root = (JsonNode.Parse(File.ReadAllText(blockFile, Encoding.UTF8)) as JsonObject) ?? throw new JsonException("オブジェクトではありません"); }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            output.WriteLine($"--from の元ブロックを読めません: {blockFile} ({ex.Message})");
            return null;
        }

        var id = name + ":" + name;
        root["id"] = id;

        // 絵の参照（texture と textures の 3 面）を付け替える。同じ絵は同じ新しい名前になる。
        var artMap = new Dictionary<string, string>(StringComparer.Ordinal);
        string Remap(string art)
        {
            if (!artMap.TryGetValue(art, out var mapped))
            {
                mapped = artMap.Count == 0 ? name : $"{name}_{artMap.Count + 1}";
                artMap[art] = mapped;
            }
            return mapped;
        }
        if (root["texture"] is JsonValue tex && tex.TryGetValue<string>(out var t) && IsArt(t))
            root["texture"] = "art:" + Remap(t.Substring(4));
        if (root["textures"] is JsonObject faces)
        {
            foreach (var key in new[] { "top", "side", "bottom" })
            {
                if (faces[key] is JsonValue fv && fv.TryGetValue<string>(out var f) && IsArt(f))
                    faces[key] = "art:" + Remap(f.Substring(4));
            }
        }

        var files = new List<(string Rel, byte[] Bytes)>
        {
            ($"blocks/{name}.json", Encode(root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n")),
        };

        foreach (var (srcArt, newArt) in artMap)
        {
            var png = Path.Combine(srcMod, "textures", srcArt + ".png");
            if (!File.Exists(png))
            {
                output.WriteLine($"--from の絵が見つかりません: {png}");
                return null;
            }
            files.Add(($"textures/{newArt}.png", File.ReadAllBytes(png)));
            var sidecar = Path.Combine(srcMod, "textures", srcArt + ".art.json");
            if (File.Exists(sidecar)) files.Add(($"textures/{newArt}.art.json", File.ReadAllBytes(sidecar)));
        }
        return files;
    }

    private static bool IsArt(string s) => s.StartsWith("art:", StringComparison.Ordinal);

    // 名前空間フォルダの blocks/*.json のうち、"id" が一致する最初のファイル（ファイル名順）。
    private static string? FindBlockFile(string modDir, string id)
    {
        var dir = Path.Combine(modDir, "blocks");
        if (!Directory.Exists(dir)) return null;
        foreach (var file in Directory.GetFiles(dir).OrderBy(f => f, StringComparer.Ordinal))
        {
            if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file, Encoding.UTF8));
                if (doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("id", out var idEl)
                    && idEl.ValueKind == JsonValueKind.String
                    && idEl.GetString() == id)
                    return file;
            }
            catch (Exception ex) when (ex is JsonException or IOException or DecoderFallbackException) { }
        }
        return null;
    }

    private static byte[] Encode(string text) => new UTF8Encoding(false).GetBytes(text);

    // 市松模様（8px の升 2 色）の絵。絵エディタが読む .art.json と、ローダーが読む .png の両方を同じ絵で作る。
    private static bool IsLight(int x, int y) => ((x / Cell) + (y / Cell)) % 2 == 0;

    private static string ArtJson()
    {
        var rows = new List<string>();
        for (var y = 0; y < Size; y++)
        {
            var cells = new List<string>();
            for (var x = 0; x < Size; x++) cells.Add($"\"{(IsLight(x, y) ? Light : Dark)}\"");
            rows.Add("[" + string.Join(",", cells) + "]");
        }
        return "{\"format\":\"sandbox-art\",\"version\":1,\"width\":" + Size + ",\"height\":" + Size
            + ",\"active_layer\":\"layer1\",\"layers\":[{\"name\":\"layer1\",\"visible\":true,\"pixels\":["
            + string.Join(",", rows) + "]}]}";
    }

    private static byte[] MakePng()
    {
        // 各行の先頭にフィルタ種別 0（なし）を置き、RGBA の画素を並べる
        var raw = new List<byte>();
        for (var y = 0; y < Size; y++)
        {
            raw.Add(0);
            for (var x = 0; x < Size; x++)
            {
                var v = IsLight(x, y) ? (byte)0x82 : (byte)0x70;
                raw.Add(v); raw.Add(v); raw.Add(v); raw.Add(255);
            }
        }
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
            z.Write(raw.ToArray());

        var header = new List<byte>();
        header.AddRange(BigEndian(Size));
        header.AddRange(BigEndian(Size));
        header.AddRange(new byte[] { 8, 6, 0, 0, 0 }); // 8 ビット、RGBA、圧縮・フィルタ・インターレース無し

        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        WriteChunk(png, "IHDR", header.ToArray());
        WriteChunk(png, "IDAT", compressed.ToArray());
        WriteChunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    private static byte[] BigEndian(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        s.Write(BigEndian(data.Length));
        s.Write(typeBytes);
        s.Write(data);
        var crcInput = new byte[typeBytes.Length + data.Length];
        typeBytes.CopyTo(crcInput, 0);
        data.CopyTo(crcInput, typeBytes.Length);
        s.Write(BigEndian((int)Crc32(crcInput)));
    }

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    private static uint Crc32(byte[] bytes)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in bytes) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }
}
