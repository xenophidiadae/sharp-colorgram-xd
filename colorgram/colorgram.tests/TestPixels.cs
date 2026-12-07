using Colorgram;

namespace Colorgram.Tests;

internal static class TestPixels
{
    public static Rgb24 BucketCenter(Rgb24 color) => Rgb5.FromRgb24(color).ToRgb24();

    public static Rgb24[] Repeat(Rgb24 color, int count)
    {
        var pixels = new Rgb24[count];
        Array.Fill(pixels, color);
        return pixels;
    }

    public static Rgb24[] Blocks(params (Rgb24 Color, int Count)[] blocks)
    {
        int total = 0;
        foreach ((Rgb24 _, int count) in blocks)
        {
            total += count;
        }

        var pixels = new Rgb24[total];
        int offset = 0;

        foreach ((Rgb24 color, int count) in blocks)
        {
            Array.Fill(pixels, color, offset, count);
            offset += count;
        }

        return pixels;
    }
}
