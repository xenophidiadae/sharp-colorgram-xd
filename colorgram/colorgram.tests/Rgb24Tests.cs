using Colorgram;
using Xunit;

namespace Colorgram.Tests;

public sealed class Rgb24Tests
{
    [Fact]
    public void Rgb24_HasExactlyThreeBytesForRgbSpanCasting()
        => Assert.Equal(3, System.Runtime.CompilerServices.Unsafe.SizeOf<Rgb24>());

    [Theory]
    [InlineData(0, 0, 0, "#000000")]
    [InlineData(255, 255, 255, "#FFFFFF")]
    [InlineData(18, 52, 86, "#123456")]
    [InlineData(255, 0, 128, "#FF0080")]
    public void ToHex_ReturnsUppercaseHex(byte r, byte g, byte b, string expected)
    {
        Assert.Equal(expected, new Rgb24(r, g, b).ToHex());
        Assert.Equal(expected, new Rgb24(r, g, b).ToString());
    }

    [Fact]
    public void WriteRgb_WritesThreeBytes()
    {
        Span<byte> buffer = stackalloc byte[4];
        new Rgb24(1, 2, 3).WriteRgb(buffer);

        Assert.Equal(new byte[] { 1, 2, 3, 0 }, buffer.ToArray());
    }

    [Fact]
    public void WriteRgb_RejectsShortBuffer()
        => Assert.Throws<ArgumentException>(WriteWithShortBuffer);

    [Theory]
    [InlineData(255, 255, 255, true)]
    [InlineData(255, 249, 255, true)]
    [InlineData(250, 250, 250, true)]
    [InlineData(255, 242, 255, true)]
    [InlineData(240, 255, 255, true)]
    public void IsNearWhite_UsesRgbDistanceFromWhite(byte r, byte g, byte b, bool expected)
        => Assert.Equal(expected, new Rgb24(r, g, b).IsNearWhite());

    [Theory]
    [InlineData(15, 15, 15, true)]
    [InlineData(0, 15, 0, true)]
    [InlineData(16, 0, 0, true)]
    [InlineData(0, 0, 27, false)]
    public void IsNearBlack_UsesInclusiveThreshold(byte r, byte g, byte b, bool expected)
        => Assert.Equal(expected, new Rgb24(r, g, b).IsNearBlack());

    [Fact]
    public void EqualityAndOrdering_Work()
    {
        var color = new Rgb24(10, 20, 30);

        Assert.Equal(color, new Rgb24(10, 20, 30));
        Assert.NotEqual(color, new Rgb24(10, 20, 31));
        Assert.Equal(color.GetHashCode(), new Rgb24(10, 20, 30).GetHashCode());

        Assert.True(new Rgb24(1, 0, 0).CompareTo(new Rgb24(2, 0, 0)) < 0);
        Assert.True(new Rgb24(1, 1, 0).CompareTo(new Rgb24(1, 0, 255)) > 0);
    }

    [Fact]
    public void Deconstruct_ReturnsChannels()
    {
        var (r, g, b) = new Rgb24(7, 8, 9);

        Assert.Equal((byte)7, r);
        Assert.Equal((byte)8, g);
        Assert.Equal((byte)9, b);
    }

    private static void WriteWithShortBuffer()
    {
        Span<byte> buffer = stackalloc byte[2];
        new Rgb24(1, 2, 3).WriteRgb(buffer);
    }
}
