using System.Runtime.InteropServices;
using Colorgram;
using Colorgram.Internal;
using Xunit;

namespace Colorgram.Tests;

public sealed class BufferLifetimeTests
{
    [Fact]
    public void Rgb24_IsExactlyThreePackedBytes()
    {
        Rgb24[] pixels = [new(1, 2, 3), new(4, 5, 6)];
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6 }, MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray());
    }

    [Fact]
    public void ReturnedResultsSurvivePoolReuseAndConcurrentExtractions()
    {
        Rgb24[] pixels = CreatePixels();
        var options = new ColorExtractionOptions { ColorCount = 80, MergeThreshold = 3, Seed = 42 };
        ExtractedColor[] expected = ColorExtractor.Extract(pixels, options);
        ColorHistogram histogram = ColorHistogram.Create(pixels);
        ColorBucket[] expectedBuckets = histogram.Buckets.ToArray();

        Parallel.For(0, 24, i =>
        {
            var changed = options with { ColorCount = i % 2 == 0 ? 1 : 12 };
            ColorExtractor.Extract(pixels, changed);
            ColorHistogram.Create(pixels.AsSpan(0, 7));
            var destination = new ExtractedColor[options.ColorCount + 1];
            var sentinel = new ExtractedColor(new Rgb24(1, 2, 3), -1);
            destination.AsSpan().Fill(sentinel);
            int written = ColorExtractor.Extract(pixels, destination, options);
            Assert.Equal(expected, destination[..written]);
            Assert.All(destination[written..], color => Assert.Equal(sentinel, color));
        });

        Assert.Equal(expected, ColorExtractor.Extract(pixels, options));
        Assert.Equal(expectedBuckets, histogram.Buckets.ToArray());
    }

    [Fact]
    public void MergeWithCachePreservesExactResultsAcrossRepeatedPoolReuse()
    {
        Rgb24[] pixels = CreatePixels();
        var options = new ColorExtractionOptions { ColorCount = 32, MergeThreshold = 100, Seed = 42 };
        ExtractedColor[] expected = ColorExtractor.Extract(pixels, options);
        for (int i = 0; i < 100; i++)
        {
            ColorExtractor.Extract(pixels, options with { ColorCount = 1, MergeThreshold = 0 });
            Assert.Equal(expected, ColorExtractor.Extract(pixels, options));
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(2f)]
    [InlineData(10f)]
    [InlineData(100f)]
    public void CachedMergeMatchesRecomputedMergeExactly(float threshold)
    {
        var random = new Random(731);
        var initial = new ColorCluster[96];
        for (int i = 0; i < initial.Length; i++)
        {
            var rgb = new Rgb24((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
            initial[i] = new ColorCluster(
                LabColor.FromRgb24(rgb), rgb, 1 + random.Next(1000));
        }

        ColorCluster[] cached = (ColorCluster[])initial.Clone();
        ColorCluster[] recomputed = (ColorCluster[])initial.Clone();

        int cachedCount = ColorExtractor.MergeClusters(cached, threshold);
        int recomputedCount = ColorExtractor.MergeClustersWithoutCache(recomputed, threshold);

        Assert.Equal(recomputedCount, cachedCount);
        Assert.Equal(recomputed.AsSpan(0, recomputedCount).ToArray(), cached.AsSpan(0, cachedCount).ToArray());
    }

    [Fact]
    public void FailedDestinationWriteDoesNotCorruptFollowingExtraction()
    {
        Rgb24[] pixels = CreatePixels();
        var options = new ColorExtractionOptions { ColorCount = 80, MaxIterations = 1 };
        var expected = ColorExtractor.Extract(pixels, options);
        Assert.Throws<ArgumentException>(() => ColorExtractor.Extract(pixels, new ExtractedColor[1], options));
        Assert.Equal(expected, ColorExtractor.Extract(pixels, options));
    }

    [Fact]
    public void DenseHistogramPreservesEveryBucketAndPixel()
    {
        var pixels = new Rgb24[Rgb5.BucketCount];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Rgb5.FromPacked((ushort)i).ToRgb24();
        }

        ColorHistogram histogram = ColorHistogram.Create(pixels);
        Assert.Equal(pixels.Length, histogram.TotalCount);
        Assert.Equal(pixels.Length, histogram.DistinctCount);
        for (int i = 0; i < pixels.Length; i++)
        {
            Assert.Equal(i, histogram.Buckets[i].Color.Packed);
            Assert.Equal(1, histogram.Buckets[i].Count);
        }

        var options = new ColorExtractionOptions { ColorCount = pixels.Length };
        var palette = ColorExtractor.Extract(pixels, options);
        Assert.Equal(pixels.Length, palette.Length);
        for (int i = 0; i < pixels.Length; i++)
        {
            Assert.Equal(pixels[i], palette[i].Rgb);
            Assert.Equal(1d / pixels.Length, palette[i].Proportion);
        }
    }

    private static Rgb24[] CreatePixels()
    {
        var random = new Random(1729);
        var pixels = new Rgb24[512];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Rgb24((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
        }

        return pixels;
    }
}
