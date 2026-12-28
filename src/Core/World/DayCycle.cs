namespace SandBox.Core;

/// <summary>
/// 昼夜の時刻。1 日は DayLength ティック（0..23999）。時刻は世界の値であり、プレイヤーの状態ではない。
/// 時刻は world.json の WorldTime に保存する。進行は <see cref="Advance"/>（ゲームの 1 tick ごとに 1 進める）。
/// </summary>
public sealed class DayCycle
{
    public const int DayLength = 24000;

    public DayCycle(int timeOfDay = 0)
    {
        TimeOfDay = ((timeOfDay % DayLength) + DayLength) % DayLength;
    }

    public int TimeOfDay { get; private set; }

    /// <summary>時刻を ticks 進める。DayLength で折り返す。負の値は IsNight と同じく 0..DayLength-1 に丸めてから進める。</summary>
    public void Advance(int ticks)
    {
        TimeOfDay = (int)((((long)TimeOfDay + ticks) % DayLength + DayLength) % DayLength);
    }

    /// <summary>時刻を timeOfDay にする（set_time 作用）。0..DayLength-1 に丸める。</summary>
    public void SetTime(int timeOfDay)
    {
        TimeOfDay = ((timeOfDay % DayLength) + DayLength) % DayLength;
    }

    /// <summary>夜か。入力は負の値や DayLength 以上でも、0..DayLength-1 に丸めてから判定する。</summary>
    public static bool IsNight(int timeOfDay)
    {
        int t = ((timeOfDay % DayLength) + DayLength) % DayLength;
        return t >= 12000 && t < DayLength;
    }
}
