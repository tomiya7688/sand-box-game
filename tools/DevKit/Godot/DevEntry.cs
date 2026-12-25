using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>
/// 開発用の起動口。環境変数とコマンド引数（--visual-check / --water-parity）を読むのはここだけで、
/// 結果を GameConfig にして Main に渡す。通常起動は Main.tscn を直接開く。
/// </summary>
public partial class DevEntry : Node
{
    public override void _Ready()
    {
        var userArgs = OS.GetCmdlineUserArgs();

        // 波の式の比較（--water-parity）だけは、ワールドを作らずに検査して終了する
        if (WaterParityCheck.IsRequested(userArgs))
        {
            AddChild(new WaterParityCheck());
            return;
        }

        var args = VisualCheckArgs.Parse(userArgs, out var argError);
        if (args is null && argError != "") GD.PushWarning($"確認用の引数が不正なため通常起動する: {argError}");

        var config = new GameConfig
        {
            ModsDir = System.Environment.GetEnvironmentVariable("SANDBOX_MODS_DIR"),
            ArtRootDir = System.Environment.GetEnvironmentVariable("SANDBOX_ART_DIR"),
        };
        if (args is not null)
        {
            var preset = VisualCheckGraphics.Resolve(System.Environment.GetEnvironmentVariable(VisualCheckGraphics.EnvName), out var presetWarning);
            if (presetWarning is not null) GD.PushWarning(presetWarning);
            config = config with { Isolated = true, IsolatedPreset = preset, OnReady = main => SetupVisualCheck(main, args) };
            // 台本は平らな地面を前提にするので、新しいワールドでも terrain-1 にしない
            config = WantsNoFloor(args)
                ? config with { WorldGeneratorFactory = _ => new EmptyWorldGenerator() }
                : config with { WorldGeneratorFactory = registry => new FlatTerrainGenerator(registry, 8) };
        }

        var mainScene = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
        mainScene.Config = config;
        AddChild(mainScene);
    }

    /// <summary>台本が地面なし（setup.floor = none）を求めているか。読めない台本は false（後段でエラーにする）。</summary>
    private static bool WantsNoFloor(VisualCheckArgs args)
    {
        try
        {
            var s = ScenarioJson.Parse(System.IO.File.ReadAllText(args.ScenarioPath), out _);
            return s is not null && s.Setup.NoFloor;
        }
        catch (System.Exception e) when (e is System.IO.IOException or System.UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>確認用ハーネスを Main に足す。台本が読めなければ result.json にエラーを書いて終了する。</summary>
    private void SetupVisualCheck(Main main, VisualCheckArgs args)
    {
        string? error = null;
        Scenario? scenario = null;
        try
        {
            scenario = ScenarioJson.Parse(System.IO.File.ReadAllText(args.ScenarioPath), out var parseError);
            if (scenario is null) error = $"台本を読めない: {parseError}";
        }
        catch (System.Exception e) when (e is System.IO.IOException or System.UnauthorizedAccessException)
        {
            error = $"台本を読めない: {e.Message}";
        }

        if (scenario is null)
        {
            GD.PushError(error!);
            try
            {
                System.IO.Directory.CreateDirectory(args.OutDir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(args.OutDir, "result.json"),
                    new VisualCheckResult("", System.Array.Empty<SnapResult>(), error).ToJson());
            }
            catch (System.Exception e) when (e is System.IO.IOException or System.UnauthorizedAccessException)
            {
                GD.PushError($"result.json を書けない: {e.Message}");
            }
            GetTree().Quit(1);
            return;
        }

        var harness = new VisualCheckHarness();
        main.AddChild(harness);
        harness.Setup(args, scenario, main.World, main.Registry, main.Engine, main.Player);
    }
}
