using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #307: 音量・マウス感度を保存する設定。
// 以下の値はすべて暫定（provisional）。既定値・有効範囲・JSON のキー名は未決定。決まったら直す。
public class GameSettingsStoreTests : IDisposable
{
    // PROVISIONAL: マウス感度の既定値（未決定）。
    private const double ProvisionalDefaultMouseSensitivity = 0.003;
    // PROVISIONAL: マウス感度の有効範囲（未決定）。範囲外の読み込みは既定値に戻す。
    private const double ProvisionalMinMouseSensitivity = 0.0005;
    private const double ProvisionalMaxMouseSensitivity = 0.02;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "gameset-" + Guid.NewGuid().ToString("N"));
    // PROVISIONAL: ファイル名とキー名 "mouseSensitivity" は未決定。
    private string P => Path.Combine(_dir, "settings.json");

    public GameSettingsStoreTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    [Fact]
    public void Save_Load_RoundTrip_ReturnsSameMouseSensitivity()
    {
        const double value = 0.01; // 有効範囲内の値（PROVISIONAL の範囲に収まる）
        Assert.InRange(value, ProvisionalMinMouseSensitivity, ProvisionalMaxMouseSensitivity);

        GameSettingsStore.Save(P, new GameSettings(MouseSensitivity: value));
        var loaded = GameSettingsStore.Load(P);

        Assert.Equal(value, loaded.MouseSensitivity);
    }

    [Fact]
    public void Load_OutOfRangeMouseSensitivity_FallsBackToDefault()
    {
        // 0.5 は PROVISIONAL の最大値 0.02 を超えるので範囲外。
        File.WriteAllText(P, "{\"mouseSensitivity\":0.5}");

        var loaded = GameSettingsStore.Load(P);

        Assert.Equal(ProvisionalDefaultMouseSensitivity, loaded.MouseSensitivity);
    }

    // Issue #364: Save は Load と同じ規則（範囲外・NaN は既定値）にそろえる。例外を呼び出し元へ出さない。
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0.5)]
    [InlineData(-1.0)]
    public void Save_InvalidMouseSensitivity_WritesDefaultInsteadOfThrowing(double invalid)
    {
        var ex = Record.Exception(() => GameSettingsStore.Save(P, new GameSettings(MouseSensitivity: invalid)));

        Assert.Null(ex);
        Assert.Equal(ProvisionalDefaultMouseSensitivity, GameSettingsStore.Load(P).MouseSensitivity);
    }

    [Fact]
    public void Save_ValidBoundaryMouseSensitivity_IsKept()
    {
        GameSettingsStore.Save(P, new GameSettings(MouseSensitivity: ProvisionalMinMouseSensitivity));

        Assert.Equal(ProvisionalMinMouseSensitivity, GameSettingsStore.Load(P).MouseSensitivity);
    }
}
