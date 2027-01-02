using System.Text;
using System.Text.Json;

namespace SandBox.Core;

public enum StructureParseKind { Ok, Corrupt, Unresolved }

/// <summary>Ok のとき Template が非 null。Warnings は、向きを捨てたなどの警告（失敗ではない）。Error は Ok 以外の理由（場所つき）。</summary>
public sealed record StructureParseResult(StructureParseKind Kind, StructureTemplate? Template, string Error, IReadOnlyList<string> Warnings);

/// <summary>構造物テンプレートの JSON の読み込みと書出し。読み込みは判定順（壊れている → 解決できない）に従う。</summary>
public static class StructureTemplateJson
{
    private const int Format = 1;
    private static readonly string[] TopKeys = { "format", "name", "size", "palette", "cells", "replaceable" };
    private static readonly string[] CellKeys = { "p", "b", "f" };
    private static readonly Dictionary<string, Facing> Facings = new()
    {
        ["north"] = Facing.North, ["east"] = Facing.East, ["south"] = Facing.South, ["west"] = Facing.West,
    };

    public static StructureParseResult Parse(string json, BlockRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        try
        {
            using var doc = JsonDocument.Parse(json);
            // 入れ子（cells の各セルなど）の重複キーは後勝ちで黙って捨てられるので拒否する（ルートの重複は対象外）
            var dupError = BehaviorJson.FindDuplicateKey(json, skipRoot: true);
            if (dupError is not null) return Fail(StructureParseKind.Corrupt, dupError);
            return ParseRoot(doc.RootElement, registry);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return Fail(StructureParseKind.Corrupt, "JSON 不正: " + ex.Message);
        }
    }

    /// <summary>決定的な出力: cells は (Y, Z, X) の昇順、palette は初出の順、f は Facing が非 null のセルだけ。format は 1。インデント 2。</summary>
    public static string Serialize(StructureTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);

        var palette = new List<string>();
        var index = new Dictionary<string, int>();
        foreach (var c in template.Cells)
        {
            if (index.ContainsKey(c.Block)) continue;
            index[c.Block] = palette.Count;
            palette.Add(c.Block);
        }

        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteNumber("format", Format);
            if (template.Name is not null) w.WriteString("name", template.Name);

            w.WriteStartArray("size");
            w.WriteNumberValue(template.Size.X);
            w.WriteNumberValue(template.Size.Y);
            w.WriteNumberValue(template.Size.Z);
            w.WriteEndArray();

            w.WriteStartArray("palette");
            foreach (var name in palette) w.WriteStringValue(name);
            w.WriteEndArray();

            w.WriteStartArray("cells");
            foreach (var c in template.Cells)
            {
                w.WriteStartObject();
                w.WriteStartArray("p");
                w.WriteNumberValue(c.X);
                w.WriteNumberValue(c.Y);
                w.WriteNumberValue(c.Z);
                w.WriteEndArray();
                w.WriteNumber("b", index[c.Block]);
                if (c.Facing is { } f) w.WriteString("f", FacingName(f));
                w.WriteEndObject();
            }
            w.WriteEndArray();

            if (template.Replaceable.Count > 0)
            {
                w.WriteStartArray("replaceable");
                foreach (var name in template.Replaceable.OrderBy(s => s, StringComparer.Ordinal)) w.WriteStringValue(name);
                w.WriteEndArray();
            }

            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    private static StructureParseResult ParseRoot(JsonElement root, BlockRegistry registry)
    {
        if (root.ValueKind != JsonValueKind.Object) return Fail(StructureParseKind.Corrupt, "ルートがオブジェクトではありません");

        // 1. format
        if (!root.TryGetProperty("format", out var fmtEl) || fmtEl.ValueKind != JsonValueKind.Number || !fmtEl.TryGetInt64(out var fmt))
            return Fail(StructureParseKind.Corrupt, JsonPath.Error("format", "format が無いか整数ではありません"));
        if (fmt != Format)
            return Fail(StructureParseKind.Unresolved, JsonPath.Error("format", $"未対応の形式です: {fmt}"));

        // 2. 未知のキー（トップレベルとセル）
        if (JsonKeys.TryFindUnknown(root, TopKeys, out var unknownTop))
            return Fail(StructureParseKind.Unresolved, JsonPath.Error("", $"未知のキーです: {unknownTop}"));
        if (root.TryGetProperty("cells", out var cellsForKeys) && cellsForKeys.ValueKind == JsonValueKind.Array)
        {
            for (var i = 0; i < cellsForKeys.GetArrayLength(); i++)
            {
                var cell = cellsForKeys[i];
                if (cell.ValueKind == JsonValueKind.Object && JsonKeys.TryFindUnknown(cell, CellKeys, out var unknownCell))
                    return Fail(StructureParseKind.Unresolved, JsonPath.Error(JsonPath.Index("cells", i), $"未知のキーです: {unknownCell}"));
            }
        }

        // 3. 構造の誤り
        if (!root.TryGetProperty("size", out var sizeEl) || sizeEl.ValueKind != JsonValueKind.Array || sizeEl.GetArrayLength() != 3)
            return Fail(StructureParseKind.Corrupt, JsonPath.Error("size", "size は 3 つの整数の配列である必要があります"));
        var dims = new int[3];
        var maxDims = new[] { StructureLimits.MaxX, StructureLimits.MaxY, StructureLimits.MaxZ };
        for (var i = 0; i < 3; i++)
        {
            if (!TryInt(sizeEl[i], out dims[i]))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(JsonPath.Index("size", i), IntError(sizeEl[i],
                    "大きさは整数である必要があります")));
            if (dims[i] < 1 || dims[i] > maxDims[i])
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(JsonPath.Index("size", i),
                    $"大きさは 1 以上 {maxDims[i]} 以下の整数である必要があります"));
        }
        var size = new StructureSize(dims[0], dims[1], dims[2]);

        if (!root.TryGetProperty("palette", out var palEl) || palEl.ValueKind != JsonValueKind.Array)
            return Fail(StructureParseKind.Corrupt, JsonPath.Error("palette", "palette は文字列の配列である必要があります"));
        // パレットの件数は、箱のセル数の上限と同じで止める（#265）。超えてから List を伸ばさない。
        if (palEl.GetArrayLength() > StructureLimits.MaxCells)
            return Fail(StructureParseKind.Corrupt, JsonPath.Error("palette", $"パレットは最大 {StructureLimits.MaxCells} 件です"));
        var palette = new List<string>();
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var el in palEl.EnumerateArray())
        {
            var path = JsonPath.Index("palette", palette.Count);
            if (el.ValueKind != JsonValueKind.String)
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(path, "ブロック名が文字列ではありません"));
            if (!TryString(el, out var blockName))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(path, SurrogateError));
            if (blockName == "base:air")
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(path, "base:air はパレットに入れられません"));
            if (!seenNames.Add(blockName))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(path, $"ブロック名が重複しています: {blockName}"));
            palette.Add(blockName);
        }

        if (!root.TryGetProperty("cells", out var cellsEl) || cellsEl.ValueKind != JsonValueKind.Array)
            return Fail(StructureParseKind.Corrupt, JsonPath.Error("cells", "cells は配列である必要があります"));
        var cellCount = cellsEl.GetArrayLength();
        if (cellCount < 1)
            return Fail(StructureParseKind.Corrupt, JsonPath.Error("cells", "セルは 1 件以上必要です"));
        if (cellCount > StructureLimits.MaxCells)
            return Fail(StructureParseKind.Corrupt, JsonPath.Error("cells", $"セルは最大 {StructureLimits.MaxCells} 件です"));

        // 任意キーの null は省略と同じ扱いにして、警告を 1 件残す（Issue #60）
        var warnings = new List<string>();
        var cells = new List<StructureCell>(cellCount);
        var positions = new HashSet<(int, int, int)>();
        for (var i = 0; i < cellCount; i++)
        {
            var el = cellsEl[i];
            var path = JsonPath.Index("cells", i);
            if (el.ValueKind != JsonValueKind.Object)
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(path, "セルがオブジェクトではありません"));

            var pPath = JsonPath.Prop(path, "p");
            if (!el.TryGetProperty("p", out var pEl))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(pPath, "p がありません"));
            if (!TryVec3(pEl, out var x, out var y, out var z))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(pPath, "p は 3 つの整数の配列である必要があります"));
            if (x < 0 || x >= size.X || y < 0 || y >= size.Y || z < 0 || z >= size.Z)
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(pPath, $"座標が箱の外です（{x}, {y}, {z}）"));
            if (!positions.Add((x, y, z)))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(pPath, $"座標が重複しています（{x}, {y}, {z}）"));

            var bPath = JsonPath.Prop(path, "b");
            if (!el.TryGetProperty("b", out var bEl))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(bPath, "b がありません"));
            if (!TryInt(bEl, out var b))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(bPath, IntError(bEl, "b は整数である必要があります")));
            if (b < 0 || b >= palette.Count)
                return Fail(StructureParseKind.Corrupt, JsonPath.Error(bPath, $"b がパレットの範囲外です: {b}"));

            Facing? facing = null;
            BehaviorJson.NoteIfNull(el, "f", path, warnings);
            if (el.TryGetProperty("f", out var fEl) && fEl.ValueKind != JsonValueKind.Null)
            {
                var fPath = JsonPath.Prop(path, "f");
                if (fEl.ValueKind != JsonValueKind.String)
                    return Fail(StructureParseKind.Corrupt, JsonPath.Error(fPath,
                        "f は north / east / south / west のいずれかです"));
                if (!TryString(fEl, out var fs))
                    return Fail(StructureParseKind.Corrupt, JsonPath.Error(fPath, SurrogateError));
                if (!Facings.TryGetValue(fs, out var f))
                    return Fail(StructureParseKind.Corrupt, JsonPath.Error(fPath,
                        "f は north / east / south / west のいずれかです"));
                facing = f;
            }

            cells.Add(new StructureCell(x, y, z, palette[b], facing));
        }

        BehaviorJson.NoteIfNull(root, "name", "", warnings);
        BehaviorJson.NoteIfNull(root, "replaceable", "", warnings);

        var name = (string?)null;
        if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind != JsonValueKind.Null)
        {
            if (nameEl.ValueKind != JsonValueKind.String)
                return Fail(StructureParseKind.Corrupt, JsonPath.Error("name", "name が文字列ではありません"));
            if (!TryString(nameEl, out var nameValue))
                return Fail(StructureParseKind.Corrupt, JsonPath.Error("name", SurrogateError));
            name = nameValue;
        }

        var replaceable = new List<string>();
        if (root.TryGetProperty("replaceable", out var rEl) && rEl.ValueKind != JsonValueKind.Null)
        {
            if (rEl.ValueKind != JsonValueKind.Array)
                return Fail(StructureParseKind.Corrupt, JsonPath.Error("replaceable", "replaceable は文字列の配列である必要があります"));
            for (var i = 0; i < rEl.GetArrayLength(); i++)
            {
                var el = rEl[i];
                if (el.ValueKind != JsonValueKind.String)
                    return Fail(StructureParseKind.Corrupt, JsonPath.Error(JsonPath.Index("replaceable", i), "ブロック名が文字列ではありません"));
                if (!TryString(el, out var rName))
                    return Fail(StructureParseKind.Corrupt, JsonPath.Error(JsonPath.Index("replaceable", i), SurrogateError));
                replaceable.Add(rName);
            }
        }

        // 4. レジストリに無いブロック名は解決できない
        for (var i = 0; i < palette.Count; i++)
        {
            if (!registry.TryIdOf(palette[i], out _))
                return Fail(StructureParseKind.Unresolved, JsonPath.Error(JsonPath.Index("palette", i), $"不明なブロック {palette[i]}"));
        }

        // replaceable の名前が登録されていなければ、置換は一度も効かない。書き間違いに気づけるよう警告する（読み込みは続ける）。#124
        foreach (var r in replaceable)
        {
            if (!registry.TryIdOf(r, out _))
                warnings.Add($"replaceable の \"{r}\" は登録されていないブロック名です。このブロックは置き換えられません");
        }

        // 5. 正規化（向きの捨て・補完）。警告は失敗ではない。
        var normalized = new List<StructureCell>(cells.Count);
        foreach (var cell in cells)
        {
            var n = StructureNormalizer.NormalizeCell(cell, registry, out var warning);
            if (n is null)
                return Fail(StructureParseKind.Unresolved, warning ?? $"不明なブロック {cell.Block}");
            if (warning is not null) warnings.Add(warning);
            normalized.Add(n.Value);
        }

        if (!StructureTemplate.TryCreate(name, size, normalized, replaceable, out var template, out var error))
            return Fail(StructureParseKind.Corrupt, error);
        return new StructureParseResult(StructureParseKind.Ok, template, "", warnings);
    }

    private const string SurrogateError = "文字列が不正です（単独のサロゲートを含みます）";

    // GetString は単独のサロゲートで InvalidOperationException を投げる。場所を残すため、ここで受けて false にする。
    private static bool TryString(JsonElement el, out string value)
    {
        value = "";
        if (el.ValueKind != JsonValueKind.String) return false;
        try
        {
            value = el.GetString() ?? "";
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    // 整数として読めない値の文言。32 bit を超える整数は「整数ではない」と誤解させず、範囲外だと伝える（#155）。
    private static string IntError(JsonElement el, string notInt) =>
        el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out _)
            ? "値が 32 bit 整数の範囲を超えています"
            : notInt;

    private static bool TryInt(JsonElement el, out int value)
    {
        value = 0;
        return el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out value);
    }

    private static bool TryVec3(JsonElement el, out int x, out int y, out int z)
    {
        x = y = z = 0;
        if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 3) return false;
        return TryInt(el[0], out x) && TryInt(el[1], out y) && TryInt(el[2], out z);
    }

    private static string FacingName(Facing f) => f switch
    {
        Facing.North => "north",
        Facing.East => "east",
        Facing.South => "south",
        Facing.West => "west",
        _ => throw new ArgumentOutOfRangeException(nameof(f)),
    };

    private static StructureParseResult Fail(StructureParseKind kind, string error) =>
        new(kind, null, error, Array.Empty<string>());
}
