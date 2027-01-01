using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #55: R は構造物モード中は構造物を回す。通常モードでは何も回らないので、何もしないまま終わらせず、向きの決まり方を一言出す。
public class RotateKeyRuleTests
{
    [Fact]
    public void StructureMode_PlainR_RotatesTheStructure()
    {
        Assert.Equal(RotateKeyAction.Rotate, RotateKeyRule.Decide(structureActive: true, ctrl: false, meta: false, shift: false, alt: false));
    }

    [Fact]
    public void NormalMode_PlainR_ExplainsThatFacingComesFromTheLook()
    {
        Assert.Equal(RotateKeyAction.ExplainNormalMode, RotateKeyRule.Decide(structureActive: false, ctrl: false, meta: false, shift: false, alt: false));
    }

    [Theory]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, false, false, false, true)]
    public void AnyModifier_DoesNothing(bool structureActive, bool ctrl, bool meta, bool shift, bool alt)
    {
        Assert.Equal(RotateKeyAction.None, RotateKeyRule.Decide(structureActive, ctrl, meta, shift, alt));
    }

    [Fact]
    public void NormalModeNotice_NamesTheRuleAndTheKeyOwner()
    {
        Assert.Contains("視線", RotateKeyRule.NormalModeNotice);
        Assert.Contains("R", RotateKeyRule.NormalModeNotice);
    }
}
