using BenchmarkDotNet.Attributes;
using JPEG.Processor;

namespace JPEG.Benchmarks.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 2, iterationCount: 10)]
public class CompressedImageBenchmark
{
    private IJpegProcessor jpegProcessor;
    private static readonly string imagePath = "sample.bmp";
    private static readonly string compressedImagePath = imagePath + ".compressed." + JpegProcessor.CompressionQuality;
    
    [GlobalSetup]
    public void SetUp()
    {
        jpegProcessor = JpegProcessor.Init;
        jpegProcessor.Compress(imagePath, compressedImagePath);
    }
    
    [Benchmark(Baseline = true)]
    public CompressedImage LoadOriginal()
    {
        return CompressedImage.Load(compressedImagePath);
    }
    
    [Benchmark]
    public CompressedImage LoadOptimum()
    {
        return CompressedImage.LoadOptimum(compressedImagePath);
    }
}