using System.Numerics;
using System.Security.Cryptography;

namespace DmOM.Core.Crypto;

/// <summary>
/// Minimal Ed25519 public-key derivation (base point scalar multiplication).
/// DmOM never signs with these keys; it only checks that a stored secret scalar
/// and the stored public key belong to the same key pair.
/// Implemented with extended twisted Edwards coordinates; no third-party code.
/// </summary>
public static class Ed25519
{
    private static readonly BigInteger P = (BigInteger.One << 255) - 19;
    private static readonly BigInteger D;
    private static readonly BigInteger TwoD;
    private static readonly (BigInteger X, BigInteger Y, BigInteger Z, BigInteger T) BasePoint;

    static Ed25519()
    {
        BigInteger d = Mod(-121665) * ModInverse(121666);
        d = Mod(d);
        D = d;
        TwoD = Mod(2 * d);

        BigInteger bx = BigInteger.Parse("15112221349535400772501151409588531511454012693041857206046113283949847762202");
        BigInteger by = BigInteger.Parse("46316835694926478169428394003475163141307993866256225615783033603165251855960");
        BasePoint = (bx % P, by % P, BigInteger.One, Mod(bx * by));
    }

    private static BigInteger Mod(BigInteger value)
    {
        BigInteger r = value % P;
        return r.Sign < 0 ? r + P : r;
    }

    private static BigInteger ModInverse(BigInteger value) => BigInteger.ModPow(Mod(value), P - 2, P);

    private static (BigInteger X, BigInteger Y, BigInteger Z, BigInteger T) Add(
        (BigInteger X, BigInteger Y, BigInteger Z, BigInteger T) p1,
        (BigInteger X, BigInteger Y, BigInteger Z, BigInteger T) p2)
    {
        BigInteger a = Mod((p1.Y - p1.X) * (p2.Y - p2.X));
        BigInteger b = Mod((p1.Y + p1.X) * (p2.Y + p2.X));
        BigInteger c = Mod(p1.T * TwoD * p2.T);
        BigInteger d = Mod(p1.Z * 2 * p2.Z);
        BigInteger e = Mod(b - a);
        BigInteger f = Mod(d - c);
        BigInteger g = Mod(d + c);
        BigInteger h = Mod(b + a);
        return (Mod(e * f), Mod(g * h), Mod(f * g), Mod(e * h));
    }

    private static (BigInteger X, BigInteger Y, BigInteger Z, BigInteger T) Double(
        (BigInteger X, BigInteger Y, BigInteger Z, BigInteger T) p)
    {
        // a = -1 for ed25519: D = -A
        BigInteger a = Mod(p.X * p.X);
        BigInteger b = Mod(p.Y * p.Y);
        BigInteger c = Mod(2 * p.Z * p.Z);
        BigInteger d = Mod(-a);
        BigInteger e = Mod((p.X + p.Y) * (p.X + p.Y) - a - b);
        BigInteger g = Mod(d + b);
        BigInteger f = Mod(g - c);
        BigInteger h = Mod(d - b);
        return (Mod(e * f), Mod(g * h), Mod(f * g), Mod(e * h));
    }

    /// <summary>Encodes a point as 32 bytes: y little-endian with the sign of x in bit 255.</summary>
    private static byte[] Encode((BigInteger X, BigInteger Y, BigInteger Z, BigInteger T) p)
    {
        BigInteger zInv = ModInverse(p.Z);
        BigInteger x = Mod(p.X * zInv);
        BigInteger y = Mod(p.Y * zInv);

        var encoded = new byte[32];
        BigInteger yCopy = y;
        for (int i = 0; i < 32; i++)
        {
            encoded[i] = (byte)(yCopy & 0xff);
            yCopy >>= 8;
        }
        if (!x.IsEven)
        {
            encoded[31] |= 0x80;
        }
        return encoded;
    }

    /// <summary>A = a * B for a 32-byte little-endian scalar.</summary>
    public static byte[] ScalarMultiplyBase(ReadOnlySpan<byte> scalar32)
    {
        if (scalar32.Length != 32) throw new ArgumentException(DmOM.Core.Localization.L.T("scalar 必须为 32 字节"), nameof(scalar32));
        BigInteger scalar = new BigInteger(scalar32, isUnsigned: true, isBigEndian: false);

        var result = (BigInteger.Zero, BigInteger.One, BigInteger.One, BigInteger.Zero);
        var addend = BasePoint;
        for (int bit = 255; bit >= 0; bit--)
        {
            result = Double(result);
            if (((scalar >> bit) & BigInteger.One) == BigInteger.One)
            {
                result = Add(result, addend);
            }
        }
        return Encode(result);
    }

    /// <summary>Derives the public key from a 32-byte RFC 8032 seed (SHA-512 expand + clamp).</summary>
    public static byte[] PublicKeyFromSeed(ReadOnlySpan<byte> seed32)
    {
        if (seed32.Length != 32) throw new ArgumentException(DmOM.Core.Localization.L.T("seed 必须为 32 字节"), nameof(seed32));
        byte[] hash = SHA512.HashData(seed32);
        var scalar = new byte[32];
        Array.Copy(hash, scalar, 32);
        scalar[0] &= 248;
        scalar[31] &= 127;
        scalar[31] |= 64;
        return ScalarMultiplyBase(scalar);
    }
}
