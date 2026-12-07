using Colorgram;
using Xunit;

namespace Colorgram.Tests;

public sealed class ImageColorExtractorTests
{
    private static string TestImagePath
        => Path.Combine(AppContext.BaseDirectory, "TestData", "e714f49ca02c7c4b7999701e9b1f4c71.jpg");

    [Fact]
    public void Extract_DecodesImageFixture()
    {
        ExtractedColor[] colors = ImageColorExtractor.Extract(TestImagePath);

        Assert.InRange(colors.Length, 1, 6);
        Assert.InRange(colors.Sum(color => color.Proportion), 0.999999, 1.000001);
    }

    [Fact]
    public void ExtractForThemes_DecodesImageFixture()
    {
        ThemePalettes palettes = ImageColorExtractor.ExtractForThemes(TestImagePath);

        Assert.InRange(palettes.Light.Length, 1, 6);
        Assert.InRange(palettes.Dark.Length, 1, 6);
        Assert.InRange(palettes.Light.Sum(color => color.Proportion), 0.999999, 1.000001);
        Assert.InRange(palettes.Dark.Sum(color => color.Proportion), 0.999999, 1.000001);
    }

    [Fact]
    public void Extract_StreamLeavesStreamOpen()
    {
        using var stream = File.OpenRead(TestImagePath);

        Assert.NotEmpty(ImageColorExtractor.Extract(stream));
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void Extract_RejectsUnknownFormat()
    {
        using var stream = new MemoryStream("not an image"u8.ToArray());

        Assert.Throws<InvalidDataException>(() => ImageColorExtractor.Extract(stream));
    }

    [Fact]
    public void Extract_RejectsTruncatedJpeg()
    {
        byte[] jpeg = File.ReadAllBytes(TestImagePath);
        using var stream = new MemoryStream(jpeg[..24]);

        Assert.Throws<InvalidDataException>(() => ImageColorExtractor.Extract(stream));
    }
}
