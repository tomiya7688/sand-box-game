using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>
/// 確認用ハーネス。--visual-check のときだけ Main が足す。
/// 台本の初期状態を作り、外部（tests/visual のスクリプト）が cmd/ に置く番号つきの指示に従って、
/// 画面の保存と検査を行い、result.json を書いて終了する。
/// </summary>
public sealed partial class VisualCheckHarness : Node
{
    private const int ReadyFrames = 30;
    private const int SettleFrames = 30;
    /// <summary>準備が整わないまま待ち続けてよい時間（秒）。超えたら失敗にする。</summary>
    private const double ReadyTimeoutSeconds = 60.0;

    private enum Phase { WaitReady, Settle, Running, Finished }

    private VisualCheckArgs _args = null!;
    private Scenario _scenario = null!;
    private World _world = null!;
    private BlockRegistry _registry = null!;
    private BehaviorEngine _engine = null!;
    private PlayerController _player = null!;
    private Probe _probe = null!;

    private Phase _phase = Phase.WaitReady;
    private int _frames;
    private double _elapsed;
    private string _cmdDir = "";
    private string _doneDir = "";
    private readonly HashSet<int> _handled = new();
    private readonly List<SnapResult> _snaps = new();

    // 実行中の SnapStep（無ければ null）
    private int _snapIndex;
    private SnapStep? _snap;
    private double _snapElapsed;
    private bool _snapSaving;

    public void Setup(VisualCheckArgs args, Scenario scenario, World world, BlockRegistry registry,
        BehaviorEngine engine, PlayerController player)
    {
        _args = args;
        _scenario = scenario;
        _world = world;
        _registry = registry;
        _engine = engine;
        _player = player;
        _probe = new Probe(world, registry, engine, player);
        _cmdDir = Path.Combine(args.OutDir, "cmd");
        _doneDir = Path.Combine(args.OutDir, "done");
        try
        {
            Directory.CreateDirectory(_cmdDir);
            Directory.CreateDirectory(_doneDir);
        }
        catch (System.Exception e) when (e is IOException or System.UnauthorizedAccessException)
        {
            Fail($"出力先を作れない: {e.Message}");
            return;
        }
        // 視点の位置のチャンクを読み込ませるため、位置だけは準備の前に移す。ブロックと向きは準備ができてから適用する
        var s = scenario.Setup;
        player.GlobalPosition = new Vector3((float)s.PlayerX, (float)s.PlayerY, (float)s.PlayerZ);
    }

    public override void _Process(double delta)
    {
        if (_phase == Phase.Finished) return;
        _frames++;
        _elapsed += delta;

        switch (_phase)
        {
            case Phase.WaitReady:
                if (_elapsed > ReadyTimeoutSeconds) { Fail("チャンクの読込が時間内に終わらなかった"); return; }
                if (IsReady()) ApplySetup();
                break;
            case Phase.Settle:
                if (_frames >= _settleUntil)
                {
                    TryWrite(Path.Combine(_args.OutDir, "ready"), "");
                    _phase = Phase.Running;
                }
                break;
            case Phase.Running:
                Run(delta);
                break;
        }
    }

    private int _settleUntil;

    /// <summary>台本のブロックと視点の位置のチャンクが読込済みで、メッシュの作り直しが残っておらず、30 フレーム経った。</summary>
    private bool IsReady()
    {
        if (_frames < ReadyFrames) return false;
        var s = _scenario.Setup;
        var eye = new WorldPos(Mathf.FloorToInt((float)s.PlayerX), Mathf.FloorToInt((float)s.PlayerY), Mathf.FloorToInt((float)s.PlayerZ));
        if (_world.GetChunk(eye.Chunk) is null) return false;
        foreach (var b in _scenario.Setup.Blocks)
            if (_world.GetChunk(b.Pos.Chunk) is null) return false;
        foreach (var chunk in _world.LoadedChunks)
            if (chunk.MeshDirty) return false;
        return true;
    }

    private void ApplySetup()
    {
        var s = _scenario.Setup;
        foreach (var b in s.Blocks)
        {
            if (!_registry.TryIdOf(b.Block, out var id)) { Fail($"setup のブロックが未登録: {b.Block}"); return; }
            if (b.Pos.Y < 0 || b.Pos.Y >= Chunk.Height) { Fail($"setup のブロックの高さが範囲外: {b.Block} {b.Pos}"); return; }
            _world.SetBlock(b.Pos, id, b.Facing);
        }
        _player.GlobalPosition = new Vector3((float)s.PlayerX, (float)s.PlayerY, (float)s.PlayerZ);
        _player.SetLook(s.YawDegrees, s.PitchDegrees);
        _settleUntil = _frames + SettleFrames;
        _phase = Phase.Settle;
    }

    private void Run(double delta)
    {
        if (_snap is not null)
        {
            StepSnap(delta);
            return;
        }

        // 番号の小さい未処理の指示から 1 つずつ処理する
        var next = NextCommand();
        if (next is { } n)
        {
            _handled.Add(n);
            if (n >= 0 && n < _scenario.Steps.Count && _scenario.Steps[n] is SnapStep snap)
            {
                _snapIndex = n;
                _snap = snap;
                _snapElapsed = 0;
                _snapSaving = false;
                StepSnap(0);
            }
            else
            {
                MarkDone(n);
            }
            return;
        }

        if (File.Exists(Path.Combine(_cmdDir, "finish"))) Finish();
    }

    private int? NextCommand()
    {
        int? best = null;
        foreach (var path in Directory.EnumerateFiles(_cmdDir))
        {
            var name = Path.GetFileName(path);
            if (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) continue;
            if (_handled.Contains(n)) continue;
            if (best is null || n < best) best = n;
        }
        return best;
    }

    /// <summary>毎フレーム検査を行い、全て合格か時間切れで確定する。</summary>
    private void StepSnap(double delta)
    {
        if (_snapSaving) return;
        _snapElapsed += delta;
        var snap = _snap!;
        var outcomes = new List<CheckOutcome>();
        var allPassed = true;
        foreach (var e in snap.Expect)
        {
            var o = ExpectationEvaluator.Evaluate(_probe, e);
            outcomes.Add(o);
            if (!o.Passed) allPassed = false;
        }
        if (allPassed || _snapElapsed >= snap.WithinSeconds)
        {
            _snapSaving = true;
            _ = SaveSnapAsync(snap, outcomes, allPassed);
        }
    }

    private async System.Threading.Tasks.Task SaveSnapAsync(SnapStep snap, List<CheckOutcome> outcomes, bool passed)
    {
        // 検査が通った時点の描画が終わるのを 1 フレーム待ってから画面を保存する
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string? image = null;
        var fileName = snap.Name + ".png";
        var img = GetViewport().GetTexture()?.GetImage();
        if (img is not null && img.SavePng(Path.Combine(_args.OutDir, fileName)) == Error.Ok) image = fileName;
        else GD.PushWarning($"画面を保存できなかった: {fileName}");

        _snaps.Add(new SnapResult(_snapIndex, snap.Name, image, passed, outcomes));
        var index = _snapIndex;
        _snap = null;
        MarkDone(index);
    }

    private void MarkDone(int index) => TryWrite(Path.Combine(_doneDir, index.ToString(CultureInfo.InvariantCulture)), "");

    private void Finish()
    {
        var result = new VisualCheckResult(_scenario.Name, _snaps, null);
        TryWrite(Path.Combine(_args.OutDir, "result.json"), result.ToJson());
        _phase = Phase.Finished;
        GetTree().Quit(result.Passed ? 0 : 1);
    }

    /// <summary>失敗を result.json に書いて、終了コード 1 で終わる。</summary>
    private void Fail(string error)
    {
        GD.PushError(error);
        var result = new VisualCheckResult(_scenario.Name, _snaps, error);
        TryWrite(Path.Combine(_args.OutDir, "result.json"), result.ToJson());
        _phase = Phase.Finished;
        GetTree().Quit(1);
    }

    private static void TryWrite(string path, string content)
    {
        try { File.WriteAllText(path, content); }
        catch (System.Exception e) when (e is IOException or System.UnauthorizedAccessException)
        {
            GD.PushError($"ファイルを書けない: {path}: {e.Message}");
        }
    }

    /// <summary>ゲームの今の状態を検査へ渡す。</summary>
    private sealed class Probe : IGameProbe
    {
        private readonly World _world;
        private readonly BlockRegistry _registry;
        private readonly BehaviorEngine _engine;
        private readonly PlayerController _player;

        public Probe(World world, BlockRegistry registry, BehaviorEngine engine, PlayerController player)
        {
            _world = world;
            _registry = registry;
            _engine = engine;
            _player = player;
        }

        public string SelectedBlock() => _player.SelectedBlockName;

        public string? LookBlock() => _player.LookBlockName();

        public string? BlockAt(WorldPos pos)
        {
            if (pos.Y < 0 || pos.Y >= Chunk.Height || _world.GetChunk(pos.Chunk) is null) return null;
            return _registry.Get(_world.GetBlock(pos)).Name;
        }

        public string? StateAt(WorldPos pos) => _engine.CurrentStateName(pos);
    }
}
