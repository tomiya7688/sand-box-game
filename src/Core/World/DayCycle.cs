namespace SandBox.Core;

/// <summary>
/// 昼夜の時刻。1 日は DayLength ティック（0..23999）。時刻は世界の値であり、プレイヤーの状態ではない。
/// 今は保存しない（world.json への追加は別作業）。時刻の進行もまだ無い。
/// </summary>
public sealed class DayCycle
{
    public const int DayLength = 24000;

    public int TimeOfDay { get; private set; }

    /// <summary>夜か。入力は負の値や DayLength 以上でも、0..DayLength-1 に丸めてから判定する。</summary>
    public static bool IsNight(int timeOfDay)
    {
        int t = ((timeOfDay % DayLength) + DayLength) % DayLength;
        return t >= 12000 && t < DayLength;
    }
}
