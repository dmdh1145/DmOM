using DmOM.Core.Vanity;
using Xunit;

namespace DmOM.Tests;

public sealed class VanityMathTests
{
    [Theory]
    [InlineData("dmdh", true)]
    [InlineData("dmdhq", true)]
    [InlineData("2f7d", true)]
    [InlineData("dmdh0", false)]
    [InlineData("dmdh1", false)]
    [InlineData("dmdh8", false)]
    [InlineData("dmdh9", false)]
    [InlineData("DMDH", false)]
    [InlineData("dmdh-", false)]
    [InlineData("", false)]
    public void IsValidPrefix_EnforcesLowercaseBase32(string prefix, bool expected)
    {
        Assert.Equal(expected, VanityMath.IsValidPrefix(prefix));
    }

    [Fact]
    public void ExpectedKeys_GrowsByThirtyTwoPerCharacter()
    {
        Assert.Equal(1_048_576d, VanityMath.ExpectedKeys(4), 0);
        Assert.Equal(33_554_432d, VanityMath.ExpectedKeys(5), 0);
    }

    [Fact]
    public void Probability_IsMonotonicAndBounded()
    {
        double low = VanityMath.Probability(100_000, 4);
        double mid = VanityMath.Probability(1_048_576, 4);
        double high = VanityMath.Probability(10_485_760, 4);

        Assert.True(low > 0.05 && low < 0.15);
        Assert.True(mid > 0.60 && mid < 0.66);
        Assert.True(high > 0.999);
        Assert.True(low < mid && mid < high);
    }
}
