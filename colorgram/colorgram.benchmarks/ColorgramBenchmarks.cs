using BenchmarkDotNet.Attributes;
using Colorgram;

namespace Colorgram.Benchmarks;

/// <summary>End-to-end palette extraction on a synthetic image with many distinct colors.</summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 20)]
public class ExtractionBenchmarks
{
    private Rgb24[] _pixels = null!;

    [Params(256, 1024)]
    public int Size { get; set; }

    [Params(5, 12)]
    public int ColorCount { get; set; }

    [GlobalSetup]
    public void Setup() => _pixels = SyntheticImage.Create(Size, Size);

    [Benchmark]
    public ColorHistogram BuildHistogram() => ColorHistogram.Create(_pixels);

    [Benchmark]
    public ExtractedColor[] Extract() => ColorExtractor.Extract(
        _pixels,
        new ColorExtractionOptions { ColorCount = ColorCount });

    [Benchmark]
    public int ExtractToSpan()
    {
        Span<ExtractedColor> destination = stackalloc ExtractedColor[ColorCount];
        return ColorExtractor.Extract(
            _pixels,
            destination,
            new ColorExtractionOptions { ColorCount = ColorCount });
    }
}

/// <summary>Cost of the individual color-space operations.</summary>
[MemoryDiagnoser]
public class ColorMathBenchmarks
{
    private readonly Rgb24 _rgb = new(37, 152, 213);
    private readonly LabColor _lab = LabColor.FromRgb24(new Rgb24(37, 152, 213));
    private readonly LabColor _otherLab = LabColor.FromRgb24(new Rgb24(200, 40, 90));

    [Benchmark]
    public int QuantizeToRgb5() => Rgb5.FromRgb24(_rgb).Packed;

    [Benchmark]
    public LabColor RgbToLab() => LabColor.FromRgb24(_rgb);

    [Benchmark]
    public Rgb24 LabToRgb() => _lab.ToRgb24();

    [Benchmark]
    public float DeltaE76() => _lab.DeltaE76(_otherLab);

    [Benchmark]
    public float DeltaE2000() => _lab.DeltaE2000(_otherLab);
}

/// <summary>Exercises sparse/dense histograms, filtering, merging and the one-cluster fast path.</summary>
[MemoryDiagnoser]
[ShortRunJob]
public class ExtractionWorkloadBenchmarks
{
    private Rgb24[] _pixels = null!;
    private byte[] _bytes = null!;
    private ExtractedColor[] _destination = null!;
    private ColorExtractionOptions _options;

    [Params("Uniform", "Dense", "Filtered", "Merge", "Single")]
    public string Workload { get; set; } = "";

    [GlobalSetup]
    public void Setup()
    {
        _pixels = new Rgb24[32768];
        for (int i = 0; i < _pixels.Length; i++)
        {
            _pixels[i] = Workload switch
            {
                "Uniform" => new Rgb24(123, 45, 67),
                "Filtered" => i % 2 == 0 ? Rgb24.White : Rgb24.Black,
                _ => Rgb5.FromPacked((ushort)i).ToRgb24(),
            };
        }

        _bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(_pixels.AsSpan()).ToArray();
        _options = new ColorExtractionOptions
        {
            ColorCount = Workload == "Single" ? 1 : Workload == "Merge" ? 64 : 12,
            MergeThreshold = Workload == "Merge" ? 20 : 0,
            IgnoreWhite = Workload == "Filtered",
            IgnoreBlack = Workload == "Filtered",
        };
        _destination = new ExtractedColor[_options.ColorCount];
    }

    [Benchmark]
    public int ExtractToSpan() => ColorExtractor.Extract(_pixels, _destination, _options);

    [Benchmark]
    public int ExtractBytesToSpan() => ColorExtractor.Extract(_bytes, _destination, _options);
}

/// <summary>Isolates cluster merging from histogram construction and k-means.</summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 8, iterationCount: 20)]
public class MergeBenchmarks
{
    private Colorgram.Internal.ColorCluster[] _source = null!;
    private Colorgram.Internal.ColorCluster[] _working = null!;

    [Params(12, 32, 64, 128)]
    public int ClusterCount { get; set; }

    [Params(0f, 10f, 100f)]
    public float Threshold { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _source = new Colorgram.Internal.ColorCluster[ClusterCount];
        _working = new Colorgram.Internal.ColorCluster[ClusterCount];
        for (int i = 0; i < ClusterCount; i++)
        {
            // A deterministic, broadly distributed palette; every run starts from these same Lab values.
            Rgb24 rgb = Rgb5.FromPacked((ushort)((i * 127) & 0x7fff)).ToRgb24();
            _source[i] = new Colorgram.Internal.ColorCluster(
                LabColor.FromRgb24(rgb), rgb, 1 + (i % 11));
        }
    }

    [Benchmark(Baseline = true)]
    public int RecomputeEveryPass()
    {
        _source.AsSpan().CopyTo(_working);
        return ColorExtractor.MergeClustersWithoutCache(_working, Threshold);
    }

    [Benchmark]
    public int CachedDistances()
    {
        _source.AsSpan().CopyTo(_working);
        return ColorExtractor.MergeClusters(_working, Threshold);
    }
}

internal static class SyntheticImage
{
    public static Rgb24[] Create(int width, int height)
    {
        var pixels = new Rgb24[width * height];
        var random = new Random(42);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int region = ((x * 4) / width + (y * 3) / height) % 4;

                var baseColor = region switch
                {
                    0 => new Rgb24(220, 40, 30),
                    1 => new Rgb24(30, 170, 80),
                    2 => new Rgb24(40, 80, 220),
                    _ => new Rgb24(240, 200, 40),
                };

                byte r = Clamp(baseColor.R + ((x * 31 / width) - 15) + random.Next(-6, 7));
                byte g = Clamp(baseColor.G + ((y * 29 / height) - 14) + random.Next(-6, 7));
                byte b = Clamp(baseColor.B + (((x + y) * 17 / (width + height)) - 8) + random.Next(-6, 7));

                pixels[(y * width) + x] = new Rgb24(r, g, b);
            }
        }

        return pixels;
    }

    private static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);
}

[MemoryDiagnoser]
[ShortRunJob]
public class ImageDecodeBenchmarks
{
    private byte[] _image = null!;

    public static IEnumerable<string> ImageNames =>
        ["53093477450839b63e6241a45ccf69c3.jpg", "911ca614a127fdf7b14516afb939e0d4.jpg", "e714f49ca02c7c4b7999701e9b1f4c71.jpg"];

    [ParamsSource(nameof(ImageNames))]
    public string ImageName { get; set; } = "";

    [GlobalSetup]
    public void Setup() => _image = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestImages", ImageName));

    [Benchmark]
    public ExtractedColor[] ColorgramDecodeAndExtract() => ImageColorExtractor.Extract(_image);
}
