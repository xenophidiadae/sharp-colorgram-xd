using Colorgram;
using Xunit;

namespace Colorgram.Tests;

public sealed class ColorHistogramTests
{
    [Fact]
    public void Create_CountsBucketsAndTotal()
    {
        var red = new Rgb24(255, 0, 0);
        var green = new Rgb24(0, 255, 0);

        Rgb24[] pixels = [red, red, green, red];
        ColorHistogram histogram = ColorHistogram.Create(pixels);

        Assert.Equal(4, histogram.TotalCount);
        Assert.Equal(2, histogram.DistinctCount);
        Assert.Equal(3, histogram[Rgb5.FromRgb24(red)]);
        Assert.Equal(1, histogram[Rgb5.FromRgb24(green)]);
        Assert.Equal(0, histogram[Rgb5.FromRgb24(new Rgb24(0, 0, 255))]);
    }

    [Fact]
    public void Create_GroupsColorsThatDifferOnlyInLowBits()
    {
        Rgb24[] pixels =
        [
            new Rgb24(0, 0, 0),
            new Rgb24(7, 7, 7),
            new Rgb24(8, 8, 8),
        ];

        ColorHistogram histogram = ColorHistogram.Create(pixels);

        Assert.Equal(2, histogram.DistinctCount);
        Assert.Equal(2, histogram[Rgb5.FromRgb24(new Rgb24(0, 0, 0))]);
        Assert.Equal(1, histogram[Rgb5.FromRgb24(new Rgb24(8, 8, 8))]);
    }

    [Fact]
    public void Create_KeepsBucketsSortedByPackedValue()
    {
        Rgb24[] pixels =
        [
            new Rgb24(0, 0, 255),
            new Rgb24(255, 0, 0),
            new Rgb24(0, 255, 0),
            new Rgb24(0, 0, 255),
        ];

        ReadOnlySpan<ColorBucket> buckets = ColorHistogram.Create(pixels).Buckets;

        for (int i = 1; i < buckets.Length; i++)
        {
            Assert.True(buckets[i - 1].Color.CompareTo(buckets[i].Color) < 0);
        }
    }

    [Fact]
    public void Create_IgnoresNearWhiteAndNearBlackWhenRequested()
    {
        Rgb24[] pixels =
        [
            new Rgb24(255, 255, 255),
            new Rgb24(250, 250, 250),
            new Rgb24(249, 249, 249),
            new Rgb24(0, 0, 0),
            new Rgb24(15, 15, 15),
            new Rgb24(16, 16, 16),
        ];

        ColorHistogram histogram = ColorHistogram.Create(pixels, ignoreWhite: true, ignoreBlack: true);

        Assert.Equal(1, histogram.TotalCount);
        Assert.Equal(1, histogram.DistinctCount);
        Assert.Equal(0, histogram[Rgb5.FromRgb24(new Rgb24(249, 249, 249))]);
        Assert.Equal(1, histogram[Rgb5.FromRgb24(new Rgb24(16, 16, 16))]);
    }

    [Fact]
    public void Create_ReturnsEmptyHistogramForEmptyInput()
    {
        ColorHistogram histogram = ColorHistogram.Create(ReadOnlySpan<Rgb24>.Empty);

        Assert.Equal(0, histogram.TotalCount);
        Assert.Equal(0, histogram.DistinctCount);
        Assert.True(histogram.Buckets.IsEmpty);
    }

    [Fact]
    public void Create_FromRgbBytes_MatchesStructOverload()
    {
        byte[] rgb =
        [
            248, 0, 0,
            0, 248, 0,
            248, 0, 0,
            13, 200, 99,
        ];

        ColorHistogram fromBytes = ColorHistogram.Create(rgb);
        ColorHistogram fromStructs = ColorHistogram.Create(new Rgb24[]
        {
            new(248, 0, 0),
            new(0, 248, 0),
            new(248, 0, 0),
            new(13, 200, 99),
        });

        Assert.Equal(fromStructs.TotalCount, fromBytes.TotalCount);
        Assert.Equal(fromStructs.DistinctCount, fromBytes.DistinctCount);
        Assert.Equal(fromStructs.Buckets.ToArray(), fromBytes.Buckets.ToArray());
    }

    [Fact]
    public void Create_FromRgbBytes_RejectsIncompletePixels()
        => Assert.Throws<ArgumentException>(() => ColorHistogram.Create(new byte[] { 1, 2, 3, 4 }));

    [Fact]
    public void Create_ReturnsEmptyHistogramWhenEverythingIsIgnored()
    {
        Rgb24[] pixels = [Rgb24.White, Rgb24.Black];

        ColorHistogram histogram = ColorHistogram.Create(pixels, ignoreWhite: true, ignoreBlack: true);

        Assert.Equal(0, histogram.TotalCount);
        Assert.True(histogram.Buckets.IsEmpty);
    }

    [Fact]
    public void Bucket_ExposesTheExpandedCenterColor()
    {
        var bucket = new ColorBucket(Rgb5.FromRgb24(new Rgb24(130, 5, 200)), 42);

        Assert.Equal(42, bucket.Count);
        Assert.Equal(new Rgb24(132, 0, 206), bucket.Rgb);
    }
}
