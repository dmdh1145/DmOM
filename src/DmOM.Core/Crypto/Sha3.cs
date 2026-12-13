using System.Buffers.Binary;

namespace DmOM.Core.Crypto;

/// <summary>
/// Managed SHA3-256 (FIPS 202). Windows 10 does not expose SHA3 through CNG, so
/// .NET's SHA3_256 throws PlatformNotSupportedException on this target; DmOM ships
/// its own Keccak-f[1600] sponge instead of silently degrading the checksum logic.
/// </summary>
public static class Sha3
{
    private const int Rate = 136; // 1088 bits for SHA3-256

    private static readonly ulong[] RoundConstants =
    {
        0x0000000000000001UL, 0x0000000000008082UL, 0x800000000000808aUL, 0x8000000080008000UL,
        0x000000000000808bUL, 0x0000000080000001UL, 0x8000000080008081UL, 0x8000000000008009UL,
        0x000000000000008aUL, 0x0000000000000088UL, 0x0000000080008009UL, 0x000000008000000aUL,
        0x000000008000808bUL, 0x800000000000008bUL, 0x8000000000008089UL, 0x8000000000008003UL,
        0x8000000000008002UL, 0x8000000000000080UL, 0x000000000000800aUL, 0x800000008000000aUL,
        0x8000000080008081UL, 0x8000000000008080UL, 0x0000000080000001UL, 0x8000000080008008UL
    };

    private static readonly int[] RotationOffsets =
    {
        1, 3, 6, 10, 15, 21, 28, 36, 45, 55, 2, 14,
        27, 41, 56, 8, 25, 43, 62, 18, 39, 61, 20, 44
    };

    private static readonly int[] PiTargets =
    {
        10, 7, 11, 17, 18, 3, 5, 16, 8, 21, 24, 4,
        15, 23, 19, 13, 12, 2, 20, 14, 22, 9, 6, 1
    };

    public static byte[] Hash256(ReadOnlySpan<byte> data)
    {
        var state = new ulong[25];
        int offset = 0;
        while (data.Length - offset >= Rate)
        {
            Absorb(state, data.Slice(offset, Rate));
            Permute(state);
            offset += Rate;
        }

        Span<byte> block = stackalloc byte[Rate];
        block.Clear();
        int remaining = data.Length - offset;
        data.Slice(offset, remaining).CopyTo(block);
        block[remaining] ^= 0x06;
        block[Rate - 1] ^= 0x80;
        Absorb(state, block);
        Permute(state);

        var output = new byte[32];
        for (int i = 0; i < 4; i++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(output.AsSpan(i * 8, 8), state[i]);
        }
        return output;
    }

    private static void Absorb(ulong[] state, ReadOnlySpan<byte> block)
    {
        for (int i = 0; i < Rate / 8; i++)
        {
            state[i] ^= BinaryPrimitives.ReadUInt64LittleEndian(block.Slice(i * 8, 8));
        }
    }

    private static ulong RotL(ulong value, int count) => count == 0 ? value : (value << count) | (value >> (64 - count));

    private static void Permute(ulong[] a)
    {
        Span<ulong> c = stackalloc ulong[5];
        Span<ulong> b = stackalloc ulong[25];

        for (int round = 0; round < 24; round++)
        {
            // theta
            for (int x = 0; x < 5; x++)
            {
                c[x] = a[x] ^ a[x + 5] ^ a[x + 10] ^ a[x + 15] ^ a[x + 20];
            }
            for (int x = 0; x < 5; x++)
            {
                ulong t = c[(x + 4) % 5] ^ RotL(c[(x + 1) % 5], 1);
                for (int y = 0; y < 25; y += 5)
                {
                    a[y + x] ^= t;
                }
            }

            // rho + pi
            ulong current = a[1];
            for (int t = 0; t < 24; t++)
            {
                int target = PiTargets[t];
                ulong temp = a[target];
                a[target] = RotL(current, RotationOffsets[t]);
                current = temp;
            }

            // chi
            for (int y = 0; y < 25; y += 5)
            {
                for (int x = 0; x < 5; x++)
                {
                    b[y + x] = a[y + x] ^ (~a[y + ((x + 1) % 5)] & a[y + ((x + 2) % 5)]);
                }
            }

            // iota
            b[0] ^= RoundConstants[round];

            for (int i = 0; i < 25; i++)
            {
                a[i] = b[i];
            }
        }
    }
}
