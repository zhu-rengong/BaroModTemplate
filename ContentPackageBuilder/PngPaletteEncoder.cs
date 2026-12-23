using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace ContentPackageBuilder;

internal static class PngPaletteEncoder
{
    private const byte PaletteBitDepth = 8;
    private const byte PaletteColorType = 3;

    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = CreateCrcTable();

    internal static byte[] Encode(int width, int height, byte[] indices, byte[] paletteRgb, byte[] paletteAlpha)
    {
        using var output = new MemoryStream();
        output.Write(Signature);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = PaletteBitDepth;
        header[9] = PaletteColorType;

        WriteChunk(output, "IHDR", header);
        WriteChunk(output, "PLTE", paletteRgb);
        WriteTransparency(output, paletteAlpha);
        WriteChunk(output, "IDAT", Compress(width, height, indices));
        WriteChunk(output, "IEND", []);

        return output.ToArray();
    }

    private static byte[] Compress(int width, int height, byte[] indices)
    {
        using var compressed = new MemoryStream();

        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            for (var row = 0; row < height; row++)
            {
                zlib.WriteByte(0);
                zlib.Write(indices.AsSpan(row * width, width));
            }
        }

        return compressed.ToArray();
    }

    private static void WriteTransparency(Stream output, byte[] paletteAlpha)
    {
        var length = paletteAlpha.Length;

        while (length > 0 && paletteAlpha[length - 1] is byte.MaxValue)
        {
            length--;
        }

        if (length is 0)
        {
            return;
        }

        WriteChunk(output, "tRNS", paletteAlpha.AsSpan(0, length));
    }

    private static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(buffer, data.Length);
        output.Write(buffer);

        Span<byte> chunkType = stackalloc byte[4];
        Encoding.ASCII.GetBytes(type, chunkType);
        output.Write(chunkType);
        output.Write(data);

        var crc = uint.MaxValue;

        foreach (var value in chunkType)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        foreach (var value in data)
        {
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        BinaryPrimitives.WriteUInt32BigEndian(buffer, ~crc);
        output.Write(buffer);
    }

    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];

        for (var i = 0; i < table.Length; i++)
        {
            var value = (uint)i;

            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) is not 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }

            table[i] = value;
        }

        return table;
    }
}
