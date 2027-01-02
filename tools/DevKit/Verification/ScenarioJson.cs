using System.Text.Json;
using System.Text.RegularExpressions;

namespace SandBox.Core;

/// <summary>確認用の台本 JSON の読み込みと検証。未知のキー・範囲外・形の誤りは、場所つきの理由で失敗させる。</summary>
public static class ScenarioJson
{
    private static readonly string[] RootAllowed = { "name", "setup", "steps", "expect_files", "expect_png_size", "fixture_mods" };
    private static readonly string[] SetupAllowed = { "player", "yaw_degrees", "pitch_degrees", "blocks", "floor", "containers", "flying", "reach", "random_tick_speed" };
    private static readonly string[] ContainerAllowed = { "pos", "items" };
    private static readonly string[] BlockAllowed = { "block", "pos", "fill", "facing" };
    /// <summary>setup.blocks の fill で置くマスの合計の上限。</summary>
    private const int MaxFillCells = 4096;
    private static readonly string[] ExpectKinds = { "selected_block", "look_block", "block_at", "state_at",
        "band_luminance_delta", "band_blue_red_delta", "image_mean_color", "point_luminance_ratio", "point_fog_distance", "region_variation",
        "frame_diff_ratio", "point_foam_brightness", "point_color_distance", "point_blue_red_delta", "block_count", "player_in", "flying" };
    private static readonly string[] ViewAllowed = { "player", "yaw_degrees", "pitch_degrees" };
    private static readonly string[] BlockAtAllowed = { "pos", "block" };
    private static readonly string[] BlockCountAllowed = { "from", "to", "block", "count" };
    private static readonly string[] StateAtAllowed = { "pos", "state" };

    private static readonly Regex KeyPattern = new(@"^[A-Za-z0-9_]+(\+[A-Za-z0-9_]+)*\z", RegexOptions.Compiled);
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
            // System.Text.Json は重複キーを後勝ちで黙って捨てるので、ルートも入れ子も読み込みの前に拒否する
            var dupError = BehaviorJson.FindDuplicateKey(json);
            if (dupError is not null) { error = dupError; return null; }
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
        return new Scenario(name, setup, steps, ParseExpectFiles(root), ParseExpectPngSizes(root));
    }

    // 大きさを確かめる PNG。file は expect_files と同じ相対パス、width と height は 1 以上の整数。
    private static IReadOnlyList<PngSizeExpect>? ParseExpectPngSizes(JsonElement root)
    {
        if (!root.TryGetProperty("expect_png_size", out var el)) return null;
        if (el.ValueKind != JsonValueKind.Array) throw Fail("expect_png_size", "expect_png_size が配列ではありません");
        var list = new List<PngSizeExpect>();
        var i = 0;
        foreach (var item in el.EnumerateArray())
        {
            var p = JsonPath.Index("expect_png_size", i);
            if (item.ValueKind != JsonValueKind.Object) throw Fail(p, "file、width、height を持つオブジェクトです");
            foreach (var prop in item.EnumerateObject())
                if (prop.Name is not ("file" or "width" or "height")) throw Fail(p, $"未知のキーです: {prop.Name}");
            if (!item.TryGetProperty("file", out var f) || f.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(f.GetString()))
                throw Fail(p, "file は空でない文字列です");
            var file = f.GetString()!;
            if (!IsRelativeArtPath(file))
                throw Fail(p, "相対パス（/ 区切り、.. と : なし）で指定してください");
            if (!item.TryGetProperty("width", out var w) || !w.TryGetInt32(out var width) || width <= 0)
                throw Fail(p, "width は 1 以上の整数です");
            if (!item.TryGetProperty("height", out var h) || !h.TryGetInt32(out var height) || height <= 0)
                throw Fail(p, "height は 1 以上の整数です");
            list.Add(new PngSizeExpect(file, width, height));
            i++;
        }
        return list;
    }

    // 保存先（SANDBOX_ART_DIR）からの相対パスだけを許す。絶対パスと .. は誤りにする。
    private static IReadOnlyList<string>? ParseExpectFiles(JsonElement root)
    {
        if (!root.TryGetProperty("expect_files", out var el)) return null;
        if (el.ValueKind != JsonValueKind.Array) throw Fail("expect_files", "expect_files が配列ではありません");
        var files = new List<string>();
        var i = 0;
        foreach (var f in el.EnumerateArray())
        {
            var p = JsonPath.Index("expect_files", i);
            if (f.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(f.GetString()))
                throw Fail(p, "ファイル名は空でない文字列です");
            var path = f.GetString()!;
            if (!IsRelativeArtPath(path))
                throw Fail(p, "相対パス（/ 区切り、.. と : なし）で指定してください");
            files.Add(path);
            i++;
        }
        return files;
    }

    // 保存先からの相対パスか。/ 始まり、\、.. と空のセグメント、: （ドライブ文字 C:/ を含む）を拒む。
    private static bool IsRelativeArtPath(string p) =>
        !p.StartsWith('/') && !p.Contains('\\') && !p.Contains(':') && !p.Split('/').Any(seg => seg is ".." or "");

    private static (int X, int Y) ParsePoint(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 2
            || el.EnumerateArray().Any(v => v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || n < 0 || n > 10000))
            throw Fail(path, "座標は 0〜10000 の整数 2 つの配列 [x, y] です");
        return (el[0].GetInt32(), el[1].GetInt32());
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
            var fillCells = 0;
            foreach (var b in blocksEl.EnumerateArray())
            {
                ParseSetupBlock(b, JsonPath.Index("setup.blocks", i), blocks, ref fillCells);
                i++;
            }
        }
        var noFloor = false;
        var terrainOne = false;
        var terrainTwo = false;
        if (el.TryGetProperty("floor", out var floorEl))
        {
            var floor = floorEl.ValueKind == JsonValueKind.String ? floorEl.GetString() : null;
            if (floor == "none") noFloor = true;
            else if (floor == "terrain-1") terrainOne = true;
            else if (floor == "terrain-2") { terrainOne = true; terrainTwo = true; }
            else throw Fail("setup.floor", "floor は \"none\" か \"terrain-1\" か \"terrain-2\" だけを指定できます");
        }
        // 容器の中身（初期値）。pos は容器のブロックの位置、items はアイテム名 → 個数（1 以上 9999 以下）
        var containers = new List<SetupContainer>();
        if (el.TryGetProperty("containers", out var containersEl))
        {
            if (containersEl.ValueKind != JsonValueKind.Array) throw Fail("setup.containers", "containers が配列ではありません");
            var ci = 0;
            foreach (var c in containersEl.EnumerateArray())
            {
                var cp = JsonPath.Index("setup.containers", ci++);
                if (c.ValueKind != JsonValueKind.Object) throw Fail(cp, "pos と items を持つオブジェクトです");
                CheckKeys(c, ContainerAllowed, cp);
                if (!c.TryGetProperty("pos", out var posEl)) throw Fail(cp, "pos がありません");
                var (x, y, z) = ParseVec3Double(posEl, JsonPath.Prop(cp, "pos"));
                if (!c.TryGetProperty("items", out var itemsEl) || itemsEl.ValueKind != JsonValueKind.Object)
                    throw Fail(cp, "items がオブジェクトではありません");
                var items = new Dictionary<string, int>();
                foreach (var prop in itemsEl.EnumerateObject())
                {
                    if (!NamespacedId.TryParse(prop.Name, out _)) throw Fail(JsonPath.Prop(cp, "items"), $"アイテム ID が不正です: {prop.Name}");
                    if (!prop.Value.TryGetInt32(out var n) || n < 1 || n > 9999) throw Fail(JsonPath.Prop(cp, "items"), $"個数は 1〜9999 の整数です: {prop.Name}");
                    items[prop.Name] = n;
                }
                containers.Add(new SetupContainer(new WorldPos((int)x, (int)y, (int)z), items));
            }
        }
        var flying = true;
        if (el.TryGetProperty("flying", out var flyingEl))
        {
            if (flyingEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw Fail("setup.flying", "flying は真偽値です");
            flying = flyingEl.GetBoolean();
        }
        double? reach = el.TryGetProperty("reach", out _) ? Number(el, "reach", "setup", 0, 64, 0) : null;
        int tickSpeed = el.TryGetProperty("random_tick_speed", out _) ? (int)Number(el, "random_tick_speed", "setup", 0, 4096, 0) : 0;
        return new ScenarioSetup(px, py, pz, yaw, pitch, blocks, noFloor, terrainOne, terrainTwo, containers, flying, reach, tickSpeed);
    }

    /// <summary>setup.blocks の 1 件を読み、置くマスを blocks に足す。pos は 1 マス、fill は範囲内の全マス。</summary>
    private static void ParseSetupBlock(JsonElement el, string path, List<SetupBlock> blocks, ref int fillCells)
    {
        if (el.ValueKind != JsonValueKind.Object) throw Fail(path, "ブロックの指定がオブジェクトではありません");
        CheckKeys(el, BlockAllowed, path);

        var block = RequireId(el, "block", path);
        var hasPos = el.TryGetProperty("pos", out var posEl);
        var hasFill = el.TryGetProperty("fill", out var fillEl);
        if (hasPos == hasFill) throw Fail(path, "pos と fill のどちらか一方が必要です");

        var facing = Facing.North;
        if (el.TryGetProperty("facing", out var facingEl))
        {
            var fp = JsonPath.Prop(path, "facing");
            if (facingEl.ValueKind != JsonValueKind.String || !Facings.TryGetValue(facingEl.GetString()!, out facing))
                throw Fail(fp, "facing は north / east / south / west のいずれかです");
        }

        if (hasPos)
        {
            var posPath = JsonPath.Prop(path, "pos");
            var pos = ParseVec3Int(posEl, posPath);
            if (pos.Y < 0 || pos.Y > Chunk.Height - 1)
                throw Fail(posPath, $"pos の y は 0〜{Chunk.Height - 1} の範囲で指定してください: {pos.Y}");
            blocks.Add(new SetupBlock(block, pos, facing));
            return;
        }

        var fillPath = JsonPath.Prop(path, "fill");
        var (min, max) = ParseFill(fillEl, fillPath);
        // マス数の上限を先に検査する（高さの検査より前。範囲が大きすぎる台本は上限の理由で落とす）
        var cells = FillCellCount(min, max, fillCells);
        if (cells < 0)
            throw Fail(fillPath, $"fill で置くマスの合計が {MaxFillCells} を超えています");
        if (min.Y < 0 || max.Y > Chunk.Height - 1)
            throw Fail(fillPath, $"fill の y1 と y2 は 0〜{Chunk.Height - 1} の範囲で指定してください: {min.Y}〜{max.Y}");
        fillCells += (int)cells;
        // 数えるのは long。int.MaxValue を境界に持つ範囲で ++ が折り返して終わらなくなるのを防ぐ（max を超えても止まる）。
        for (long x = min.X; x <= max.X; x++)
            for (long y = min.Y; y <= max.Y; y++)
                for (long z = min.Z; z <= max.Z; z++)
                    blocks.Add(new SetupBlock(block, new WorldPos((int)x, (int)y, (int)z), facing));
    }

    /// <summary>
    /// 両端を含む範囲のマス数を数える。上限（filledSoFar を足して MaxFillCells）を超えたら -1 を返す。
    /// 各軸を掛けるたびに検査するので、積は上限の約 2^32 倍までしか膨らまず、long でも折り返さない。
    /// </summary>
    private static long FillCellCount(WorldPos min, WorldPos max, int filledSoFar)
    {
        long cells = 1;
        foreach (var width in new long[] { (long)max.X - min.X + 1, (long)max.Y - min.Y + 1, (long)max.Z - min.Z + 1 })
        {
            cells *= width;
            if (filledSoFar + cells > MaxFillCells) return -1;
        }
        return cells;
    }

    /// <summary>[x1,y1,z1,x2,y2,z2] を読む。両端を含む範囲で、各軸で min &lt;= max である必要がある。</summary>
    private static (WorldPos Min, WorldPos Max) ParseFill(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 6)
            throw Fail(path, "[x1,y1,z1,x2,y2,z2] の整数 6 つである必要があります");
        var values = new int[6];
        var i = 0;
        foreach (var v in el.EnumerateArray())
        {
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out values[i]))
                throw Fail(path, "[x1,y1,z1,x2,y2,z2] の整数 6 つである必要があります");
            i++;
        }
        if (values[0] > values[3] || values[1] > values[4] || values[2] > values[5])
            throw Fail(path, "min は max 以下である必要があります（x1 <= x2, y1 <= y2, z1 <= z2）");
        return (new WorldPos(values[0], values[1], values[2]), new WorldPos(values[3], values[4], values[5]));
    }

    private static ScenarioStep ParseStep(JsonElement el, string path, HashSet<string> names)
    {
        if (el.ValueKind != JsonValueKind.Object) throw Fail(path, "ステップがオブジェクトではありません");

        var kinds = new[] { "key", "keydown", "keyup", "focus", "click", "wait", "snap", "move", "drag", "type", "view", "close" }.Where(k => el.TryGetProperty(k, out _)).ToArray();
        if (kinds.Length != 1)
            throw Fail(path, "ステップの種類（key / keydown / keyup / focus / click / wait / snap / move / drag / type / view / close）は 1 つだけ指定してください");

        switch (kinds[0])
        {
            case "keydown":
            case "keyup":
            {
                CheckKeys(el, new[] { kinds[0] }, path);
                var key = RequireMatch(el, kinds[0], path, KeyPattern, "キー名は英数字と _ と + のみです");
                return new KeyHoldStep(key, kinds[0] == "keydown");
            }
            case "focus":
            {
                CheckKeys(el, new[] { "focus" }, path);
                var target = el.GetProperty("focus").ValueKind == JsonValueKind.String ? el.GetProperty("focus").GetString() : null;
                if (target is not ("away" or "back")) throw Fail(JsonPath.Prop(path, "focus"), "focus は away か back です");
                return new FocusStep(target);
            }
            case "view":
            {
                CheckKeys(el, new[] { "view" }, path);
                var vp = JsonPath.Prop(path, "view");
                var inner = el.GetProperty("view");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(vp, "view がオブジェクトではありません");
                CheckKeys(inner, ViewAllowed, vp);
                WorldPoint? player = inner.TryGetProperty("player", out var playerEl)
                    ? ParseWorldPoint(playerEl, JsonPath.Prop(vp, "player")) : null;
                var yaw = Number(inner, "yaw_degrees", vp, double.MinValue, double.MaxValue, double.NaN);
                var pitch = Number(inner, "pitch_degrees", vp, -89, 89, double.NaN);
                if (double.IsNaN(yaw) || double.IsNaN(pitch)) throw Fail(vp, "yaw_degrees と pitch_degrees の両方が必要です");
                return new ViewStep(player, yaw, pitch);
            }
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
                    || el.GetProperty("click").GetString() is not ("left" or "right" or "middle"))
                    throw Fail(cp, "click は left / middle / right のいずれかです");
                return new ClickStep(el.GetProperty("click").GetString()!);
            }
            case "close":
            {
                CheckKeys(el, new[] { "close" }, path);
                var cp = JsonPath.Prop(path, "close");
                if (el.GetProperty("close").ValueKind != JsonValueKind.String
                    || el.GetProperty("close").GetString() is not ("stay" or "exit"))
                    throw Fail(cp, "close は stay か exit です");
                return new CloseStep(el.GetProperty("close").GetString()!);
            }
            case "wait":
            {
                CheckKeys(el, new[] { "wait" }, path);
                var seconds = Number(el, "wait", path, 0, 60, 0);
                return new WaitStep(seconds);
            }
            case "move":
            {
                CheckKeys(el, new[] { "move" }, path);
                var (x, y) = ParsePoint(el.GetProperty("move"), JsonPath.Prop(path, "move"));
                return new MoveStep(x, y);
            }
            case "drag":
            {
                CheckKeys(el, new[] { "drag" }, path);
                var dp = JsonPath.Prop(path, "drag");
                var d = el.GetProperty("drag");
                if (d.ValueKind != JsonValueKind.Object) throw Fail(dp, "drag がオブジェクトではありません");
                CheckKeys(d, new[] { "from", "via", "to" }, dp);
                var from = ParsePoint(RequireElement(d, "from", dp), JsonPath.Prop(dp, "from"));
                var to = ParsePoint(RequireElement(d, "to", dp), JsonPath.Prop(dp, "to"));
                var via = new List<(int X, int Y)>();
                if (d.TryGetProperty("via", out var viaEl))
                {
                    var vp = JsonPath.Prop(dp, "via");
                    if (viaEl.ValueKind != JsonValueKind.Array) throw Fail(vp, "via が配列ではありません");
                    var i = 0;
                    foreach (var v in viaEl.EnumerateArray()) { via.Add(ParsePoint(v, JsonPath.Index(vp, i))); i++; }
                }
                return new DragStep(from, via, to);
            }
            case "type":
            {
                CheckKeys(el, new[] { "type" }, path);
                if (el.GetProperty("type").ValueKind != JsonValueKind.String || el.GetProperty("type").GetString()!.Length == 0)
                    throw Fail(JsonPath.Prop(path, "type"), "type は空でない文字列です");
                return new TypeStep(el.GetProperty("type").GetString()!);
            }
            default:
            {
                CheckKeys(el, new[] { "snap", "expect", "within_seconds", "water_time" }, path);
                var name = RequireMatch(el, "snap", path, SnapPattern, "スナップ名は小文字・数字・_・- のみです");
                if (names.Contains(name)) throw Fail(JsonPath.Prop(path, "snap"), $"snap の名前が重複しています: {name}");

                // 期待値は、この snap より前に撮った名前（names は追加前の既出の集合）だけを参照できる
                var expect = new List<Expectation>();
                if (el.TryGetProperty("expect", out var expEl))
                {
                    var ep = JsonPath.Prop(path, "expect");
                    if (expEl.ValueKind != JsonValueKind.Array) throw Fail(ep, "expect が配列ではありません");
                    var i = 0;
                    foreach (var x in expEl.EnumerateArray())
                    {
                        expect.Add(ParseExpectation(x, JsonPath.Index(ep, i), names));
                        i++;
                    }
                }
                if (expect.Count == 0) throw Fail(JsonPath.Prop(path, "expect"), "検査（expect）が 1 つもありません");
                var within = Number(el, "within_seconds", path, 0, 30, 0);
                double? waterTime = el.TryGetProperty("water_time", out _) ? Number(el, "water_time", path, 0, 1000, 0) : null;
                names.Add(name);
                return new SnapStep(name, expect, within, waterTime);
            }
        }
    }

    private static Expectation ParseExpectation(JsonElement el, string path, HashSet<string> names)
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
            case "player_in":
            {
                CheckKeys(el, new[] { "player_in" }, path);
                var pp = JsonPath.Prop(path, "player_in");
                var inner = el.GetProperty("player_in");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(pp, "player_in がオブジェクトではありません");
                CheckKeys(inner, new[] { "from", "to" }, pp);
                var from = ParseWorldPoint(RequireElement(inner, "from", pp), JsonPath.Prop(pp, "from"));
                var to = ParseWorldPoint(RequireElement(inner, "to", pp), JsonPath.Prop(pp, "to"));
                return new PlayerInExpect(from, to);
            }
            case "flying":
            {
                CheckKeys(el, new[] { "flying" }, path);
                var v = el.GetProperty("flying");
                if (v.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) throw Fail(JsonPath.Prop(path, "flying"), "flying は真偽値です");
                return new FlyingExpect(v.GetBoolean());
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
            case "block_count":
            {
                CheckKeys(el, new[] { "block_count" }, path);
                var cp = JsonPath.Prop(path, "block_count");
                var inner = el.GetProperty("block_count");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(cp, "block_count がオブジェクトではありません");
                CheckKeys(inner, BlockCountAllowed, cp);
                var from = ParseVec3Int(RequireElement(inner, "from", cp), JsonPath.Prop(cp, "from"));
                var to = ParseVec3Int(RequireElement(inner, "to", cp), JsonPath.Prop(cp, "to"));
                if (from.X > to.X || from.Y > to.Y || from.Z > to.Z)
                    throw Fail(cp, "from は to 以下の各成分である必要があります");
                long volume = (long)(to.X - from.X + 1) * (to.Y - from.Y + 1) * (to.Z - from.Z + 1);
                if (volume > MaxFillCells)
                    throw Fail(cp, $"箱が大きすぎます（{MaxFillCells} マス以下）: {volume}");
                var countEl = RequireElement(inner, "count", cp);
                if (countEl.ValueKind != JsonValueKind.Number || !countEl.TryGetInt32(out var count) || count < 0)
                    throw Fail(JsonPath.Prop(cp, "count"), "count は 0 以上の整数である必要があります");
                return new BlockCountExpect(from, to, RequireId(inner, "block", cp), count);
            }
            case "band_luminance_delta":
            case "band_blue_red_delta":
            {
                var kind = kinds[0];
                CheckKeys(el, new[] { kind }, path);
                var kp = JsonPath.Prop(path, kind);
                var inner = el.GetProperty(kind);
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, $"{kind} がオブジェクトではありません");
                CheckKeys(inner, new[] { "a", "b", "min_delta" }, kp);
                var a = ParseBand(RequireElement(inner, "a", kp), JsonPath.Prop(kp, "a"));
                var b = ParseBand(RequireElement(inner, "b", kp), JsonPath.Prop(kp, "b"));
                var md = RequireNumber(inner, "min_delta", kp);
                return kind == "band_luminance_delta"
                    ? new BandLuminanceDeltaExpect(a, b, md)
                    : new BandBlueRedDeltaExpect(a, b, md);
            }
            case "image_mean_color":
            {
                CheckKeys(el, new[] { "image_mean_color" }, path);
                var kp = JsonPath.Prop(path, "image_mean_color");
                var inner = el.GetProperty("image_mean_color");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "image_mean_color がオブジェクトではありません");
                CheckKeys(inner, new[] { "r", "g", "b", "saturation" }, kp);
                // 条件が 1 つも無いと、既定の範囲（全ての値）で必ず合格になる。何も検査しない台本は誤りにする（#195）
                if (!inner.EnumerateObject().Any())
                    throw Fail(kp, "image_mean_color には r・g・b・saturation のどれか 1 つ以上を書いてください（空の検査は何も検査しない）");
                return new ImageMeanColorExpect(
                    OptionalRange(inner, "r", kp, 0, 255), OptionalRange(inner, "g", kp, 0, 255),
                    OptionalRange(inner, "b", kp, 0, 255), OptionalRange(inner, "saturation", kp, 0, 1));
            }
            case "point_luminance_ratio":
            {
                CheckKeys(el, new[] { "point_luminance_ratio" }, path);
                var kp = JsonPath.Prop(path, "point_luminance_ratio");
                var inner = el.GetProperty("point_luminance_ratio");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "point_luminance_ratio がオブジェクトではありません");
                CheckKeys(inner, new[] { "a", "b", "min", "max" }, kp);
                var a = ParseWorldPoint(RequireElement(inner, "a", kp), JsonPath.Prop(kp, "a"));
                var b = ParseWorldPoint(RequireElement(inner, "b", kp), JsonPath.Prop(kp, "b"));
                double? min = inner.TryGetProperty("min", out _) ? RequireNumber(inner, "min", kp) : null;
                double? max = inner.TryGetProperty("max", out _) ? RequireNumber(inner, "max", kp) : null;
                if (min is null && max is null) throw Fail(kp, "min と max の少なくとも一方が必要です");
                return new PointLuminanceRatioExpect(a, b, min, max);
            }
            case "point_fog_distance":
            {
                CheckKeys(el, new[] { "point_fog_distance" }, path);
                var kp = JsonPath.Prop(path, "point_fog_distance");
                var inner = el.GetProperty("point_fog_distance");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "point_fog_distance がオブジェクトではありません");
                CheckKeys(inner, new[] { "near", "far", "min_gain" }, kp);
                var near = ParseWorldPoint(RequireElement(inner, "near", kp), JsonPath.Prop(kp, "near"));
                var far = ParseWorldPoint(RequireElement(inner, "far", kp), JsonPath.Prop(kp, "far"));
                return new PointFogDistanceExpect(near, far, RequireNumber(inner, "min_gain", kp));
            }
            case "region_variation":
            {
                CheckKeys(el, new[] { "region_variation" }, path);
                var kp = JsonPath.Prop(path, "region_variation");
                var inner = el.GetProperty("region_variation");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "region_variation がオブジェクトではありません");
                CheckKeys(inner, new[] { "at", "half", "min_stddev" }, kp);
                var at = ParseWorldPoint(RequireElement(inner, "at", kp), JsonPath.Prop(kp, "at"));
                var half = 4;
                if (inner.TryGetProperty("half", out var halfEl))
                {
                    if (halfEl.ValueKind != JsonValueKind.Number || !halfEl.TryGetInt32(out half) || half < 0 || half > 32)
                        throw Fail(JsonPath.Prop(kp, "half"), "half は 0〜32 の整数である必要があります");
                }
                return new RegionVariationExpect(at, half, RequireNumber(inner, "min_stddev", kp));
            }
            case "frame_diff_ratio":
            {
                CheckKeys(el, new[] { "frame_diff_ratio" }, path);
                var kp = JsonPath.Prop(path, "frame_diff_ratio");
                var inner = el.GetProperty("frame_diff_ratio");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "frame_diff_ratio がオブジェクトではありません");
                CheckKeys(inner, new[] { "against", "region", "tolerance", "min", "max" }, kp);
                var against = RequireMatch(inner, "against", kp, SnapPattern, "against はスナップ名（小文字・数字・_・-）です");
                if (!names.Contains(against))
                    throw Fail(JsonPath.Prop(kp, "against"), $"against は前に撮ったスナップの名前である必要があります: {against}");
                var region = ParseRegion(RequireElement(inner, "region", kp), JsonPath.Prop(kp, "region"));
                var tolerance = 3;
                if (inner.TryGetProperty("tolerance", out var tolEl))
                {
                    if (tolEl.ValueKind != JsonValueKind.Number || !tolEl.TryGetInt32(out tolerance) || tolerance < 0 || tolerance > 255)
                        throw Fail(JsonPath.Prop(kp, "tolerance"), "tolerance は 0〜255 の整数である必要があります");
                }
                double? min = inner.TryGetProperty("min", out _) ? RequireNumber(inner, "min", kp) : null;
                double? max = inner.TryGetProperty("max", out _) ? RequireNumber(inner, "max", kp) : null;
                if (min is null && max is null) throw Fail(kp, "min と max の少なくとも一方が必要です");
                return new FrameDiffRatioExpect(against, region, tolerance, min, max);
            }
            case "point_foam_brightness":
            {
                CheckKeys(el, new[] { "point_foam_brightness" }, path);
                var kp = JsonPath.Prop(path, "point_foam_brightness");
                var inner = el.GetProperty("point_foam_brightness");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "point_foam_brightness がオブジェクトではありません");
                CheckKeys(inner, new[] { "shore", "center", "min_delta" }, kp);
                var shore = ParseWorldPoint(RequireElement(inner, "shore", kp), JsonPath.Prop(kp, "shore"));
                var center = ParseWorldPoint(RequireElement(inner, "center", kp), JsonPath.Prop(kp, "center"));
                return new PointFoamBrightnessExpect(shore, center, RequireNumber(inner, "min_delta", kp));
            }
            case "point_color_distance":
            {
                CheckKeys(el, new[] { "point_color_distance" }, path);
                var kp = JsonPath.Prop(path, "point_color_distance");
                var inner = el.GetProperty("point_color_distance");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "point_color_distance がオブジェクトではありません");
                CheckKeys(inner, new[] { "a", "b", "min", "max" }, kp);
                var a = ParseWorldPoint(RequireElement(inner, "a", kp), JsonPath.Prop(kp, "a"));
                var b = ParseWorldPoint(RequireElement(inner, "b", kp), JsonPath.Prop(kp, "b"));
                double? min = inner.TryGetProperty("min", out _) ? RequireNumber(inner, "min", kp) : null;
                double? max = inner.TryGetProperty("max", out _) ? RequireNumber(inner, "max", kp) : null;
                if (min is null && max is null) throw Fail(kp, "min と max の少なくとも一方が必要です");
                return new PointColorDistanceExpect(a, b, min, max);
            }
            case "point_blue_red_delta":
            {
                CheckKeys(el, new[] { "point_blue_red_delta" }, path);
                var kp = JsonPath.Prop(path, "point_blue_red_delta");
                var inner = el.GetProperty("point_blue_red_delta");
                if (inner.ValueKind != JsonValueKind.Object) throw Fail(kp, "point_blue_red_delta がオブジェクトではありません");
                CheckKeys(inner, new[] { "a", "b", "min_delta" }, kp);
                var a = ParseWorldPoint(RequireElement(inner, "a", kp), JsonPath.Prop(kp, "a"));
                var b = ParseWorldPoint(RequireElement(inner, "b", kp), JsonPath.Prop(kp, "b"));
                return new PointBlueRedDeltaExpect(a, b, RequireNumber(inner, "min_delta", kp));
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

    private static double RequireNumber(JsonElement obj, string key, string path)
    {
        var v = RequireElement(obj, key, path);
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out var d))
            throw Fail(JsonPath.Prop(path, key), $"{key} が数ではありません");
        return d;
    }

    private static (double, double) ParsePair(JsonElement el, string path, string what)
    {
        if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 2)
            throw Fail(path, $"{what} の 2 つの数である必要があります");
        var values = new double[2];
        var i = 0;
        foreach (var v in el.EnumerateArray())
        {
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out values[i]))
                throw Fail(path, $"{what} の 2 つの数である必要があります");
            i++;
        }
        return (values[0], values[1]);
    }

    private static Band ParseBand(JsonElement el, string path)
    {
        var (top, bottom) = ParsePair(el, path, "[top,bottom]");
        if (top < 0 || bottom > 1) throw Fail(path, "top と bottom は 0〜1 の範囲である必要があります");
        if (!(top < bottom)) throw Fail(path, "top は bottom より小さい必要があります（top < bottom）");
        return new Band(top, bottom);
    }

    private static Range OptionalRange(JsonElement obj, string key, string path, double lo, double hi)
    {
        if (!obj.TryGetProperty(key, out var el)) return new Range(lo, hi);
        var p = JsonPath.Prop(path, key);
        var (min, max) = ParsePair(el, p, "[min,max]");
        if (min < lo || max > hi || min > max)
            throw Fail(p, $"{key} は {lo}〜{hi} の範囲で min <= max である必要があります");
        return new Range(min, max);
    }

    /// <summary>[x0,y0,x1,y1] の 4 つの数（画面の 0..1 の割合、x0 &lt; x1、y0 &lt; y1）。</summary>
    private static double[] ParseRegion(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array || el.GetArrayLength() != 4)
            throw Fail(path, "region は [x0,y0,x1,y1] の 4 つの数です");
        var values = new double[4];
        var i = 0;
        foreach (var v in el.EnumerateArray())
        {
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetDouble(out values[i]))
                throw Fail(path, "region は [x0,y0,x1,y1] の 4 つの数です");
            i++;
        }
        if (values.Any(v => v < 0 || v > 1) || !(values[0] < values[2]) || !(values[1] < values[3]))
            throw Fail(path, "region は 0〜1 の範囲で、x0 < x1、y0 < y1 である必要があります");
        return values;
    }

    private static WorldPoint ParseWorldPoint(JsonElement el, string path)
    {
        var (x, y, z) = ParseVec3Double(el, path);
        return new WorldPoint(x, y, z);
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
