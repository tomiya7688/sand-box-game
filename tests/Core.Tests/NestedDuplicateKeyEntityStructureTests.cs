using SandBox.Core;

namespace Core.Tests;

// #409: エンティティ（spawn の中）と構造物テンプレート（セル・実 mods/base の cottage.json）の入れ子の重複キーは、
// 後勝ちで黙って捨てず、キーの名前つきで拒否する。ルートの重複は従来どおり受け入れる（警告のみ）。
public class NestedDuplicateKeyEntityStructureTests
{
    private static string RealCottagePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods", "base", "structures", "cottage.json");
    }

    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:stairs", true, new Color32(128, 96, 64), null,
            new BlockShape("stairs", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>())));
        reg.Register(new BlockDefinition("base:glass_pane", true, new Color32(200, 220, 255)));
        return reg;
    }

    // ---- EntityJson ----

    [Fact]
    public void Entity_NestedDuplicateSpawnOn_IsRejectedWithKeyName()
    {
        var json = "{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"on\":\"base:grass\",\"on\":\"base:stone\"}}";

        var def = EntityJson.Parse(json, out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("on", error);
    }

    [Fact]
    public void Entity_NestedDuplicateSpawnLightMax_IsRejectedWithKeyName()
    {
        var json = "{\"id\":\"t:e\",\"health\":5,\"speed\":1,\"spawn\":{\"light\":{\"min\":1,\"max\":3,\"max\":9}}}";

        var def = EntityJson.Parse(json, out var error);

        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("spawn.light", error);
    }

    [Fact]
    public void Entity_RootDuplicateKey_IsAcceptedWithNote()
    {
        // ルートの重複は拒否せず、後の値を使い、注意を 1 件残す
        var json = "{\"id\":\"t:e\",\"health\":5,\"health\":7,\"speed\":1}";
        var notes = new List<string>();

        var def = EntityJson.Parse(json, out var error, notes);

        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(7, def!.Health);
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("health"));
    }

    // ---- StructureTemplateJson（実 mods/base/structures/cottage.json を使う） ----

    [Fact]
    public void Structure_RealCottage_ParsesWithoutChanges()
    {
        var text = File.ReadAllText(RealCottagePath());

        var r = StructureTemplateJson.Parse(text, MakeRegistry());

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.NotNull(r.Template);
    }

    [Fact]
    public void Structure_RealCottage_DuplicateInSecondCell_IsCorruptWithCellIndex()
    {
        var text = File.ReadAllText(RealCottagePath());
        var damaged = text.Replace("{ \"p\": [1, 0, 0], \"b\": 0 }", "{ \"p\": [1, 0, 0], \"b\": 0, \"b\": 0 }");
        Assert.NotEqual(text, damaged);

        var r = StructureTemplateJson.Parse(damaged, MakeRegistry());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Null(r.Template);
        Assert.Contains("キーが重複しています", r.Error);
        Assert.Contains("cells[1]", r.Error);
    }

    [Fact]
    public void Structure_RealCottage_DuplicateInLastCell_IsCorruptWithCellIndex()
    {
        var text = File.ReadAllText(RealCottagePath());
        var damaged = text.Replace("{ \"p\": [0, 1, 1], \"b\": 2 }", "{ \"p\": [0, 1, 1], \"b\": 2, \"p\": [0, 1, 1] }");
        Assert.NotEqual(text, damaged);

        var r = StructureTemplateJson.Parse(damaged, MakeRegistry());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Contains("キーが重複しています", r.Error);
        Assert.Contains("cells[7]", r.Error);
    }

    [Fact]
    public void Structure_RealCottage_DuplicateRootKey_StillParses()
    {
        var text = File.ReadAllText(RealCottagePath());
        var damaged = text.Replace("\"format\": 1,", "\"format\": 1, \"format\": 1,");
        Assert.NotEqual(text, damaged);

        var r = StructureTemplateJson.Parse(damaged, MakeRegistry());

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.NotNull(r.Template);
    }
}
