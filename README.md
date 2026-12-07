## Extract a palette from an image

```csharp
using Colorgram;

ExtractedColor[] palette = ImageColorExtractor.Extract("photo.jpg");

foreach (ExtractedColor color in palette)
    Console.WriteLine($"{color.Rgb.ToHex()}  {color.Proportion:P1}");
```

`ImageColorExtractor.Extract` also accepts a readable `Stream` (which remains open) or encoded image bytes as `ReadOnlySpan<byte>`.

Supported PNG images are non-interlaced, 8-bit grayscale, RGB, indexed, grayscale-alpha, or RGBA. Transparent PNG pixels are composited over white. APNG, interlaced and 16-bit PNG, CMYK JPEG, and EXIF orientation are not supported. Image input is limited to 256 MiB and 25 megapixels.

## Extract from RGB pixels

```csharp
using Colorgram;

Rgb24[] pixels = LoadPixels();
var options = new ColorExtractionOptions
{
    ColorCount = 6,
    IgnoreWhite = true,
    IgnoreBlack = true,
    Seed = 42,
    MergeThreshold = 5f,
};

ExtractedColor[] palette = ColorExtractor.Extract(pixels, options);
```

Colorgram also accepts tightly packed RGB bytes (three bytes per pixel), and provides a `Span<ExtractedColor>` overload for callers that want to provide the result buffer. `ColorExtractionOptions` controls palette size, white/black filtering radii, seed, iteration limit, and optional CIEDE2000 cluster merging.

## Light and dark theme palettes

Colorgram extracts a shared palette once, then adapts its colors for light and dark surfaces while retaining hue and chroma where possible:

```csharp
ThemePalettes themes = ImageColorExtractor.ExtractForThemes("photo.jpg");
ExtractedColor[] lightPalette = themes.Light;
ExtractedColor[] darkPalette = themes.Dark;
```

For decoded pixels, use `ColorExtractor.ExtractForThemes(pixels)`.

## Example:

**Light**

`#D2CBC3` 32.4% · `#947F7D` 24.9% · `#BDAAA1` 18.3% · `#A17B71` 10.9% · `#9A7E73` 7.9% · `#DA5A5A` 5.6%

![Light theme palette](colorgram/docs/images/palettes/e714f49ca02c7c4b7999701e9b1f4c71-light.png)

**Dark**

`#ABA59D` 32.4% · `#614E4C` 24.9% · `#B5A299` 18.3% · `#6C4A42` 10.9% · `#84695F` 7.9% · `#AA2E35` 5.6%

![Dark theme palette](colorgram/docs/images/palettes/e714f49ca02c7c4b7999701e9b1f4c71-dark.png)

## Third-party notices

JPEG support bundles libjpeg-turbo. Its license and required notices are included in the NuGet package under `licenses/`.
