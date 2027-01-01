using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace DouyinParse.Infrastructure.Signing;

/// <summary>SM3 hash (GB/T 32905-2016) used by the A-Bogus signature.</summary>
internal static class Sm3
{
    private const int BlockSize = 64;
    private static readonly uint[] InitialState =
    [
        0x7380166fu, 0x4914b2b9u, 0x172442d7u, 0xda8a0600u,
        0xa96f30bcu, 0x163138aau, 0xe38dee4du, 0xb0fb0e4eu
    ];

    public static byte[] Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));

    public static byte[] Hash(ReadOnlySpan<byte> data)
    {
        var paddedLength = (data.Length + 9 + BlockSize - 1) / BlockSize * BlockSize;
        var buffer = new byte[paddedLength];
        data.CopyTo(buffer);
        buffer[data.Length] = 0x80;
        BinaryPrimitives.WriteUInt64BigEndian(buffer.AsSpan(paddedLength - 8), (ulong)data.Length * 8);

        Span<uint> state = stackalloc uint[8];
        InitialState.CopyTo(state);
        Span<uint> w = stackalloc uint[68];
        Span<uint> w1 = stackalloc uint[64];
        for (var offset = 0; offset < paddedLength; offset += BlockSize)
            Compress(state, buffer.AsSpan(offset, BlockSize), w, w1);

        var result = new byte[32];
        for (var i = 0; i < 8; i++)
            BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(i * 4), state[i]);
        return result;
    }

    private static void Compress(Span<uint> state, ReadOnlySpan<byte> block, Span<uint> w, Span<uint> w1)
    {
        for (var i = 0; i < 16; i++)
            w[i] = BinaryPrimitives.ReadUInt32BigEndian(block[(i * 4)..]);
        for (var j = 16; j < 68; j++)
        {
            var x = w[j - 16] ^ w[j - 9] ^ BitOperations.RotateLeft(w[j - 3], 15);
            w[j] = P1(x) ^ BitOperations.RotateLeft(w[j - 13], 7) ^ w[j - 6];
        }
        for (var j = 0; j < 64; j++)
            w1[j] = w[j] ^ w[j + 4];

        uint a = state[0], b = state[1], c = state[2], d = state[3];
        uint e = state[4], f = state[5], g = state[6], h = state[7];
        for (var j = 0; j < 64; j++)
        {
            var t = j < 16 ? 0x79cc4519u : 0x7a879d8au;
            var ss1 = BitOperations.RotateLeft(
                BitOperations.RotateLeft(a, 12) + e + BitOperations.RotateLeft(t, j & 31), 7);
            var ss2 = ss1 ^ BitOperations.RotateLeft(a, 12);
            var tt1 = (j < 16 ? a ^ b ^ c : (a & b) | (a & c) | (b & c)) + d + ss2 + w1[j];
            var tt2 = (j < 16 ? e ^ f ^ g : (e & f) | (~e & g)) + h + ss1 + w[j];
            d = c;
            c = BitOperations.RotateLeft(b, 9);
            b = a;
            a = tt1;
            h = g;
            g = BitOperations.RotateLeft(f, 19);
            f = e;
            e = P0(tt2);
        }

        state[0] ^= a;
        state[1] ^= b;
        state[2] ^= c;
        state[3] ^= d;
        state[4] ^= e;
        state[5] ^= f;
        state[6] ^= g;
        state[7] ^= h;
    }

    private static uint P0(uint x) => x ^ BitOperations.RotateLeft(x, 9) ^ BitOperations.RotateLeft(x, 17);
    private static uint P1(uint x) => x ^ BitOperations.RotateLeft(x, 15) ^ BitOperations.RotateLeft(x, 23);
}
