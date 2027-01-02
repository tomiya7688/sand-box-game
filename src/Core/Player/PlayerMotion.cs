namespace SandBox.Core;

/// <summary>
/// プレイヤーの移動の規則（#283）。デスクトップ（Godot）とブラウザが同じ規則を使う（#532）。
/// Minecraft（Java 版）と同じく 1/20 秒の刻みで進め、描画の位置は刻みの間を補間する。
/// 歩行は重力・ジャンプ・段差の登り（0.6）・はしご。Space の 2 回押しで飛行を切り替え、飛行中に着地すると歩行に戻る。
/// 出し入れする位置は目（カメラ）の位置。呼ぶ側が位置を書き換えたら（瞬間移動）、そこから続ける。
/// </summary>
public sealed class PlayerMotion
{
    public const double Width = 0.6, Height = 1.8, EyeHeight = 1.62, StepHeight = 0.6;
    /// <summary>ブロックを操作できる距離（クリエイティブの値）。</summary>
    public const float Reach = 5f;
    /// <summary>ブロック/秒。</summary>
    public const float WalkSpeed = 4.317f, SprintSpeed = 5.612f, FlySpeed = 10.92f, FlySprintSpeed = 21.84f, FlyVerticalSpeed = 7.5f;
    /// <summary>ブロック/刻み。ジャンプの初速 0.42 で約 1.25 ブロック上がり、落下は毎刻み 0.08 加速して 0.98 倍（上限 3.92）。</summary>
    public const double JumpVelocity = 0.42, Gravity = 0.08, Drag = 0.98;
    /// <summary>はしごの上り・下りの上限・横移動の上限（ブロック/刻み）。</summary>
    public const double ClimbUp = 0.2, ClimbDown = 0.15, ClimbSide = 0.15;
    /// <summary>しゃがみ（Shift を押したまま歩く）の速さの倍率。Minecraft と同じ 0.3（#534）。しゃがみ中は走れず、地面では縁で止まる。</summary>
    public const double SneakFactor = 0.3;
    /// <summary>走り始められる空腹の下限（これより多いとき）。</summary>
    public const int SprintHungerThreshold = 6;
    public const double TickSeconds = 0.05, DoubleTapSeconds = 0.35;
    // 1 回の呼び出しで進める時間の上限（止まった後にまとめて進めない）
    private const double MaxCatchUp = 0.5;
    private const double Epsilon = Aabb.Epsilon;

    private double _x, _y, _z, _prevX, _prevY, _prevZ, _vy;
    private double _pending, _time;
    private double _lastJumpPress = double.NegativeInfinity, _lastForwardPress = double.NegativeInfinity;
    private bool _jumpPressed, _tapSprint;
    private Vec3? _output;
    private bool _flying;
    // 落下ダメージ（#479）。_fallTop は空中にいた間の最高の足元の高さ、_falling は直前の刻みで空中にいたか
    private double _fallTop;
    private bool _falling;
    private int _pendingFallDamage;

    public bool Flying
    {
        get => _flying;
        set { _flying = value; _vy = 0; _jumpPressed = false; RestartFallHeight(); }
    }

    public bool OnGround { get; private set; }

    /// <summary>直前の刻みで走っていたか（Ctrl で走っている間。Ctrl+数字の持ち替えに使う。#534）。</summary>
    public bool Sprinting { get; private set; }

    /// <summary>前回の呼び出し以降の着地で受けた落下ダメージを返し、0 に戻す（#479。規則は <see cref="FallDamage"/>）。</summary>
    public int TakeFallDamage()
    {
        var damage = _pendingFallDamage;
        _pendingFallDamage = 0;
        return damage;
    }

    /// <summary>目の位置が eye のときの体の箱。</summary>
    public static Aabb Body(Vec3 eye) => BodyAt(eye.X, eye.Y - EyeHeight, eye.Z);

    private static Aabb BodyAt(double x, double y, double z) =>
        new(x - Width / 2, y, z - Width / 2, x + Width / 2, y + Height, z + Width / 2);

    /// <summary>移動キーが押された瞬間（キーの繰り返しは呼ばない）。ジャンプと 2 回押しの判定に使う。</summary>
    public void Press(MoveKey key)
    {
        if (key == MoveKey.Up)
        {
            if (_time - _lastJumpPress <= DoubleTapSeconds)
            {
                Flying = !Flying;
                _lastJumpPress = double.NegativeInfinity;
                return;
            }
            _lastJumpPress = _time;
            _jumpPressed = true;
        }
        else if (key == MoveKey.Forward)
        {
            if (_time - _lastForwardPress <= DoubleTapSeconds) _tapSprint = true;
            _lastForwardPress = _time;
        }
    }

    /// <summary>
    /// delta 秒進めた目の位置を返す。yaw はラジアンで 0 が -Z、正が左回り。足元のチャンクが未読み込みの間は動かない。
    /// </summary>
    public Vec3 Update(BlockCollision blocks, Vec3 eye, double delta, float yaw, MovementKeys keys, bool canSprint = true)
    {
        if (!float.IsFinite(eye.X) || !float.IsFinite(eye.Y) || !float.IsFinite(eye.Z)) return eye;
        if (_output is not { } last || MathF.Abs(last.X - eye.X) > 1e-3f || MathF.Abs(last.Y - eye.Y) > 1e-3f || MathF.Abs(last.Z - eye.Z) > 1e-3f)
        {
            // 最初の呼び出しか、呼ぶ側が位置を書き換えた
            _x = _prevX = eye.X;
            _y = _prevY = eye.Y - EyeHeight;
            _z = _prevZ = eye.Z;
            _vy = 0;
            OnGround = false;
            RestartFallHeight();
        }
        if (double.IsFinite(delta) && delta > 0)
        {
            _time += delta;
            _pending = Math.Min(_pending + delta, MaxCatchUp);
        }
        if (!blocks.IsLoaded(Cell(_x, _y, _z)))
        {
            _pending = 0;
            _vy = 0;
            RestartFallHeight();
            return Remember(eye);
        }
        if (!keys.IsHeld(MoveKey.Forward)) _tapSprint = false;
        while (_pending >= TickSeconds - 1e-9)
        {
            _pending -= TickSeconds;
            _prevX = _x; _prevY = _y; _prevZ = _z;
            Tick(blocks, yaw, keys, canSprint);
        }
        double a = Math.Clamp(_pending / TickSeconds, 0, 1);
        return Remember(new Vec3((float)(_prevX + (_x - _prevX) * a), (float)(_prevY + (_y - _prevY) * a + EyeHeight), (float)(_prevZ + (_z - _prevZ) * a)));
    }

    private Vec3 Remember(Vec3 eye)
    {
        _output = eye;
        return eye;
    }

    private static WorldPos Cell(double x, double y, double z) =>
        new((int)Math.Floor(x), (int)Math.Floor(y + Epsilon), (int)Math.Floor(z));

    // 足の下のマス（接地しているとき、立っている床のマス）
    private static WorldPos Support(double x, double y, double z) =>
        new((int)Math.Floor(x), (int)Math.Floor(y - Epsilon), (int)Math.Floor(z));

    private void Tick(BlockCollision blocks, float yaw, MovementKeys keys, bool canSprint)
    {
        var move = keys.Intent();
        // Shift は飛行中は下降、歩行中はしゃがみ（#534）
        bool sneak = !Flying && keys.IsHeld(MoveKey.Down);
        bool sprint = canSprint && !sneak && move.Walk > 0 && (_tapSprint || keys.IsHeld(MoveKey.Sprint));
        Sprinting = sprint;
        double speed = (Flying ? (sprint ? FlySprintSpeed : FlySpeed) : (sprint ? SprintSpeed : WalkSpeed)) * TickSeconds * (sneak ? SneakFactor : 1);
        double sin = Math.Sin(yaw), cos = Math.Cos(yaw);
        // 前は (-sin, -cos)、右は (cos, -sin)。斜めでも速くならないように長さ 1 にする
        double dx = -sin * move.Walk + cos * move.Strafe, dz = -cos * move.Walk - sin * move.Strafe;
        double length = Math.Sqrt(dx * dx + dz * dz);
        if (length > 0) { dx = dx / length * speed; dz = dz / length * speed; }
        if (sneak && OnGround && !Flying) (dx, dz) = BackOffFromEdge(blocks, dx, dz);

        bool jump = _jumpPressed || keys.IsHeld(MoveKey.Up);
        _jumpPressed = false;
        double dy;
        if (Flying) dy = move.Vertical * FlyVerticalSpeed * TickSeconds;
        else
        {
            if (blocks.IsClimbable(Cell(_x, _y, _z)))
            {
                dx = Math.Clamp(dx, -ClimbSide, ClimbSide);
                dz = Math.Clamp(dz, -ClimbSide, ClimbSide);
                _vy = Math.Max(_vy, keys.IsHeld(MoveKey.Down) ? 0 : -ClimbDown);
            }
            if (OnGround && jump) _vy = JumpVelocity;
            dy = _vy;
        }

        var (hitSide, hitVertical) = Move(blocks, dx, dy, dz);
        if (hitSide) _tapSprint = false;

        if (Flying)
        {
            if (OnGround) Flying = false;
            return;
        }
        TrackFall(blocks);
        if (hitVertical) _vy = 0;
        if ((hitSide || jump) && blocks.IsClimbable(Cell(_x, _y, _z))) _vy = ClimbUp;
        _vy = (_vy - Gravity) * Drag;
    }

    /// <summary>落下の高さを今の足元から数え直す（飛行の切り替え・梯子・読み込み・瞬間移動のとき）。</summary>
    private void RestartFallHeight()
    {
        _fallTop = _y;
        _falling = false;
    }

    /// <summary>
    /// 着地を見て落下ダメージを積む。空中にいた間は最高の高さを覚え、接地したら、その高さから今の高さまでの距離を
    /// <see cref="FallDamage"/> に渡す。梯子に触れたときと接地したときは数え直す（飛行中は呼ばれない）。
    /// </summary>
    private void TrackFall(BlockCollision blocks)
    {
        bool climbing = blocks.IsClimbable(Cell(_x, _y, _z));
        if (OnGround && _falling && !climbing)
        {
            // 液体の中に着地したら 0（液体という性質で判定）。それ以外は、足の下のブロックの係数を掛ける（#467）
            double multiplier = blocks.IsLiquid(Cell(_x, _y, _z)) ? 0.0 : blocks.FallMultiplier(Support(_x, _y, _z));
            long total = (long)_pendingFallDamage + FallDamage.ForHeight(_fallTop - _y, multiplier);
            _pendingFallDamage = (int)Math.Min(total, int.MaxValue);
        }
        if (OnGround || climbing)
        {
            RestartFallHeight();
            return;
        }
        _fallTop = Math.Max(_fallTop, _y);
        _falling = true;
    }

    /// <summary>
    /// しゃがみの縁止め。動いた先で足元に床が無くなるなら、その向きの動きを止める（Minecraft の safe walk）。
    /// 斜めで床が無いときは、床のある一方の軸だけ動かす。
    /// </summary>
    private (double Dx, double Dz) BackOffFromEdge(BlockCollision blocks, double dx, double dz)
    {
        if (Supported(blocks, _x + dx, _z + dz)) return (dx, dz);
        if (Supported(blocks, _x + dx, _z)) return (dx, 0);
        if (Supported(blocks, _x, _z + dz)) return (0, dz);
        return (0, 0);
    }

    /// <summary>体を (x, z) に置いたとき、足の下に上面がちょうど足元の高さの床があるか。</summary>
    private bool Supported(BlockCollision blocks, double x, double z)
    {
        var body = BodyAt(x, _y, z);
        foreach (var box in Collect(blocks, body, 0, -StepHeight, 0))
        {
            if (Math.Abs(box.MaxY - _y) > 1e-3) continue;
            if (Overlap(body.MinX, body.MaxX, box.MinX, box.MaxX) && Overlap(body.MinZ, body.MaxZ, box.MinZ, box.MaxZ)) return true;
        }
        return false;
    }

    /// <summary>
    /// 体を (dx, dy, dz) だけ動かす。通り道の箱を全部集めて軸ごとに止めるので、動きが大きくても壁を抜けない。
    /// すでに体と重なっている箱は無視する（中に入った場合に出られる）。
    /// </summary>
    private (bool Side, bool Vertical) Move(BlockCollision blocks, double dx, double dy, double dz)
    {
        var body = BodyAt(_x, _y, _z);
        var boxes = Collect(blocks, body, dx, dy, dz);
        var (mx, my, mz, moved) = Sweep(boxes, body, dx, dy, dz);
        bool grounded = dy < 0 && my != dy;
        bool side = mx != dx || mz != dz;
        if (side && (OnGround || grounded))
        {
            // 段差の登り: 持ち上げて横に動かし、下ろす。遠くへ進めた方を取る
            double up = StepHeight;
            foreach (var box in boxes) up = ClipY(box, body, up);
            var raised = body.Offset(0, up, 0);
            var (sx, _, sz, atSide) = Sweep(boxes, raised, dx, 0, dz);
            double down = -up + Math.Min(my, 0);
            foreach (var box in boxes) down = ClipY(box, atSide, down);
            if (sx * sx + sz * sz > mx * mx + mz * mz + 1e-9)
            {
                mx = sx; mz = sz;
                my = up + down;
                moved = atSide.Offset(0, down, 0);
                grounded = true;
                side = mx != dx || mz != dz;
            }
        }
        _x = (moved.MinX + moved.MaxX) / 2;
        _y = moved.MinY;
        _z = (moved.MinZ + moved.MaxZ) / 2;
        OnGround = grounded;
        return (side, grounded || my != dy);
    }

    private static List<Aabb> Collect(BlockCollision blocks, Aabb body, double dx, double dy, double dz)
    {
        // 周りのマス 1 つ分まで調べる（柵やドアの箱はマスの外へ出る）
        var boxes = new List<Aabb>();
        int x0 = (int)Math.Floor(body.MinX + Math.Min(dx, 0)) - 1, x1 = (int)Math.Floor(body.MaxX + Math.Max(dx, 0)) + 1;
        int y0 = (int)Math.Floor(body.MinY + Math.Min(dy, 0) - StepHeight) - 1, y1 = (int)Math.Floor(body.MaxY + Math.Max(dy, 0) + StepHeight) + 1;
        int z0 = (int)Math.Floor(body.MinZ + Math.Min(dz, 0)) - 1, z1 = (int)Math.Floor(body.MaxZ + Math.Max(dz, 0)) + 1;
        // 高さ 0 より下と上限より上は 1 段分だけ見れば足りる
        y0 = Math.Clamp(y0, -1, Chunk.Height); y1 = Math.Clamp(y1, -1, Chunk.Height);
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            blocks.Add(new WorldPos(x, y, z), boxes);
        return boxes;
    }

    // Y、次に X、Z の順に止める
    private static (double X, double Y, double Z, Aabb Body) Sweep(List<Aabb> boxes, Aabb body, double dx, double dy, double dz)
    {
        foreach (var box in boxes) dy = ClipY(box, body, dy);
        body = body.Offset(0, dy, 0);
        foreach (var box in boxes) dx = ClipX(box, body, dx);
        body = body.Offset(dx, 0, 0);
        foreach (var box in boxes) dz = ClipZ(box, body, dz);
        return (dx, dy, dz, body.Offset(0, 0, dz));
    }

    private static bool Overlap(double aMin, double aMax, double bMin, double bMax) => aMax > bMin + Epsilon && aMin < bMax - Epsilon;

    private static double Clip(double bodyMin, double bodyMax, double boxMin, double boxMax, double d)
    {
        if (d > 0 && bodyMax <= boxMin + Epsilon) return Math.Min(d, boxMin - bodyMax);
        if (d < 0 && bodyMin >= boxMax - Epsilon) return Math.Max(d, boxMax - bodyMin);
        return d;
    }

    private static double ClipX(in Aabb box, in Aabb body, double d) =>
        Overlap(body.MinY, body.MaxY, box.MinY, box.MaxY) && Overlap(body.MinZ, body.MaxZ, box.MinZ, box.MaxZ)
            ? Clip(body.MinX, body.MaxX, box.MinX, box.MaxX, d) : d;

    private static double ClipY(in Aabb box, in Aabb body, double d) =>
        Overlap(body.MinX, body.MaxX, box.MinX, box.MaxX) && Overlap(body.MinZ, body.MaxZ, box.MinZ, box.MaxZ)
            ? Clip(body.MinY, body.MaxY, box.MinY, box.MaxY, d) : d;

    private static double ClipZ(in Aabb box, in Aabb body, double d) =>
        Overlap(body.MinX, body.MaxX, box.MinX, box.MaxX) && Overlap(body.MinY, body.MaxY, box.MinY, box.MaxY)
            ? Clip(body.MinZ, body.MaxZ, box.MinZ, box.MaxZ, d) : d;
}
