using Colorgram;
using Xunit;

namespace Colorgram.Tests;

public sealed class LabColorTests
{
    [Fact]
    public void WhiteAndBlack_AreCorrect()
    {
        LabColor white = LabColor.FromRgb24(Rgb24.White);
        LabColor black = LabColor.FromRgb24(Rgb24.Black);

        Assert.Equal(100f, white.L, 3);
        Assert.Equal(0f, white.A, 3);
        Assert.Equal(0f, white.B, 3);

        Assert.Equal(0f, black.L, 3);
        Assert.Equal(0f, black.A, 3);
        Assert.Equal(0f, black.B, 3);
    }

    [Theory]
    [InlineData(255, 0, 0, 53.2408, 80.0925, 67.2032)]
    [InlineData(0, 255, 0, 87.7347, -86.1827, 83.1793)]
    [InlineData(0, 0, 255, 32.2970, 79.1875, -107.8602)]
    public void Primaries_MatchReferenceValues(byte r, byte g, byte b, float l, float a, float labB)
    {
        LabColor lab = LabColor.FromRgb24(new Rgb24(r, g, b));

        Assert.Equal(l, lab.L, 2);
        Assert.Equal(a, lab.A, 2);
        Assert.Equal(labB, lab.B, 2);
    }

    [Fact]
    public void RgbToLabToRgb_RoundTripsWithinOneChannelStep()
    {
        for (int r = 0; r <= 255; r += 17)
        {
            for (int g = 0; g <= 255; g += 17)
            {
                for (int b = 0; b <= 255; b += 17)
                {
                    var original = new Rgb24((byte)r, (byte)g, (byte)b);
                    Rgb24 roundTripped = LabColor.FromRgb24(original).ToRgb24();

                    Assert.InRange((int)roundTripped.R, original.R - 1, original.R + 1);
                    Assert.InRange((int)roundTripped.G, original.G - 1, original.G + 1);
                    Assert.InRange((int)roundTripped.B, original.B - 1, original.B + 1);
                }
            }
        }
    }

    [Fact]
    public void DeltaE76_IsEuclideanDistance()
    {
        var black = new LabColor(0, 0, 0);
        var white = new LabColor(100, 0, 0);

        Assert.Equal(0f, black.DeltaE76(black), 5);
        Assert.Equal(100f, black.DeltaE76(white), 5);
        Assert.Equal(10000f, black.DistanceSquared(white), 3);
    }

    [Theory]
    // Reference pairs from Sharma, Wu & Dalal (2005).
    [InlineData(50.0, 2.6772, -79.7751, 50.0, 0.0, -82.7485, 2.0425)]
    [InlineData(50.0, 3.1571, -77.2803, 50.0, 0.0, -82.7485, 2.8615)]
    [InlineData(50.0, 2.8361, -74.0200, 50.0, 0.0, -82.7485, 3.4412)]
    [InlineData(50.0, -1.3802, -84.2814, 50.0, 0.0, -82.7485, 1.0000)]
    [InlineData(50.0, 0.0, 0.0, 50.0, -1.0, 2.0, 2.3669)]
    [InlineData(50.0, 2.4900, -0.0010, 50.0, -2.4900, 0.0009, 7.1792)]
    [InlineData(50.0, 2.5000, 0.0000, 50.0, 0.0000, -2.5000, 4.3065)]
    [InlineData(50.0, 2.5000, 0.0000, 73.0, 25.0, -18.0, 27.1492)]
    [InlineData(50.0, 2.5000, 0.0000, 61.0, -5.0, 29.0, 22.8977)]
    [InlineData(60.2574, -34.0099, 36.2677, 60.4626, -34.1751, 39.4387, 1.2644)]
    [InlineData(63.0109, -31.0961, -5.8663, 62.8187, -29.7946, -4.0864, 1.2630)]
    public void DeltaE2000_MatchesSharmaReferenceData(
        double l1,
        double a1,
        double b1,
        double l2,
        double a2,
        double b2,
        double expected)
    {
        var first = new LabColor((float)l1, (float)a1, (float)b1);
        var second = new LabColor((float)l2, (float)a2, (float)b2);

        Assert.Equal(expected, first.DeltaE2000(second), 3);
        Assert.Equal(expected, second.DeltaE2000(first), 3);
    }

    [Fact]
    public void DeltaE2000_IsZeroForIdenticalColors()
        => Assert.Equal(0f, new LabColor(30, 10, -20).DeltaE2000(new LabColor(30, 10, -20)), 5);

    [Fact]
    public void RgbToLab_MatchesOriginalFormulaForEveryChannelValue()
    {
        for (int i = 0; i < 256; i++)
        {
            var rgb = new Rgb24((byte)i, (byte)(255 - i), (byte)((i * 73) & 255));
            double r = Decode(rgb.R), g = Decode(rgb.G), b = Decode(rgb.B);
            double fx = Pivot((0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047);
            double fy = Pivot(0.2126729 * r + 0.7151522 * g + 0.0721750 * b);
            double fz = Pivot((0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883);
            Assert.Equal(new LabColor((float)(116 * fy - 16), (float)(500 * (fx - fy)), (float)(200 * (fy - fz))),
                LabColor.FromRgb24(rgb));
        }

        static double Decode(byte value)
        {
            double c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        static double Pivot(double value)
            => value > 216.0 / 24389.0 ? Math.Cbrt(value) : ((24389.0 / 27.0) * value + 16.0) / 116.0;
    }
}
