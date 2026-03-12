using BenchmarkDotNet.Attributes;
using System.Drawing;
using JPEG.Images;

namespace JPEG.Benchmarks.Benchmarks;

[MemoryDiagnoser]
public class MatrixBenchmark
{
    [Params(256, 512)]
    public int Size;

    private Bitmap bmp = null!;
    private Matrix matrix = null!;
    private MatrixNonOptimum matrixNonOpt = null!;

    [GlobalSetup]
    public void Setup()
    {
        bmp = new Bitmap(Size, Size);

        for (var y = 0; y < Size; y++)
        for (var x = 0; x < Size; x++)
            bmp.SetPixel(x, y, Color.FromArgb(x % 255, y % 255, (x + y) % 255));

        matrix = new Matrix(Size, Size);
        matrixNonOpt = new MatrixNonOptimum(Size, Size);
    }

    [Benchmark(Baseline = true)]
    public MatrixNonOptimum CreateNonOptimized()
    {
        return new MatrixNonOptimum(Size, Size);
    }

    [Benchmark]
    public Matrix CreateOptimized()
    {
        return new Matrix(Size, Size);
    }

    [Benchmark]
    public Matrix BitmapToMatrix()
    {
        return (Matrix)bmp;
    }

    [Benchmark]
    public MatrixNonOptimum BitmapToMatrixNonOpt()
    {
        return (MatrixNonOptimum)bmp;
    }

    [Benchmark]
    public Bitmap MatrixToBitmap()
    {
        return (Bitmap)matrix;
    }

    [Benchmark]
    public Bitmap MatrixNonOptToBitmap()
    {
        return (Bitmap)matrixNonOpt;
    }
}