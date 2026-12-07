using Colorgram;
using Xunit;

namespace Colorgram.Tests;

public sealed class Rgb5Tests
{
    [Fact]
    public void Constants_MatchTheHistogramSize()
    {
        Assert.Equal(32, Rgb5.ChannelValues);
        Assert.Equal(32768, Rgb5.BucketCount);
    }

    [Fact]
    public void DefaultValue_IsBlack()
    {
        Rgb5 color = default;

        Assert.Equal(0, color.Packed);
        Assert.Equal(new Rgb24(0, 0, 0), color.ToRgb24());
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(255, 0, 0, 31744)]
    [InlineData(0, 255, 0, 992)]
    [InlineData(0, 0, 255, 31)]
    [InlineData(255, 255, 255, 32767)]
    public void Packing_UsesRrrrrGggggBbbbbLayout(byte r, byte g, byte b, int packed)
    {
        Rgb5 color = Rgb5.FromRgb24(new Rgb24(r, g, b));

        Assert.Equal((ushort)packed, color.Packed);
        Assert.Equal(color, Rgb5.FromPacked((ushort)packed));
    }

    [Theory]
    [InlineData(7, 8, 15, 0, 1, 1)]
    [InlineData(255, 255, 255, 31, 31, 31)]
    [InlineData(130, 130, 130, 16, 16, 16)]
    public void Quantization_DropsTheLowThreeBits(byte r, byte g, byte b, byte qr, byte qg, byte qb)
    {
        Rgb5 color = Rgb5.FromRgb24(new Rgb24(r, g, b));

        Assert.Equal(qr, color.R);
        Assert.Equal(qg, color.G);
        Assert.Equal(qb, color.B);
    }

    [Fact]
    public void Expansion_RestoresBucketCenters()
    {
        for (byte channel = 0; channel < Rgb5.ChannelValues; channel++)
        {
            Rgb5 color = Rgb5.FromPacked((ushort)(channel << 10));
            byte expanded = color.ToRgb24().R;

            Assert.Equal(channel, (byte)(expanded >> 3));
        }
    }

    [Fact]
    public void Expansion_KeepsTheEndpointsExact()
    {
        Assert.Equal((byte)0, Rgb5.FromPacked(0).ToRgb24().R);
        Assert.Equal((byte)255, Rgb5.FromPacked(32767).ToRgb24().B);
    }

    [Fact]
    public void FromPacked_RejectsOutOfRangeValues()
        => Assert.Throws<ArgumentOutOfRangeException>(() => Rgb5.FromPacked(32768));

    [Fact]
    public void EqualityAndOrdering_Work()
    {
        Rgb5 color = Rgb5.FromRgb24(new Rgb24(100, 150, 200));

        Assert.Equal(color, Rgb5.FromRgb24(new Rgb24(100, 150, 200)));
        Assert.NotEqual(color, Rgb5.FromRgb24(new Rgb24(100, 150, 208)));
        Assert.True(Rgb5.FromPacked(1).CompareTo(Rgb5.FromPacked(2)) < 0);
    }
}
