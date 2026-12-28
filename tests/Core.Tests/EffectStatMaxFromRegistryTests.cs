using SandBox.Core;
using Xunit;

namespace Core.Tests;

// damage / restore_hunger の量の上限は、数値の登録簿（mods/*/stats）の Max から読む。C# の定数（20）には持たない。
public class EffectStatMaxFromRegistryTests
{
    // 体力・空腹の最大だけを指定した登録簿（変化は無し）。
    private static StatRegistry Defs(int healthMax, int hungerMax)
    {
        var defs = new StatRegistry();
        defs.Register(new StatDefinition("health", "体力", 0, healthMax, healthMax, Array.Empty<StatChange>(), 60));
        defs.Register(new StatDefinition("hunger", "空腹", 0, hungerMax, hungerMax, Array.Empty<StatChange>(), null));
        return defs;
    }

    // idle の入場時に 1 つの作用を行い、すぐ idle に戻る行動の JSON。
    private static string OnEnter(string effect) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{\"idle\":{\"on_enter\":[" + effect + "],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    private static string Damage(int amount) => OnEnter("{\"damage\":{\"stat\":\"health\",\"amount\":" + amount + "}}");
    private static string Restore(int amount) => OnEnter("{\"restore_hunger\":{\"stat\":\"hunger\",\"amount\":" + amount + "}}");

    [Fact]
    public void DamageAmount_AcceptsHealthMaxFromRegistry()
    {
        var def = BehaviorJson.Parse(Damage(30), out var error, null, Defs(healthMax: 30, hungerMax: 20));

        Assert.True(def is not null, error);
    }

    [Fact]
    public void DamageAmount_RejectsAboveHealthMaxFromRegistry()
    {
        var def = BehaviorJson.Parse(Damage(31), out var error, null, Defs(healthMax: 30, hungerMax: 20));

        Assert.Null(def);
        Assert.Contains("amount", error);
    }

    [Fact]
    public void RestoreHungerAmount_AcceptsHungerMaxFromRegistry()
    {
        var def = BehaviorJson.Parse(Restore(30), out var error, null, Defs(healthMax: 20, hungerMax: 30));

        Assert.True(def is not null, error);
    }

    [Fact]
    public void RestoreHungerAmount_RejectsAboveHungerMaxFromRegistry()
    {
        var def = BehaviorJson.Parse(Restore(31), out var error, null, Defs(healthMax: 20, hungerMax: 30));

        Assert.Null(def);
        Assert.Contains("amount", error);
    }
}
