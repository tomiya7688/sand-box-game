using System.Text.Json;
using System.Text.RegularExpressions;

namespace SandBox.Core;

/// <summary>確認用の台本 JSON の読込と検証。未知のキー・範囲外・形の誤りは、場所つきの理由で失敗させる。</summary>
public static class ScenarioJson
{
    private static readonly string[] RootAllowed = { "name", "setup", "steps" };
    private static readonly string[] SetupAllowed = { "player", "yaw_degrees", "pitch_degrees", "blocks" };
    private static readonly string[] BlockAllowed = { "block", "pos", "facing" };
    private static readonly string[] ExpectKinds = { "selected_block", "look_block", "block_at", "state_at" };
    private static readonly string[] BlockAtAllowed = { "pos", "block" };
    private static readonly string[] StateAtAllowed = { "pos", "state" };

    private static readonly Regex KeyPattern = new(@"^[A-Za-z0-9_]+\z", RegexOptions.Compiled);
    private static readonly Regex SnapPattern = new(@"^[a-z0-9_-]+\z", RegexOptions.Compiled);

    private static readonly Dictionary<string, Facing> Facings = new()
    {
        ["north"] = Facing.North, ["east"] = Facing.East, ["south"] = Facing.South, ["west"] = Facing.West,
    };

    /// <summary>台本を読む。成功なら台本、失敗なら null を返し、理由を error に入れる。例外は外へ出さない。</summary>
    public static Scenario? Parse(string json, out string error)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var scenario = ParseRoot(doc.RootElement);
            return scenario;
        }
        catch (ScenarioFormatException ex)
        {
            error = ex.Message;
            return null;
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }

    private static Scenario ParseRoot(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) throw Fail("", "ルートがオブジェクトではありません");
        CheckKeys(root, RootAllowed, "");

        if (!root.TryGetProperty("name", out var nameEl) || nameEl.ValueKind != JsonValueKind.String
            || string.IsNullOrEmpty(nameEl.GetString()))
            throw Fail("name", "name が無いか空の文字列です");
        var name = nameEl.GetString()!;

        var setup = root.TryGetProperty("setup", out var setupEl)
            ? ParseSetup(setupEl)
            : new ScenarioSetup(8, 12, 8, 0, 0, Array.Empty<SetupBlock>());

        if (!root.TryGetProperty("steps", out var stepsEl) || stepsEl.ValueKind != JsonValueKind.Array)
            throw Fail("steps", "steps が無いか配列ではありません");
        if (stepsEl.GetArrayLength() == 0) throw Fail("steps", "steps が空です");

        var names = new HashSet<string>();
        var steps = new List<ScenarioStep>();
        var i = 0;
        foreach (var stepEl in stepsEl.EnumerateArray())
        {
            steps.Add(ParseStep(stepEl, JsonPath.Index("steps", i), names));
            i++;
        }
        if (!steps.Any(st => st is SnapStep)) throw Fail("steps", "撮影するステップ（snap）が 1 つもありません");
        return new Scenario(name, setup, steps);
    }

    private static ScenarioSetup ParseSetup(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) throw Fail("setup", "setup がオブジェクトではありません");
        CheckKeys(el, SetupAllowed, "setup");

        var px = 8.0; var py = 12.0; var pz = 8.0;
        if (el.TryGetProperty("player", out var playerEl))
        {
            var (x, y, z) = ParseVec3Double(playerEl, "setup.player");
            px = x; py = y; pz = z;
        }

        var yaw = Number(el, "yaw_degrees", "setup", double.MinValue, double.MaxValue, 0);
        var pitch = Number(el, "pitch_degrees", "setup", -89, 89, 0);

        var blocks = new List<SetupBlock>();
        if (el.TryGetProperty("blocks", out var blocksEl))
        {
            if (blocksEl.ValueKind != JsonValueKind.Array) throw Fail("setup.blocks", "blocks が配列ではありません");
            var i = 0;
            foreach (var b in blocksEl.EnumerateArray())
            {
                blocks.Add(ParseSetupBlock(b, JsonPath.Index("setup.blocks", i)));
                i++;
            }
        }
        return new ScenarioSetup(px, py, pz, yaw, pitch, blocks);
    }

    private static SetupBlock ParseSetupBlock(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Object) throw Fail(path, "ブロックの指定がオブジェクトではありません");
        CheckKeys(el, BlockAllowed, path);

        var block = RequireId(el, "block", path);
        if (!el.TryGetProperty("pos", out var posEl)) throw Fail(JsonPath.Prop(path, "pos"), "pos がありません");
        var pos = ParseVec3Int(posEl, JsonPath.Prop(path, "pos"));

        var facing = Facing.North;
        if (el.TryGetProperty("facing", out var facingEl))
        {
            var fp = JsonPath.Prop(path, "facing");
            if (facingEl.ValueKind != JsonValueKind.String || !Facings.TryGetValue(facingEl.GetString()!, out facing))
                throw Fail(fp, "facing は north / east / south / west のいずれかです");
        }
        return new SetupBlock(block, pos, facing);
    }

    private static ScenarioStep ParseStep(JsonElement el, string path, HashSet<string> names)
    {
        if (el.ValueKind != JsonValueKind.Object) throw Fail(path, "ステップがオブジェクトではありません");

        var kinds = new[] { "key", "click", "wait", "snap" }.Where(k => el.TryGetProperty(k, out _)).ToArray();
        if (kinds.Length != 1)
            throw Fail(path, "ステップの種類（key / click / wait / snap）は 1 つだけ指定してください");

        switch (kinds[0])
        {
            case "key":
            {
                CheckKeys(el, new[] { "key", "hold_seconds" }, path);
                var key = RequireMatch(el, "key", path, KeyPattern, "キー名は英数字と _ のみです");
                var hold = Number(el, "hold_seconds", path, 0, 10, 0);
                return new KeyStep(key, hold);
            }
            case "click":
            {
                CheckKeys(el, new[] { "click" }, path);
                var cp = JsonPath.Prop(path, "click");
                if (el.GetProperty("click").ValueKind != JsonValueKind.String
                    || el.GetProperty("click").GetString() is not ("left" or "right"))
                    throw Fail(cp, "click は left か right です");
                return new ClickStep(el.GetProperty("click").GetString()!);
            }
            case "wait":
            {
                CheckKeys(el, new[] { "wait" }, path);
                var seconds = Number(el, "wait", path, 0, 60, 0);
                return new WaitStep(seconds);
            }
            default:
            {
                CheckKeys(el, new[] { "snap", "expect", "within_seconds" }, path);
                var name = RequireMatch(el, "snap", path, SnapPattern, "スナップ名は小文字・数字・_・- のみです");
                if (!names.Add(name)) throw Fail(JsonPath.Prop(path, "snap"), $"snap の名前が重複しています: {name}");

                var expect = new List<Expectation>();
                if (el.TryGetProperty("expect", out var expEl))
                {
                    var ep = JsonPath.Prop(path, "expect");
                    if (expEl.ValueKind != JsonValueKind.Array) throw Fail(ep, "expect が配列ではありません");
                    var i = 0;
                    foreach (var x in expEl.EnumerateArray())
                    {
                        expect.Add(ParseExpectation(x, JsonPath.Index(ep, i)));
                        i++;
                    }
                }
                if (expect.Count == 0) throw Fail(JsonPath.Prop(path, "expect"), "検査（expect）が 1 つもありません");
                var within = Number(el, "within_seconds", path, 0, 30, 0);
                return new SnapStep(name, expect, within);
            }
        }
    }

    private static Expectation ParseExpectation(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Object) throw Fail(path, "expect の要素がオブジェクトではありません");
        var kinds = ExpectKinds.Where(k => el.TryGetProperty(k, out _)).ToArray();
        if (kinds.Length != 1) throw Fail(path, "expect の要素は 1 種類だけ指定してください");

        switch (kinds[0])
        {
            case "selected_block":
                CheckKeys(el, new[] { "selected_block" }, path);
                return new SelectedBlockExpect(RequireId(el, "selected_block", path));
            case "look_block":
            {
                CheckKeys(el, new[] { "look_block" }, path);
                var lp = JsonPath.Prop(path, "look_block");
                var v = el.GetProperty("look_block");
                if (v.ValueKind == JsonValueKind.Null) return new LookBlockExpect(null);
                if (v.ValueKind != JsonValueKind.String || !NamespacedId.TryParse(v.GetString(), out _))
                    throw Fail(lp, "look_block は ID 文字列か null です");
                return new LookBlockExpect(v.GetString());
            }
            case "block_at":
            {
                CheckKeys(el, new[] { "block_at" }, path);
                var bp = JsonPath.Prop(path, "block_at");
                var inner = el.GetProperty("block_at");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(bp, "block_at がオブジェクトではありません");
                CheckKeys(inner, BlockAtAllowed, bp);
                var pos = ParseVec3Int(RequireElement(inner, "pos", bp), JsonPath.Prop(bp, "pos"));
                return new BlockAtExpect(pos, RequireId(inner, "block", bp));
            }
            default:
            {
                CheckKeys(el, new[] { "state_at" }, path);
                var sp = JsonPath.Prop(path, "state_at");
                var inner = el.GetProperty("state_at");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(sp, "state_at がオブジェクトではありません");
                CheckKeys(inner, StateAtAllowed, sp);
                var pos = ParseVec3Int(RequireElement(inner, "pos", sp), JsonPath.Prop(sp, "pos"));
                var state = RequireMatch(inner, "state", sp, null, "state は空でない文字列です");
                return new StateAtExpect(pos, state);
            }
        }
    }

    // ---- 小さな検証ヘルパー ----

    private static void CheckKeys(JsonElement obj, string[] allowed, string path)
    {
        if (JsonKeys.TryFindUnknown(obj, allowed, out var unknown))
            throw Fail(path, $"未知のキーです: {unknown}");
    }

    private static JsonElement RequireElement(JsonElement obj, string key, string path)
    {
        if (!obj.TryGetProperty(key, out var v)) throw Fail(JsonPath.Prop(path, key), $"{key} がありません");
        return v;
    }

    private static string RequireId(JsonElement obj, string key, string path)
    {
        var v = RequireElement(obj, key, path);
        var p = JsonPath.Prop(path, key);
        if (v.ValueKind != JsonValueKind.String || !NamespacedId.TryParse(v.GetString(), out _))
            throw Fail(p, $"{key} が不正な ID です（名前空間:名前）");
        return v.GetString()!;
    }

    /// <summary>文字列を読み、pattern（null なら空でないことだけ）に合うか確かめる。</summary>
    private static string RequireMatch(JsonElement obj, string key, string path, Regex? pattern, string message)
    {
        var v = RequireElement(obj, key, path);
        var p = JsonPath.Prop(path, key);
        if (v.ValueKind != JsonValueKind.String) throw Fail(p, $"{key} が文字列ではありません");
        var s = v.GetString()!;
        if (pattern is null ? s.Length == 0 : !pattern.IsMatch(s)) throw Fail(p, message);
        return s;
    }

    /// <summary>数値を読み、範囲（両端を含む）に入るか確かめる。無ければ fallback を返す。</summary>
    private static double Number(JsonElement obj, string key, string path, double min, double max, double fallback)
    {
        if (!obj.TryGetProperty(key, out var v)) return fallback;
        var p = JsonPath.Prop(path, key);
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out var d) || d < min || d > max)
            throw Fail(p, $"{key} は {min}〜{max} の数である必要があります");
        return d;
    }

    private static (double, double, double) ParseVec3Double(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 3)
            throw Fail(path, "[x,y,z] の 3 つの数である必要があります");
        var values = new double[3];
        var i = 0;
        foreach (var v in el.EnumerateArray())
        {
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out values[i]))
                throw Fail(path, "[x,y,z] の 3 つの数である必要があります");
            i++;
        }
        return (values[0], values[1], values[2]);
    }

    private static WorldPos ParseVec3Int(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 3)
            throw Fail(path, "[x,y,z] の整数 3 つである必要があります");
        var values = new int[3];
        var i = 0;
        foreach (var v in el.EnumerateArray())
        {
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out values[i]))
                throw Fail(path, "[x,y,z] の整数 3 つである必要があります");
            i++;
        }
        return new WorldPos(values[0], values[1], values[2]);
    }

    private static ScenarioFormatException Fail(string path, string message) => new(JsonPath.Error(path, message));

    /// <summary>台本の誤りを、場所つきの文で運ぶ内部用の例外。Parse の外へは出さない。</summary>
    private sealed class ScenarioFormatException : Exception
    {
        public ScenarioFormatException(string message) : base(message) { }
    }
}
