using CodeBrix.SvgParse;
using Xunit;

namespace CodeBrix.SkiaSvg.Tests;

public class SvgSceneReferenceGuardTests
{
    [Fact]
    public void TryEnter_refuses_a_resource_that_is_already_entered()
    {
        //Arrange
        var pattern = new SvgPatternServer();

        //Act
        var first = SvgSceneReferenceGuard.TryEnter(pattern);
        var second = SvgSceneReferenceGuard.TryEnter(pattern);
        SvgSceneReferenceGuard.Exit(pattern);
        var afterExit = SvgSceneReferenceGuard.TryEnter(pattern);
        SvgSceneReferenceGuard.Exit(pattern);

        //Assert
        Assert.True(first);
        Assert.False(second);
        Assert.True(afterExit);
    }

    [Fact]
    public void TryEnter_refuses_nesting_beyond_the_depth_limit()
    {
        //Arrange
        var resources = new SvgElement[SvgSceneReferenceGuard.MaxNestingDepth + 1];
        for (var i = 0; i < resources.Length; i++)
        {
            resources[i] = new SvgMarker();
        }

        //Act
        var entered = 0;
        while (entered < resources.Length && SvgSceneReferenceGuard.TryEnter(resources[entered]))
        {
            entered++;
        }

        for (var i = entered - 1; i >= 0; i--)
        {
            SvgSceneReferenceGuard.Exit(resources[i]);
        }

        var afterUnwind = SvgSceneReferenceGuard.TryEnter(resources[^1]);
        SvgSceneReferenceGuard.Exit(resources[^1]);

        //Assert
        Assert.Equal(SvgSceneReferenceGuard.MaxNestingDepth, entered);
        Assert.True(afterUnwind);
    }

    [Fact]
    public void TryEnter_refuses_null()
        => Assert.False(SvgSceneReferenceGuard.TryEnter(null));
}
