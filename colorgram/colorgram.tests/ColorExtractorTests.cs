using Colorgram;
using Xunit;

namespace Colorgram.Tests;

public sealed class ColorExtractorTests
{
    private static readonly Rgb24 Red = new(248, 0, 0);
    private static readonly Rgb24 Green = new(0, 248, 0);
    private static readonly Rgb24 Blue = new(0, 0, 248);

    [Fact]
    public void ExtractForThemes_ReturnsLightAndDarkAdaptationsOfSharedPalette()
    {
        Rgb24[] pixels = TestPixels.Blocks((new Rgb24(30, 90, 180), 7), (new Rgb24(210, 80, 40), 3));
        var options = new ColorExtractionOptions { ColorCount = 2 };

        ThemePalettes palettes = ColorExtractor.ExtractForThemes(pixels, options);

        Assert.Equal(2, palettes.Light.Length);
        Assert.Equal(2, palettes.Dark.Length);
        Assert.Equal(ColorExtractor.Extract(pixels, options).Select(c => c.Proportion), palettes.Light.Select(c => c.Proportion));
        Assert.Equal(palettes.Light.Select(c => c.Proportion), palettes.Dark.Select(c => c.Proportion));
        for (int i = 0; i < 2; i++)
            Assert.True(palettes.Light[i].Lab.L >= palettes.Dark[i].Lab.L);
    }

    [Fact]
    public void ExtractForThemes_PreservesBlackInDarkPalette()
    {
        Rgb24[] pixels = TestPixels.Blocks((Rgb24.Black, 10), (new Rgb24(100, 100, 100), 5));

        ThemePalettes palettes = ColorExtractor.ExtractForThemes(
            pixels, new ColorExtractionOptions { ColorCount = 2 });

        ExtractedColor black = ColorExtractor.Extract(
            pixels, new ColorExtractionOptions { ColorCount = 2 })
            .Single(color => color.Rgb.IsNearBlack());
        int blackIndex = Array.FindIndex(palettes.Dark, color => color.Proportion == black.Proportion);

        Assert.True(blackIndex >= 0);
        Assert.Equal(black.Rgb, palettes.Dark[blackIndex].Rgb);
        Assert.Equal(black.Rgb, palettes.Light[blackIndex].Rgb);
    }

    [Fact]
    public void ExtractAccents_FindsSmallVividColorWithoutChangingRegularExtraction()
    {
        Rgb24 accent = new(0, 255, 255);
        Rgb24[] pixels = TestPixels.Blocks((new Rgb24(110, 110, 110), 970), (accent, 30));
        var options = new ColorExtractionOptions { ColorCount = 1 };

        ExtractedColor[] usual = ColorExtractor.Extract(pixels, options);
        ExtractedColor[] accents = ColorExtractor.ExtractAccents(pixels, options);

        Assert.Single(usual);
        Assert.Single(accents);
        Assert.Equal(TestPixels.BucketCenter(accent), accents[0].Rgb);
        Assert.Equal(0.03, accents[0].Proportion, 10);
    }

    [Fact]
    public void ExtractAccents_DoesNotDiscardColorJustBecauseItIsInThePalette()
    {
        Rgb24 accent = new(0, 255, 255);
        Rgb24[] pixels = TestPixels.Blocks((new Rgb24(110, 110, 110), 970), (accent, 30));

        ExtractedColor[] accents = ColorExtractor.ExtractAccents(
            pixels, new ColorExtractionOptions { ColorCount = 6 });

        Assert.Contains(accents, color => color.Rgb == TestPixels.BucketCenter(accent));
    }

    [Fact]
    public void ExtractAccents_WhiteFilteringIsControlledByOptions()
    {
        Rgb24 accent = new(0, 255, 255);
        Rgb24[] pixels = TestPixels.Blocks(
            (new Rgb24(110, 110, 110), 970), (accent, 30), (Rgb24.White, 500));

        ExtractedColor[] accents = ColorExtractor.ExtractAccents(
            pixels,
            new ColorExtractionOptions { ColorCount = 1, IgnoreWhite = true });

        Assert.Contains(accents, color => color.Rgb == TestPixels.BucketCenter(accent));
        Assert.Equal(30d / 1000d, accents.Single(color => color.Rgb == TestPixels.BucketCenter(accent)).Proportion, 10);
    }

    [Fact]
    public void Extract_UsesConfiguredNearWhiteRadius()
    {
        Rgb24 nearWhite = new(255, 240, 255);
        Rgb24[] pixels = TestPixels.Blocks((Rgb24.Black, 10), (nearWhite, 10));

        ExtractedColor[] retained = ColorExtractor.Extract(pixels, new ColorExtractionOptions
        {
            ColorCount = 2,
            IgnoreWhite = true,
            NearWhiteRadius = 14,
        });
        ExtractedColor[] filtered = ColorExtractor.Extract(pixels, new ColorExtractionOptions
        {
            ColorCount = 2,
            IgnoreWhite = true,
            NearWhiteRadius = 15,
        });

        Assert.Equal(2, retained.Length);
        Assert.Single(filtered);
        Assert.Equal(Rgb24.Black, filtered[0].Rgb);
    }

    [Fact]
    public void ExtractAccents_RejectsSinglePixelNoiseByDefault()
    {
        Rgb24[] pixels = TestPixels.Blocks((new Rgb24(110, 110, 110), 999), (Blue, 1));

        Assert.Empty(ColorExtractor.ExtractAccents(pixels, new ColorExtractionOptions { ColorCount = 1 }));
    }

    [Fact]
    public void Extract_ClustersSimilarColorsTogether()
    {
        var pixels = new List<Rgb24>();

        for (int r = 240; r <= 255; r++)
        {
            for (int i = 0; i < 20; i++)
            {
                pixels.Add(new Rgb24((byte)r, 0, 0));
            }
        }

        for (int i = 0; i < 100; i++)
        {
            pixels.Add(Blue);
        }

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels.ToArray(),
            new ColorExtractionOptions { ColorCount = 2 });

        EqualWithMessage(2, result.Length, $"Ожидалось кластеров: 2; получено: {result.Length}. Результат: {Format(result)}");

        ExtractedColor red = result.Single(color => color.Rgb.R > 150);
        ExtractedColor blue = result.Single(color => color.Rgb.B > 150);

        Assert.InRange(red.Rgb.R, (byte)245, (byte)255);
        EqualRounded(320.0 / 420.0, red.Proportion, 6, $"Ожидалась доля красного кластера: {320.0 / 420.0:F6}; получено: {red.Proportion:F6}");
        EqualRounded(100.0 / 420.0, blue.Proportion, 6, $"Ожидалась доля синего кластера: {100.0 / 420.0:F6}; получено: {blue.Proportion:F6}");
    }

    [Fact]
    public void Extract_SingleColorIsTheWeightedMean()
    {
        Rgb24[] pixels = TestPixels.Blocks(
            (new Rgb24(240, 0, 0), 3),
            (new Rgb24(0, 0, 240), 1));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 1 });

        Assert.Single(result);
        Assert.Equal(1.0, result[0].Proportion, 10);
        Assert.InRange(result[0].Rgb.R, (byte)170, (byte)190);
        Assert.InRange(result[0].Rgb.B, (byte)50, (byte)70);
        Assert.Equal(0, result[0].Rgb.G);
    }

    [Fact]
    public void Extract_ReturnsDominantColorsInProportionOrder()
    {
        Rgb24[] pixels = TestPixels.Blocks(
            (Red, 600),
            (Green, 300),
            (Blue, 100));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 3 });

        EqualWithMessage(3, result.Length, $"Ожидалось цветов: 3; получено: {result.Length}. Результат: {Format(result)}");
        EqualWithMessage(new Rgb24(255, 0, 0), result[0].Rgb, $"Ожидался красный цвет #FF0000; получен: {result[0].Rgb}");
        EqualWithMessage(new Rgb24(0, 255, 0), result[1].Rgb, $"Ожидался зелёный цвет #00FF00; получен: {result[1].Rgb}");
        EqualWithMessage(new Rgb24(0, 0, 255), result[2].Rgb, $"Ожидался синий цвет #0000FF; получен: {result[2].Rgb}");

        EqualRounded(0.6, result[0].Proportion, 10, $"Ожидалась доля 0.6; получено: {result[0].Proportion:F10}");
        EqualRounded(0.3, result[1].Proportion, 10, $"Ожидалась доля 0.3; получено: {result[1].Proportion:F10}");
        EqualRounded(0.1, result[2].Proportion, 10, $"Ожидалась доля 0.1; получено: {result[2].Proportion:F10}");
        EqualRounded(1.0, result.Sum(color => color.Proportion), 10, $"Ожидалась сумма долей 1.0; получено: {result.Sum(color => color.Proportion):F10}");
    }

    [Fact]
    public void Extract_ReturnsFewerColorsWhenTheImageHasFewerDistinctBuckets()
    {
        Rgb24[] pixels = TestPixels.Blocks((Red, 10), (Blue, 5));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 8 });

        Assert.Equal(2, result.Length);
        Assert.Equal(1.0, result.Sum(color => color.Proportion), 10);
    }

    [Fact]
    public void Extract_UniformImageReturnsSingleFullProportionColor()
    {
        var color = new Rgb24(64, 64, 64);
        Rgb24[] pixels = TestPixels.Repeat(color, 1000);

        ExtractedColor[] result = ColorExtractor.Extract(pixels, new ColorExtractionOptions { ColorCount = 5 });

        Assert.Single(result);
        Assert.Equal(TestPixels.BucketCenter(color), result[0].Rgb);
        Assert.Equal(1.0, result[0].Proportion, 10);
    }

    [Fact]
    public void Extract_EmptyInputReturnsEmptyArray()
    {
        ExtractedColor[] result = ColorExtractor.Extract(ReadOnlySpan<Rgb24>.Empty);

        Assert.Empty(result);
    }

    [Fact]
    public void Extract_FromRgbBytes_MatchesStructOverload()
    {
        Rgb24[] pixels = TestPixels.Blocks((Red, 60), (Green, 30), (Blue, 10));
        var rgb = new byte[pixels.Length * 3];
        for (int i = 0; i < pixels.Length; i++)
        {
            rgb[(i * 3) + 0] = pixels[i].R;
            rgb[(i * 3) + 1] = pixels[i].G;
            rgb[(i * 3) + 2] = pixels[i].B;
        }

        var options = new ColorExtractionOptions { ColorCount = 3, Seed = 7 };

        Assert.Equal(
            ColorExtractor.Extract(pixels, options),
            ColorExtractor.Extract(rgb, options));
    }

    [Fact]
    public void Extract_FromRgbBytes_RejectsIncompletePixels()
        => Assert.Throws<ArgumentException>(() => ColorExtractor.Extract(new byte[] { 1, 2, 3, 4 }));

    [Fact]
    public void Extract_FromRgbBytes_CanWriteIntoACallerProvidedSpan()
    {
        Rgb24[] pixels = TestPixels.Blocks((Red, 6), (Green, 3), (Blue, 1));
        byte[] rgb = pixels.SelectMany(color => new[] { color.R, color.G, color.B }).ToArray();
        var options = new ColorExtractionOptions { ColorCount = 3 };
        ExtractedColor[] expected = ColorExtractor.Extract(rgb, options);
        Span<ExtractedColor> destination = stackalloc ExtractedColor[3];

        int written = ColorExtractor.Extract(rgb, destination, options);

        Assert.Equal(expected.Length, written);
        Assert.Equal(expected, destination[..written].ToArray());
    }

    [Fact]
    public void Extract_IgnoreWhiteChangesTheDenominator()
    {
        Rgb24[] pixels = TestPixels.Blocks((Rgb24.White, 500), (Red, 500));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { IgnoreWhite = true });

        Assert.Single(result);
        Assert.Equal(new Rgb24(255, 0, 0), result[0].Rgb);
        Assert.Equal(1.0, result[0].Proportion, 10);
    }

    [Fact]
    public void Extract_IgnoreBlackChangesTheDenominator()
    {
        Rgb24[] pixels = TestPixels.Blocks((Rgb24.Black, 500), (Blue, 500));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { IgnoreBlack = true });

        Assert.Single(result);
        Assert.Equal(new Rgb24(0, 0, 255), result[0].Rgb);
        Assert.Equal(1.0, result[0].Proportion, 10);
    }

    [Fact]
    public void Extract_ReturnsEmptyWhenAllPixelsAreIgnored()
    {
        Rgb24[] pixels = TestPixels.Blocks((Rgb24.White, 10), (Rgb24.Black, 10));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { IgnoreWhite = true, IgnoreBlack = true });

        Assert.Empty(result);
    }

    [Fact]
    public void Extract_IsDeterministicForTheSameSeed()
    {
        Rgb24[] pixels = TestPixels.Blocks(
            (new Rgb24(255, 0, 0), 100),
            (new Rgb24(0, 255, 0), 80),
            (new Rgb24(0, 0, 255), 60),
            (new Rgb24(255, 255, 0), 40),
            (new Rgb24(0, 255, 255), 20));

        var options = new ColorExtractionOptions { ColorCount = 2, Seed = 12345 };

        Assert.Equal(ColorExtractor.Extract(pixels, options), ColorExtractor.Extract(pixels, options));
    }

    [Fact]
    public void Extract_DifferentSeedsStillProduceNormalizedProportions()
    {
        Rgb24[] pixels = TestPixels.Blocks(
            (new Rgb24(255, 0, 0), 100),
            (new Rgb24(0, 255, 0), 80),
            (new Rgb24(0, 0, 255), 60),
            (new Rgb24(255, 255, 0), 40));

        ExtractedColor[] first = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 2, Seed = 1 });
        ExtractedColor[] second = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 2, Seed = 2 });

        Assert.Equal(1.0, first.Sum(color => color.Proportion), 10);
        Assert.Equal(1.0, second.Sum(color => color.Proportion), 10);
        Assert.Equal(2, first.Length);
        Assert.Equal(2, second.Length);
    }

    [Fact]
    public void Extract_MergeThresholdCombinesPerceptuallyCloseColors()
    {
        var darkRed = new Rgb24(232, 0, 0);
        var brightRed = new Rgb24(248, 0, 0);
        Rgb24[] pixels = TestPixels.Blocks((darkRed, 50), (brightRed, 50), (Blue, 10));

        ExtractedColor[] separate = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 3, MergeThreshold = 0 });
        ExtractedColor[] merged = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 3, MergeThreshold = 10 });

        Assert.Equal(3, separate.Length);
        Assert.Equal(2, merged.Length);

        ExtractedColor red = merged.Single(color => color.Rgb.R > 200 && color.Rgb.G < 50 && color.Rgb.B < 50);
        ExtractedColor blue = merged.Single(color => color.Rgb.B > 200);
        Assert.InRange(red.Rgb.R, (byte)235, (byte)255);
        Assert.Equal(100.0 / 110.0, red.Proportion, 10);
        Assert.Equal(10.0 / 110.0, blue.Proportion, 10);
    }

    [Fact]
    public void Extract_WithZeroMergeThresholdKeepsCloseColorsSeparate()
    {
        var darkRed = new Rgb24(232, 0, 0);
        var brightRed = new Rgb24(248, 0, 0);
        Rgb24[] pixels = TestPixels.Blocks((darkRed, 50), (brightRed, 50));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 2 });

        Assert.Equal(2, result.Length);
    }

    [Fact]
    public void Extract_CanWriteIntoACallerProvidedSpan()
    {
        Rgb24[] pixels = TestPixels.Blocks((Red, 6), (Green, 3), (Blue, 1));
        var options = new ColorExtractionOptions { ColorCount = 3 };
        ExtractedColor[] expected = ColorExtractor.Extract(pixels, options);
        Span<ExtractedColor> destination = stackalloc ExtractedColor[3];

        int written = ColorExtractor.Extract(pixels, destination, options);

        Assert.Equal(expected.Length, written);
        Assert.Equal(expected, destination[..written].ToArray());
    }

    [Fact]
    public void Extract_RejectsTooSmallDestination()
        => Assert.Throws<ArgumentException>(ExtractWithTooSmallDestination);

    [Theory]
    [InlineData(0, 32, 0f)]
    [InlineData(3, 0, 0f)]
    [InlineData(3, 32, -1f)]
    public void Extract_ValidatesOptions(int colorCount, int maxIterations, float mergeThreshold)
    {
        var options = new ColorExtractionOptions
        {
            ColorCount = colorCount,
            MaxIterations = maxIterations,
            MergeThreshold = mergeThreshold,
        };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ColorExtractor.Extract(new[] { Red }, options));
    }

    [Fact]
    public void Extract_RejectsNaNMergeThreshold()
    {
        var options = new ColorExtractionOptions { MergeThreshold = float.NaN };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ColorExtractor.Extract(new[] { Red }, options));
    }

    [Fact]
    public void DefaultOptions_RequestSixColors()
    {
        var options = new ColorExtractionOptions();

        Assert.Equal(6, options.ColorCount);
        Assert.Equal(32, options.MaxIterations);
        Assert.Equal(0f, options.MergeThreshold);
        Assert.False(options.IgnoreWhite);
        Assert.False(options.IgnoreBlack);
    }

    [Fact]
    public void Extract_UsesQuantizedBucketCenters()
    {
        var color = new Rgb24(130, 5, 200);
        Rgb24[] pixels = TestPixels.Repeat(color, 10);

        ExtractedColor[] result = ColorExtractor.Extract(pixels);

        Assert.Single(result);
        Assert.Equal(new Rgb24(132, 0, 206), result[0].Rgb);
    }

    [Fact]
    public void Extract_RepeatedPooledRunsPreserveWeightsAndResults()
    {
        Rgb24[] pixels = TestPixels.Blocks(
            (new Rgb24(255, 0, 0), 257),
            (new Rgb24(0, 255, 0), 131),
            (new Rgb24(0, 0, 255), 67),
            (new Rgb24(255, 255, 0), 23));
        var options = new ColorExtractionOptions { ColorCount = 3, Seed = 42 };
        ExtractedColor[] expected = ColorExtractor.Extract(pixels, options);

        for (int i = 0; i < 100; i++)
        {
            ExtractedColor[] actual = ColorExtractor.Extract(pixels, options);
            Assert.Equal(expected, actual);
            Assert.Equal(1.0, actual.Sum(color => color.Proportion), 10);
            Assert.Equal(actual.OrderByDescending(color => color.Proportion), actual);
        }
    }

    [Fact]
    public void Extract_OneClusterPreservesTheWeightedRgbMeanAndTotalMass()
    {
        Rgb24[] pixels = TestPixels.Blocks(
            (new Rgb24(32, 80, 160), 3),
            (new Rgb24(224, 160, 32), 1));

        ExtractedColor[] result = ColorExtractor.Extract(
            pixels,
            new ColorExtractionOptions { ColorCount = 1 });

        Assert.Single(result);
        Assert.Equal(1d, result[0].Proportion, 10);
        Assert.Equal(new Rgb24(83, 103, 132), result[0].Rgb);
    }

    private static void ExtractWithTooSmallDestination()
    {
        Rgb24[] pixels = TestPixels.Blocks((Red, 6), (Green, 3), (Blue, 1));
        var options = new ColorExtractionOptions { ColorCount = 3 };
        Span<ExtractedColor> destination = stackalloc ExtractedColor[2];

        ColorExtractor.Extract(pixels, destination, options);
    }

    private static string Format(IEnumerable<ExtractedColor> colors)
        => $"[{string.Join(", ", colors.Select(color => $"{color.Rgb} ({color.Proportion:P2})"))}]";

    private static void EqualWithMessage<T>(T expected, T actual, string message)
        => Assert.True(EqualityComparer<T>.Default.Equals(expected, actual), message);

    private static void EqualRounded(double expected, double actual, int precision, string message)
        => Assert.True(Math.Round(expected, precision) == Math.Round(actual, precision), message);
}
