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
            // 隔離モードの保存は一時フォルダへ行く（実データの world には触れない）
            var saveRoot = IsolatedSaveRoot.Choose(System.IO.Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));
            config = config with { Isolated = true, IsolatedPreset = preset, SaveRootDir = saveRoot, OnReady = main => SetupVisualCheck(main, args) };
            // 台本の setup.floor で地形を選ぶ。既定は平らな地面（台本が前提にするので、terrain-1 にはしない）
            config = ReadSetup(args) switch
            {
                { NoFloor: true } => config with { WorldGeneratorFactory = _ => new EmptyWorldGenerator() },
                { TerrainOne: true, TerrainTwo: true } => config with { WorldGeneratorFactory = registry => CreateTerrainOne(registry, WorldGenSelection.Terrain2) },
                { TerrainOne: true } => config with { WorldGeneratorFactory = registry => CreateTerrainOne(registry, WorldGenSelection.Terrain1) },
                _ => config with { WorldGeneratorFactory = registry => new FlatTerrainGenerator(registry, 8) },
            };
        }

        var mainScene = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
        mainScene.Config = config;
        AddChild(mainScene);
    }

    /// <summary>台本の初期状態を読む。読めない台本は null（後段の SetupVisualCheck がエラーにする）。</summary>
    private static ScenarioSetup? ReadSetup(VisualCheckArgs args)
    {
        try
        {
            return ScenarioJson.Parse(System.IO.File.ReadAllText(args.ScenarioPath), out _)?.Setup;
        }
        catch (System.Exception e) when (e is System.IO.IOException or System.UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>terrain-1 / terrain-2 の生成器を作る（seed は Main.DefaultSeed と同じ 12345。version で洞窟の有無を選ぶ）。mod は使い捨てのレジストリで読み、ブロック ID は引数の registry で引く。</summary>
    private static IWorldGenerator CreateTerrainOne(BlockRegistry registry, string version)
    {
        const long TerrainOneSeed = 12345;
        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report,
            new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        var modsDir = System.Environment.GetEnvironmentVariable("SANDBOX_MODS_DIR");
        loader.LoadMods(modsDir is { Length: > 0 } ? modsDir : ProjectSettings.GlobalizePath("res://mods"));
        foreach (var w in report.Warnings) GD.PushWarning(w);

        var warnings = new System.Collections.Generic.List<string>();
        try
        {
            var start = TerrainOneStart.Create(registry, loader.Biomes, loader.WorldGen, loader.Ores, TerrainOneSeed, null, warnings, version);
            foreach (var w in warnings) GD.PushWarning(w);
            return start.Generator;
        }
        catch (System.InvalidOperationException e)
        {
            foreach (var w in warnings) GD.PushWarning(w);
            GD.PushError(e.Message);
            return new EmptyWorldGenerator();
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
