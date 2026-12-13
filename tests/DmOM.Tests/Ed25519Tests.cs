using DmOM.Core.Crypto;
using Xunit;

namespace DmOM.Tests;

public sealed class Ed25519Tests
{
    // RFC 8032, section 7.1, test vector 1.
    [Fact]
    public void PublicKeyFromSeed_MatchesRfc8032Vector1()
    {
        byte[] seed = Convert.FromHexString("9d61b19deffd5a60ba844af492ec2cc44449c5697b326919703bac031cae7f60");
        byte[] expected = Convert.FromHexString("d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a");

        byte[] actual = Ed25519.PublicKeyFromSeed(seed);

        Assert.Equal(Convert.ToHexString(expected), Convert.ToHexString(actual));
    }

    [Fact]
    public void PublicKeyFromSeed_MatchesRfc8032Vector2()
    {
        byte[] seed = Convert.FromHexString("4ccd089b28ff96da9db6c346ec114e0f5b8a319f35aba624da8cf6ed4fb8a6fb");
        byte[] expected = Convert.FromHexString("3d4017c3e843895a92b70aa74d1b7ebc9c982ccf2ec4968cc0cd55f12af4660c");

        byte[] actual = Ed25519.PublicKeyFromSeed(seed);

        Assert.Equal(Convert.ToHexString(expected), Convert.ToHexString(actual));
    }

    [Fact]
    public void ScalarMultiplyBase_IsDeterministic()
    {
        byte[] scalar = Convert.FromHexString("1000000000000000000000000000000000000000000000000000000000000000");
        byte[] a = Ed25519.ScalarMultiplyBase(scalar);
        byte[] b = Ed25519.ScalarMultiplyBase(scalar);
        Assert.Equal(Convert.ToHexString(a), Convert.ToHexString(b));
        Assert.Equal(32, a.Length);
    }
}
