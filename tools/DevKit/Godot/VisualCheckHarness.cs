using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
    /// <summary>実行中に、最後に指示を処理してから何も進まないまま待ってよい時間（秒）。超えたら失敗にする。</summary>
    private const double RunningIdleTimeoutSeconds = 300.0;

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
    /// <summary>画面の保存などで起きた失敗。1 つでもあれば result.json の Error に入れ、終了コード 1 にする。</summary>
    private readonly List<string> _errors = new();
    /// <summary>地形の生成の失敗（無ければ null）。Finish で result.json の Error に入れ、合格にしない（#500）。</summary>
    private string? _generationError;
    private string _outDirFull = "";
    private double _idleElapsed;

    // 実行中の SnapStep（無ければ null）
    private int _snapIndex;
    private SnapStep? _snap;
    private double _snapElapsed;
    private bool _snapSaving;
    // 実行中の ViewStep の番号（無ければ null）と、始めてからの描画フレーム数
    private int? _viewIndex;
    private int _viewFrames;
    // 閉じる要求（{"close": ...} の手順）を渡す先。Main。無ければ閉じる手順は失敗にする
    private Node? _closeTarget;
    private RandomTickEngine? _randomTicks;
    // 保存済みの撮影の画素（frame_diff_ratio の比較用）。キーは snap の名前
    private readonly Dictionary<string, PixelBuffer> _pastShots = new();

    public void Setup(VisualCheckArgs args, Scenario scenario, World world, BlockRegistry registry,
        BehaviorEngine engine, PlayerController player, string? generationError = null, Node? closeTarget = null,
        RandomTickEngine? randomTicks = null)
    {
        _randomTicks = randomTicks;
        _generationError = generationError;
        _closeTarget = closeTarget;
        _args = args;
        _scenario = scenario;
        _world = world;
        _registry = registry;
        _engine = engine;
        _player = player;
        _probe = new Probe(world, registry, engine, player);
        try
        {
            // System.IO と Image.SavePng で同じ場所を指すよう、出力先は最初に絶対パスにしておく
            _outDirFull = Path.GetFullPath(args.OutDir);
            _cmdDir = Path.Combine(_outDirFull, "cmd");
            _doneDir = Path.Combine(_outDirFull, "done");
            Directory.CreateDirectory(_cmdDir);
            Directory.CreateDirectory(_doneDir);
        }
        catch (System.Exception e) when (e is IOException or System.UnauthorizedAccessException
                                             or System.ArgumentException or System.NotSupportedException)
        {
            Fail($"出力先を作れない: {e.Message}");
            return;
        }
        // 視点の位置のチャンクを読み込ませるため、位置だけは準備の前に移す。ブロックと向きは準備ができてから適用する
        var s = scenario.Setup;
        player.GlobalPosition = new Vector3((float)s.PlayerX, (float)s.PlayerY, (float)s.PlayerZ);
        // 読み込みと設定の間は落ちないように飛行で浮かせる（台本の flying は設定の後に反映する）
        player.Flying = true;
    }

    public override void _Process(double delta)
    {
        if (_phase == Phase.Finished) return;
        _frames++;
        _elapsed += delta;

        switch (_phase)
        {
            case Phase.WaitReady:
                if (_elapsed > ReadyTimeoutSeconds) { Fail("チャンクの読み込みが時間内に終わらなかった"); return; }
                if (IsReady()) ApplySetup();
                break;
            case Phase.Settle:
                // 設定の後も、メッシュの作り直しが残っている間は撮らない（#3）
                if (_frames >= _settleUntil && MeshesSettled())
                {
                    TryWrite(Path.Combine(_outDirFull, "ready"), "");
                    _phase = Phase.Running;
                    _idleElapsed = 0;
                }
                break;
            case Phase.Running:
                Run(delta);
                break;
        }
    }

    private int _settleUntil;

    /// <summary>台本のブロックと視点の位置のチャンクが読み込み済みで、メッシュの作り直しが残っておらず、30 フレーム経った。</summary>
    private bool IsReady()
    {
        if (_frames < ReadyFrames) return false;
        var s = _scenario.Setup;
        var eye = new WorldPos(Mathf.FloorToInt((float)s.PlayerX), Mathf.FloorToInt((float)s.PlayerY), Mathf.FloorToInt((float)s.PlayerZ));
        if (_world.GetChunk(eye.Chunk) is null) return false;
        foreach (var b in _scenario.Setup.Blocks)
            if (_world.GetChunk(b.Pos.Chunk) is null) return false;
        return MeshesSettled();
    }

    /// <summary>読み込み済みのどのチャンクも、メッシュの作り直しが残っていない。</summary>
    private bool MeshesSettled()
    {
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
        // 容器の中身は、容器のブロックを置いた後に入れる（容量は容器の定義から取る）
        foreach (var c in s.Containers ?? Array.Empty<SetupContainer>())
        {
            if (_world.ContainerCapacityAt(c.Pos) is not { } capacity) { Fail($"setup の容器の位置に容器のブロックがない: {c.Pos}"); return; }
            foreach (var (name, n) in c.Items)
                if (!_world.Containers.TryDeposit(c.Pos, name, n, capacity)) { Fail($"setup の容器に入らない: {c.Pos} {name}"); return; }
        }
        _player.GlobalPosition = new Vector3((float)s.PlayerX, (float)s.PlayerY, (float)s.PlayerZ);
        _player.SetLook(s.YawDegrees, s.PitchDegrees);
        _player.Flying = s.Flying;
        if (s.Reach is { } reach) _player.ReachDistance = (float)reach;
        if (_randomTicks is not null)
        {
            // 台本で指定した速さにする。読み込み中の全区画を毎 tick 回れるように上限も上げる
            _randomTicks.SamplesPerSection = s.RandomTickSpeed;
            _randomTicks.MaxSamplesPerTick = s.RandomTickSpeed * 5000;
        }
        _settleUntil = _frames + SettleFrames;
        _phase = Phase.Settle;
    }

    private void Run(double delta)
    {
        _idleElapsed += delta;
        if (_idleElapsed > RunningIdleTimeoutSeconds)
        {
            Fail($"指示が {RunningIdleTimeoutSeconds:0} 秒間進まなかった（finish が来ていない）");
            return;
        }

        if (_snap is not null)
        {
            StepSnap(delta);
            return;
        }

        if (_viewIndex is { } viewIndex)
        {
            // 視点の変更は、移した先のチャンクが読まれ、メッシュが落ち着いてから次の手へ進める
            if (ViewSettled()) { _viewIndex = null; _idleElapsed = 0; MarkDone(viewIndex); }
            return;
        }

        // 番号の小さい未処理の指示から 1 つずつ処理する
        var next = NextCommand();
        if (next is { } n)
        {
            _handled.Add(n);
            _idleElapsed = 0;
            if (n >= 0 && n < _scenario.Steps.Count && _scenario.Steps[n] is ViewStep view)
            {
                BeginView(n, view);
            }
            else if (n >= 0 && n < _scenario.Steps.Count && _scenario.Steps[n] is CloseStep)
            {
                // 閉じる要求は、窓の枠への WM_DELETE が Godot に届かない環境があるため（Xvfb）、Main の閉じる要求の処理を直接呼ぶ。
                // 保存の確認・警告・終了は Main の処理がそのまま行う（#189）。窓が閉じたかは tools/visual-check/run.sh が見る
                if (_closeTarget is null) { Fail("閉じる手順の相手（Main）が無い"); return; }
                _closeTarget.Notification((int)Node.NotificationWMCloseRequest);
                MarkDone(n);
            }
            else if (n >= 0 && n < _scenario.Steps.Count && _scenario.Steps[n] is SnapStep snap)
            {
                _snapIndex = n;
                _snap = snap;
                _snapElapsed = 0;
                _snapSaving = false;
                // 水の時刻を台本の値に固定する。water_time が無い撮影は前の値のまま（既定は負で TIME を使う）
                if (snap.WaterTime is { } waterTime) WaterMaterialFactory.SetTimeOverride((float)waterTime);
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

    /// <summary>視点の手を始める。位置は移してから、向きを設定する。</summary>
    private void BeginView(int index, ViewStep view)
    {
        if (view.Player is { } p)
        {
            _player.GlobalPosition = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
            _player.Flying = _scenario.Setup.Flying;
        }
        _player.SetLook(view.YawDegrees, view.PitchDegrees);
        _viewIndex = index;
        _viewFrames = 0;
    }

    /// <summary>視点の手が終わったか。移した先のチャンクが読まれ、設定の後の SettleFrames 分の描画が経ち、メッシュが落ち着いている。</summary>
    private bool ViewSettled()
    {
        _viewFrames++;
        if (_viewFrames < SettleFrames) return false;
        var g = _player.GlobalPosition;
        var eye = new WorldPos(Mathf.FloorToInt(g.X), Mathf.FloorToInt(g.Y), Mathf.FloorToInt(g.Z));
        if (_world.GetChunk(eye.Chunk) is null) return false;
        return MeshesSettled();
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
            if (ExpectationEvaluator.IsImageExpectation(e)) continue; // 画素の期待値は保存後に 1 回だけ評価する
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
        var index = _snapIndex;
        try
        {
            // 検査が通った時点の描画が終わるのを 1 フレーム待ってから画面を保存する。
            // 時刻を変えた撮影は、変更後の値で描画された後の 2 フレーム目まで待つ（材質の値が描画に反映されるのを実際のフレームで待つ）
            var frameWaits = snap.WaterTime is null ? 1 : 2;
            for (var i = 0; i < frameWaits; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            string? image = null;
            Image? img = null;
            var fileName = snap.Name + ".png";
            if (SnapPath(fileName) is not { } path)
            {
                RecordSnapError(outcomes, $"スナップの名前が出力先の外を指す: {snap.Name}");
            }
            else
            {
                img = GetViewport().GetTexture()?.GetImage();
                if (img is null)
                    RecordSnapError(outcomes, $"画面を取得できなかった: {fileName}");
                else if (img.SavePng(path) is var err && err != Error.Ok)
                    RecordSnapError(outcomes, $"画面を保存できなかった: {fileName}: {err}");
                else
                    image = fileName;
            }

            // 画素の期待値は、撮った画像に対して 1 回だけ評価する。画像が無ければ Screen() が null で失敗になる
            var imageProbe = new ScreenProbe(img, GetViewport().GetCamera3D(), _pastShots);
            foreach (var e in snap.Expect.Where(ExpectationEvaluator.IsImageExpectation))
            {
                var o = ExpectationEvaluator.EvaluateImage(imageProbe, e);
                outcomes.Add(o);
                if (!o.Passed) passed = false;
            }
            // 後の撮影が比べられるように、この撮影の画素を残す
            if (imageProbe.Screen() is { } shot) _pastShots[snap.Name] = shot;

            // 画面が保存できなかったスナップは合格にしない
            _snaps.Add(new SnapResult(index, snap.Name, image, passed && image is not null, outcomes));
        }
        catch (System.Exception e)
        {
            RecordSnapError(outcomes, $"スナップの保存中に例外: {snap.Name}: {e.Message}");
            _snaps.Add(new SnapResult(index, snap.Name, null, false, outcomes));
        }
        finally
        {
            _snap = null;
            _snapSaving = false;
            _idleElapsed = 0;
            MarkDone(index);
        }
    }

    /// <summary>スナップの失敗を、検査結果と result.json の Error の両方に残す。</summary>
    private void RecordSnapError(List<CheckOutcome> outcomes, string error)
    {
        GD.PushError(error);
        outcomes.Add(new CheckOutcome("image", false, "png saved", error));
        _errors.Add(error);
    }

    /// <summary>出力先の中に収まるときだけ、保存先の絶対パスを返す。区切り文字や ".." を含む名前は拒否する。</summary>
    private string? SnapPath(string fileName)
    {
        if (fileName.Contains("..") || fileName.IndexOfAny(new[] { '/', '\\' }) >= 0) return null;
        var full = Path.GetFullPath(Path.Combine(_outDirFull, fileName));
        var root = Path.EndsInDirectorySeparator(_outDirFull) ? _outDirFull : _outDirFull + Path.DirectorySeparatorChar;
        return full.StartsWith(root, System.StringComparison.Ordinal) ? full : null;
    }

    private void MarkDone(int index) => TryWrite(Path.Combine(_doneDir, index.ToString(CultureInfo.InvariantCulture)), "");

    private void Finish()
    {
        var errors = new List<string>(_errors);
        if (_generationError is not null) errors.Insert(0, _generationError);
        // 台本の SnapStep が 1 つでも実行されていなければ合格にしない
        var snapped = _snaps.Select(s => s.Index).ToHashSet();
        var missing = new List<int>();
        for (var i = 0; i < _scenario.Steps.Count; i++)
            if (_scenario.Steps[i] is SnapStep && !snapped.Contains(i)) missing.Add(i);
        if (missing.Count > 0)
            errors.Add($"未実行のステップがあります: {string.Join(", ", missing.Select(i => i.ToString(CultureInfo.InvariantCulture)))}");

        var result = new VisualCheckResult(_scenario.Name, _snaps, errors.Count > 0 ? string.Join("; ", errors) : null);
        TryWrite(Path.Combine(_outDirFull, "result.json"), result.ToJson());
        _phase = Phase.Finished;
        GetTree().Quit(result.Passed ? 0 : 1);
    }

    /// <summary>失敗を result.json に書いて、終了コード 1 で終わる。</summary>
    private void Fail(string error)
    {
        GD.PushError(error);
        var result = new VisualCheckResult(_scenario.Name, _snaps, error);
        TryWrite(Path.Combine(_outDirFull.Length > 0 ? _outDirFull : _args.OutDir, "result.json"), result.ToJson());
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

        public Vec3? PlayerPosition() => new Vec3(_player.GlobalPosition.X, _player.GlobalPosition.Y, _player.GlobalPosition.Z);

        public bool? Flying() => _player.Flying;
    }

    /// <summary>撮った画像とカメラを、画素の検査へ渡す。</summary>
    private sealed class ScreenProbe : IImageProbe
    {
        private readonly Image? _image;
        private readonly Camera3D? _camera;
        private readonly Dictionary<string, PixelBuffer> _pastShots;

        public ScreenProbe(Image? image, Camera3D? camera, Dictionary<string, PixelBuffer> pastShots)
        {
            _image = image;
            _camera = camera;
            _pastShots = pastShots;
        }

        /// <summary>同じ実行で先に保存した撮影の画素。無ければ null。</summary>
        public PixelBuffer? Previous(string snapName) => _pastShots.TryGetValue(snapName, out var b) ? b : null;

        public PixelBuffer? Screen()
        {
            if (_image is null) return null;
            var copy = (Image)_image.Duplicate();
            copy.Convert(Image.Format.Rgba8);
            return new PixelBuffer(copy.GetWidth(), copy.GetHeight(), copy.GetData());
        }

        public (int X, int Y)? ProjectToScreen(WorldPoint p)
        {
            if (_image is null || _camera is null) return null;
            var v = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
            if (_camera.IsPositionBehind(v)) return null;
            // 画面の拡大（stretch canvas_items）では投影の座標が論理解像度になるので、撮影した画像の画素に直す（#293）
            var view = _camera.GetViewport().GetVisibleRect().Size;
            var s = _camera.UnprojectPosition(v) * (new Vector2(_image.GetWidth(), _image.GetHeight()) / view);
            var x = Mathf.RoundToInt(s.X);
            var y = Mathf.RoundToInt(s.Y);
            if (x < 0 || y < 0 || x >= _image.GetWidth() || y >= _image.GetHeight()) return null;
            return (x, y);
        }
    }
}
