using DmOM.Core.Onion;
using Xunit;

namespace DmOM.Tests;

public sealed class OnionAddressTests
{
    // Public key of the DmDh production identity (public data only).
    private const string DhPublicKeyHex = "1b067b0615a1f03027fa934967662b86ccbfb0c9d61df206bd41bf8d7a4c1287";
    private const string DhAddress = "dmdhwbqvuhydaj72snewozrlq3gl7mgj2yo7ebv5ig7y26smckdqh6qd";

    [Fact]
    public void Compute_ReproducesKnownDmDhAddress()
    {
        byte[] publicKey = Convert.FromHexString(DhPublicKeyHex);
        Assert.Equal(DhAddress, OnionAddress.Compute(publicKey));
    }

    [Fact]
    public void IsValidV3_AcceptsKnownAddress()
    {
        Assert.True(OnionAddress.IsValidV3(DhAddress));
        Assert.True(OnionAddress.IsValidV3(DhAddress + ".onion"));
    }

    [Fact]
    public void IsValidV3_RejectsBadChecksum()
    {
        string broken = DhAddress[..^1] + (DhAddress[^1] == 'a' ? "b" : "a");
        Assert.False(OnionAddress.IsValidV3(broken));
    }

    [Fact]
    public void IsValidV3_RejectsWrongLengthAndAlphabet()
    {
        Assert.False(OnionAddress.IsValidV3(""));
        Assert.False(OnionAddress.IsValidV3("dmdh"));
        Assert.False(OnionAddress.IsValidV3(new string('a', 55)));
        Assert.False(OnionAddress.IsValidV3(new string('a', 57)));
        Assert.False(OnionAddress.IsValidV3(new string('1', 56)));
        Assert.False(OnionAddress.IsValidV3(null));
    }

    [Fact]
    public void HasPrefix_IsCaseInsensitive()
    {
        Assert.True(OnionAddress.HasPrefix(DhAddress, "dmdh"));
        Assert.True(OnionAddress.HasPrefix(DhAddress.ToUpperInvariant(), "dmdh"));
        Assert.False(OnionAddress.HasPrefix(DhAddress, "xxxx"));
    }

    [Fact]
    public void Normalize_StripsSuffixAndLowercases()
    {
        Assert.Equal(DhAddress, OnionAddress.Normalize(DhAddress + ".ONION"));
    }
}
