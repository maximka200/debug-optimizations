using BenchmarkDotNet.Attributes;

namespace JPEG.Benchmarks.Benchmarks;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 2, iterationCount: 5)]
public class HuffmanCodecBenchmark
{
    private byte[] data;

    private byte[] encoded;
    private Dictionary<BitsWithLength, byte> decodeTable;
    private long bitsCount;

    [Params(1024, 8192, 65536)]
    public int DataSize;

    [GlobalSetup]
    public void Setup()
    {
        var rnd = new Random(42);

        data = new byte[DataSize];
        rnd.NextBytes(data);

        encoded = HuffmanCodec.Encode(data, out decodeTable, out bitsCount);
    }

    [Benchmark]
    public byte[] Encode()
    {
        return HuffmanCodec.Encode(data, out _, out _);
    }

    [Benchmark]
    public byte[] Decode()
    {
        return HuffmanCodec.Decode(encoded, decodeTable, bitsCount);
    }
}