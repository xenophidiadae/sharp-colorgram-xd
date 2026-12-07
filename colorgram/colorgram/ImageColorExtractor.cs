using System.Buffers;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Colorgram;

/// <summary>Decodes PNG or JPEG images and extracts their dominant colors.</summary>
public static class ImageColorExtractor
{
    private const int MaximumEncodedBytes = 256 * 1024 * 1024;
    private const int MaximumPixels = 25_000_000;
    internal delegate TResult PixelProcessor<TResult>(ReadOnlySpan<Rgb24> pixels);

    /// <summary>Extracts a palette from an image file. Supported formats are PNG and JPEG.</summary>
    public static ExtractedColor[] Extract(string path, ColorExtractionOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = File.OpenRead(path);
        return Extract(stream, options);
    }

    /// <summary>
    /// Extracts a palette from a PNG or JPEG stream. The stream remains open.
    /// Transparent PNG pixels are composited over white.
    /// </summary>
    public static ExtractedColor[] Extract(Stream stream, ColorExtractionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead) throw new ArgumentException("Stream must be readable.", nameof(stream));

        using var input = new MemoryStream();
        byte[] copyBuffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int read;
            while ((read = stream.Read(copyBuffer, 0, copyBuffer.Length)) != 0)
            {
                if (input.Length + read > MaximumEncodedBytes)
                    throw new InvalidDataException("Encoded image exceeds the 256 MiB safety limit.");
                input.Write(copyBuffer, 0, read);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(copyBuffer); }
        return Extract(input.GetBuffer().AsSpan(0, checked((int)input.Length)), options);
    }

    /// <summary>Extracts palettes adapted for light and dark themes from a PNG or JPEG file.</summary>
    public static ThemePalettes ExtractForThemes(string path, ColorExtractionOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = File.OpenRead(path);
        return ExtractForThemes(stream, options);
    }

    /// <summary>Extracts palettes adapted for light and dark themes from a PNG or JPEG stream. The stream remains open.</summary>
    public static ThemePalettes ExtractForThemes(Stream stream, ColorExtractionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead) throw new ArgumentException("Stream must be readable.", nameof(stream));

        using var input = new MemoryStream();
        byte[] copyBuffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int read;
            while ((read = stream.Read(copyBuffer, 0, copyBuffer.Length)) != 0)
            {
                if (input.Length + read > MaximumEncodedBytes)
                    throw new InvalidDataException("Encoded image exceeds the 256 MiB safety limit.");
                input.Write(copyBuffer, 0, read);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(copyBuffer); }
        return ExtractForThemes(input.GetBuffer().AsSpan(0, checked((int)input.Length)), options);
    }

    /// <summary>Extracts a palette from encoded PNG or JPEG data.</summary>
    public static ExtractedColor[] Extract(ReadOnlySpan<byte> data, ColorExtractionOptions? options = null)
    {
        ColorExtractionOptions effectiveOptions = options ?? ColorExtractionOptions.Default;
        if (PngDecoder.IsPng(data))
            return PngDecoder.Decode(data, pixels => ColorExtractor.Extract(pixels, effectiveOptions));

        if (JpegDecoder.IsJpeg(data))
            return JpegDecoder.Decode(data, pixels => ColorExtractor.Extract(pixels, effectiveOptions));

        throw new InvalidDataException("Unsupported image format. Only PNG and JPEG are supported.");
    }

    /// <summary>Extracts palettes adapted for light and dark themes from encoded PNG or JPEG data.</summary>
    public static ThemePalettes ExtractForThemes(ReadOnlySpan<byte> data, ColorExtractionOptions? options = null)
    {
        ColorExtractionOptions effectiveOptions = options ?? ColorExtractionOptions.Default;
        if (PngDecoder.IsPng(data))
            return PngDecoder.Decode(data, pixels => ColorExtractor.ExtractForThemes(pixels, effectiveOptions));

        if (JpegDecoder.IsJpeg(data))
            return JpegDecoder.Decode(data, pixels => ColorExtractor.ExtractForThemes(pixels, effectiveOptions));

        throw new InvalidDataException("Unsupported image format. Only PNG and JPEG are supported.");
    }

    private static class JpegDecoder
    {
        internal static bool IsJpeg(ReadOnlySpan<byte> data)
            => data.Length >= 3 && data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff;

        internal static unsafe TResult Decode<TResult>(ReadOnlySpan<byte> data, PixelProcessor<TResult> processPixels)
        {
            IntPtr handle = IntPtr.Zero;
            fixed (byte* sourcePointer = data)
            {
                try
                {
                    handle = Native.tj3Init(1); // TJINIT_DECOMPRESS
                    if (handle == IntPtr.Zero) throw new InvalidDataException("libjpeg-turbo could not initialize.");
                    IntPtr source = (IntPtr)sourcePointer;
                    if (Native.tj3DecompressHeader(handle, source, (nuint)data.Length) != 0)
                        throw JpegError(handle);
                    int width = Native.tj3Get(handle, 5);
                    int height = Native.tj3Get(handle, 6);
                    int pixelCount = CheckedImageLength(width, height) / 3;
                    Rgb24[] pixels = ArrayPool<Rgb24>.Shared.Rent(pixelCount);
                    try
                    {
                        fixed (Rgb24* destination = pixels)
                            if (Native.tj3Decompress8(handle, source, (nuint)data.Length,
                                    (IntPtr)destination, width * 3, 0) != 0)
                                throw JpegError(handle);
                        return processPixels(pixels.AsSpan(0, pixelCount));
                    }
                    finally { ArrayPool<Rgb24>.Shared.Return(pixels); }
                }
                finally { if (handle != IntPtr.Zero) Native.tj3Destroy(handle); }
            }
        }

        private static InvalidDataException JpegError(IntPtr handle)
            => new($"JPEG decoding failed: {Marshal.PtrToStringUTF8(Native.tj3GetErrorStr(handle)) ?? "unknown error"}.");

        private static class Native
        {
            [DllImport("turbojpeg", CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr tj3Init(int initType);
            [DllImport("turbojpeg", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int tj3DecompressHeader(IntPtr handle, IntPtr jpegBuf, nuint jpegSize);
            [DllImport("turbojpeg", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int tj3Get(IntPtr handle, int param);
            [DllImport("turbojpeg", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int tj3Decompress8(IntPtr handle, IntPtr jpegBuf, nuint jpegSize,
                IntPtr dstBuf, int pitch, int pixelFormat);
            [DllImport("turbojpeg", CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr tj3GetErrorStr(IntPtr handle);
            [DllImport("turbojpeg", CallingConvention = CallingConvention.Cdecl)]
            internal static extern int tj3Destroy(IntPtr handle);
        }
    }

    private static int CheckedImageLength(int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > MaximumPixels)
            throw new InvalidDataException("Image dimensions are invalid or exceed the 25-megapixel safety limit.");
        return checked(width * height * 3);
    }

    private static class PngDecoder
    {
        private static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];
        internal static bool IsPng(ReadOnlySpan<byte> data) => data.StartsWith(Signature);

        internal static TResult Decode<TResult>(ReadOnlySpan<byte> data, PixelProcessor<TResult> processPixels)
        {
            int width = 0, height = 0, bitDepth = 0, colorType = 0, interlace = 0;
            byte[]? palette = null, transparency = null;
            using var compressed = new MemoryStream();
            int offset = 8;
            bool ended = false;
            while (offset <= data.Length - 12)
            {
                uint chunkLength = ReadBigEndian(data, offset);
                if (chunkLength > int.MaxValue || chunkLength > data.Length - offset - 12)
                    throw new InvalidDataException("PNG chunk exceeds input bounds.");
                int length = (int)chunkLength;
                ReadOnlySpan<byte> type = data.Slice(offset + 4, 4);
                ReadOnlySpan<byte> payload = data.Slice(offset + 8, length);
                if (type.SequenceEqual("IHDR"u8))
                {
                    if (length != 13) throw new InvalidDataException("Invalid PNG header.");
                    width = checked((int)ReadBigEndian(payload, 0));
                    height = checked((int)ReadBigEndian(payload, 4));
                    bitDepth = payload[8]; colorType = payload[9];
                    if (payload[10] != 0 || payload[11] != 0) throw new InvalidDataException("Unsupported PNG compression or filter method.");
                    interlace = payload[12];
                }
                else if (type.SequenceEqual("PLTE"u8)) palette = payload.ToArray();
                else if (type.SequenceEqual("tRNS"u8)) transparency = payload.ToArray();
                else if (type.SequenceEqual("IDAT"u8)) compressed.Write(payload);
                else if (type.SequenceEqual("IEND"u8)) { ended = true; break; }
                else if (type.SequenceEqual("acTL"u8))
                    throw new InvalidDataException("Animated PNG (APNG) is not supported.");
                else if ((type[0] & 0x20) == 0)
                    throw new InvalidDataException($"Unsupported critical PNG chunk '{System.Text.Encoding.ASCII.GetString(type)}'.");
                offset = checked(offset + length + 12);
            }

            if (!ended || width <= 0 || height <= 0 || (long)width * height > MaximumPixels)
                throw new InvalidDataException("Invalid PNG or dimensions exceed the 25-megapixel safety limit.");
            if (bitDepth != 8 || interlace != 0 || colorType is not (0 or 2 or 3 or 4 or 6))
                throw new InvalidDataException("PNG supports non-interlaced 8-bit grayscale, RGB, indexed, grayscale-alpha, and RGBA images.");
            if (colorType == 3 && (palette is null || palette.Length % 3 != 0))
                throw new InvalidDataException("Indexed PNG is missing a valid palette.");
            if (colorType == 0 && transparency is { Length: not 2 })
                throw new InvalidDataException("Grayscale PNG transparency chunk must contain two bytes.");
            if (colorType == 2 && transparency is { Length: not 6 })
                throw new InvalidDataException("RGB PNG transparency chunk must contain six bytes.");
            if (colorType == 3 && transparency is not null && transparency.Length > palette!.Length / 3)
                throw new InvalidDataException("Indexed PNG transparency chunk exceeds the palette size.");

            int channels = colorType switch { 0 or 3 => 1, 2 => 3, 4 => 2, _ => 4 };
            int rowBytes = checked(width * channels);
            int filteredLength = checked((rowBytes + 1) * height);
            int rawLength = checked(rowBytes * height);
            int pixelCount = checked(width * height);
            byte[] filtered = ArrayPool<byte>.Shared.Rent(filteredLength);
            byte[]? raw = null;
            Rgb24[]? pixels = null;
            try
            {
                raw = ArrayPool<byte>.Shared.Rent(rawLength);
                pixels = ArrayPool<Rgb24>.Shared.Rent(pixelCount);
                compressed.Position = 0;
                using (var zlib = new ZLibStream(compressed, CompressionMode.Decompress, leaveOpen: true))
                {
                    int read = 0;
                    while (read < filteredLength)
                    {
                        int n = zlib.Read(filtered, read, filteredLength - read);
                        if (n == 0) throw new InvalidDataException("PNG image data is truncated.");
                        read += n;
                    }
                    if (zlib.ReadByte() != -1) throw new InvalidDataException("PNG image data contains excess decompressed bytes.");
                }

                for (int y = 0; y < height; y++)
                {
                    int source = y * (rowBytes + 1), target = y * rowBytes;
                    int filter = filtered[source++];
                    for (int x = 0; x < rowBytes; x++)
                    {
                        int left = x >= channels ? raw[target + x - channels] : 0;
                        int up = y > 0 ? raw[target + x - rowBytes] : 0;
                        int upperLeft = y > 0 && x >= channels ? raw[target + x - rowBytes - channels] : 0;
                        int value = filtered[source + x];
                        raw[target + x] = unchecked((byte)(value + (filter switch
                        {
                            0 => 0, 1 => left, 2 => up, 3 => (left + up) >> 1,
                            4 => Paeth(left, up, upperLeft),
                            _ => throw new InvalidDataException("Invalid PNG row filter.")
                        })));
                    }
                }

                for (int i = 0, p = 0; i < pixelCount; i++, p += channels)
                {
                    byte r, g, b, a = 255;
                    switch (colorType)
                    {
                        case 0:
                            r = g = b = raw[p];
                            if (transparency is not null && raw[p] == ReadBigEndian16(transparency, 0)) a = 0;
                            break;
                        case 2:
                            r = raw[p]; g = raw[p + 1]; b = raw[p + 2];
                            if (transparency is not null
                                && r == ReadBigEndian16(transparency, 0)
                                && g == ReadBigEndian16(transparency, 2)
                                && b == ReadBigEndian16(transparency, 4)) a = 0;
                            break;
                        case 3:
                            int paletteIndex = raw[p];
                            if (paletteIndex * 3 + 2 >= palette!.Length) throw new InvalidDataException("PNG palette index is out of range.");
                            r = palette[paletteIndex * 3]; g = palette[paletteIndex * 3 + 1]; b = palette[paletteIndex * 3 + 2];
                            if (transparency is not null && paletteIndex < transparency.Length) a = transparency[paletteIndex];
                            break;
                        case 4: r = g = b = raw[p]; a = raw[p + 1]; break;
                        default: r = raw[p]; g = raw[p + 1]; b = raw[p + 2]; a = raw[p + 3]; break;
                    }
                    pixels[i] = new Rgb24(Composite(r, a), Composite(g, a), Composite(b, a));
                }

                return processPixels(pixels.AsSpan(0, pixelCount));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(filtered);
                if (raw is not null) ArrayPool<byte>.Shared.Return(raw);
                if (pixels is not null) ArrayPool<Rgb24>.Shared.Return(pixels);
            }
        }

        private static byte Composite(byte channel, byte alpha) => (byte)((channel * alpha + 255 * (255 - alpha) + 127) / 255);
        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }
        private static uint ReadBigEndian(ReadOnlySpan<byte> data, int offset)
            => ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];
        private static int ReadBigEndian16(ReadOnlySpan<byte> data, int offset)
            => (data[offset] << 8) | data[offset + 1];
    }
}
