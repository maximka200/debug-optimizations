namespace JPEG.Benchmarks.Benchmarks;

using System;
using BenchmarkDotNet.Attributes;
using Images;

[MemoryDiagnoser]
public class PixelBenchmark
{
    private Pixel[] newPixels = null!;
    private PixelNonOptimum[] oldPixels = null!;

    [Params(1000000)]
    public int Count;

    [GlobalSetup]
    public void Setup()
    {
        newPixels = new Pixel[Count];
        oldPixels = new PixelNonOptimum[Count];

        var rnd = new Random(42);

        for (var i = 0; i < Count; i++)
        {
            var r = rnd.NextDouble() * 255;
            var g = rnd.NextDouble() * 255;
            var b = rnd.NextDouble() * 255;
            
            newPixels[i] = new Pixel(r, g, b, PixelFormat.RGB);
            
            oldPixels[i] = new PixelNonOptimum(r, g, b, PixelFormat.RGB);
        }
    }

    [Benchmark(Baseline = true)]
    public double AccessPixelNonOptimumProperties()
    {
        double sum = 0;
        foreach (var p in oldPixels)
        {
            sum += p.R + p.G + p.B + p.Y + p.Cb + p.Cr;
        }
        return sum;
    }

    [Benchmark]
    public double AccessPixelProperties()
    {
        double sum = 0;
        foreach (var p in newPixels)
        {
            sum += p.R + p.G + p.B + p.Y + p.Cb + p.Cr;
        }
        return sum;
    }
}