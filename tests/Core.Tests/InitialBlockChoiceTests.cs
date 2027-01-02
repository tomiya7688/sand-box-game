using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #180: 設置ブロックの初期値が未登録のとき、空気（id 0）を置かず、選んだ理由か置けない理由を必ず出す。
public class InitialBlockChoiceTests
{
    private const string Stone = "base:stone";

    [Fact]
    public void InitialFound_IsChosen_WithoutWarning()
    {
        var choice = InitialBlockChoice.Choose((ushort)20, Stone, new ushort[] { 10, 20 });
        Assert.Equal((ushort)20, choice.Id);
        Assert.Null(choice.Warning);
    }

    [Fact]
    public void InitialMissing_FallsBackToFirstPlaceable_WithWarning()
    {
        // 初期値が未登録でも、設置できる先頭があれば空気にせず先頭を選ぶ。ただし黙って選ばず警告を出す
        var choice = InitialBlockChoice.Choose(null, Stone, new ushort[] { 10, 11 });
        Assert.Equal((ushort)10, choice.Id);
        Assert.NotNull(choice.Warning);
        Assert.Contains(Stone, choice.Warning);
    }

    [Fact]
    public void InitialMissing_NoPlaceable_SelectsNothing_WithWarning()
    {
        // 再現（#180）: 初期値が未登録で、設置候補も無いとき、id 0（空気）を選ばない
        var choice = InitialBlockChoice.Choose(null, Stone, Array.Empty<ushort>());
        Assert.Null(choice.Id);
        Assert.NotNull(choice.Warning);
    }

    [Fact]
    public void InitialIsAir_IsNotChosen()
    {
        // 初期値が空気（id 0）に解決されたときも、空気は設置対象にしない
        var choice = InitialBlockChoice.Choose((ushort)0, "base:air", new ushort[] { 10 });
        Assert.Equal((ushort)10, choice.Id);
        Assert.NotNull(choice.Warning);
    }

    [Fact]
    public void InitialAirAndNoPlaceable_SelectsNothing()
    {
        var choice = InitialBlockChoice.Choose((ushort)0, "base:air", Array.Empty<ushort>());
        Assert.Null(choice.Id);
        Assert.NotNull(choice.Warning);
    }

    [Fact]
    public void FirstPlaceableIsAir_SelectsNothing()
    {
        var choice = InitialBlockChoice.Choose(null, null, new ushort[] { 0, 10 });
        Assert.Null(choice.Id);
    }

    [Fact]
    public void Unspecified_NoPlaceable_HasNoNamedWarningButSelectsNothing()
    {
        var choice = InitialBlockChoice.Choose(null, null, Array.Empty<ushort>());
        Assert.Null(choice.Id);
        Assert.NotNull(choice.Warning);
    }

    [Fact]
    public void Unspecified_WithPlaceable_SelectsFirst_WithoutWarning()
    {
        // 初期値の指定が無いのは正常な設定なので、警告は出さない
        var choice = InitialBlockChoice.Choose(null, null, new ushort[] { 10 });
        Assert.Equal((ushort)10, choice.Id);
        Assert.Null(choice.Warning);
    }

    [Fact]
    public void NoSelectionNotice_IsNonEmpty()
    {
        // 選んでいないときに置こうとした操作が、画面に理由を出すための文
        Assert.False(string.IsNullOrWhiteSpace(InitialBlockChoice.NoSelectionNotice));
    }
}
