using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using JPEG.Images;
using PixelFormat = JPEG.Images.PixelFormat;

namespace JPEG.Processor;

public class JpegProcessor : IJpegProcessor
{
	public static readonly JpegProcessor Init = new JpegProcessor();
	public const int CompressionQuality = 70;
	private const int DCTSize = 8;
	private static readonly ConcurrentDictionary<int, int[,]> QuantizationCache = new();

	private static int[,] GetQuantizationMatrixCached(int quality)
	{
		return QuantizationCache.GetOrAdd(quality, q => GetQuantizationMatrix(q));
	}
	
	public void Compress(string imagePath, string compressedImagePath)
	{
		using var bmp = new Bitmap(imagePath);

		int height = bmp.Height - bmp.Height % 8;
		int width  = bmp.Width  - bmp.Width  % 8;
		var imageMatrix = new Matrix(height, width);

		var rect = new Rectangle(0, 0, width, height);
		var bmpData = bmp.LockBits(rect, ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format24bppRgb);

		unsafe
		{
			byte* ptr = (byte*)bmpData.Scan0;
			int stride = bmpData.Stride;
			
			var span = imageMatrix.PixelsSpan;

			for (int y = 0; y < height; y++)
			{
				byte* row = ptr + y * stride;

				for (int x = 0; x < width; x++)
				{
					byte b = row[x * 3 + 0];
					byte g = row[x * 3 + 1];
					byte r = row[x * 3 + 2];
					
					span[y * width + x] = new Pixel(r, g, b, PixelFormat.RGB);
				}
			}
		}

		bmp.UnlockBits(bmpData);

		var compressionResult = Compress(imageMatrix, CompressionQuality);
		compressionResult.Save(compressedImagePath);
	}

	public void Uncompress(string compressedImagePath, string uncompressedImagePath)
	{
		var compressedImage = CompressedImage.LoadOptimum(compressedImagePath);
		var uncompressedImage = Uncompress(compressedImage);
		var resultBmp = (Bitmap)uncompressedImage;
		resultBmp.Save(uncompressedImagePath, ImageFormat.Bmp);
	}

	private static CompressedImage Compress(Matrix matrix, int quality = 50)
	{
		int blocksY = matrix.Height / DCTSize;
		int blocksX = matrix.Width / DCTSize;
		
		List<byte>[] blocks = new List<byte>[blocksY * blocksX];
		
		Func<Pixel, double> _ySelector = new Func<Pixel, double>(p => p.Y);
		Func<Pixel, double> _cbSelector = new Func<Pixel, double>(p => p.Cb);
		Func<Pixel, double> _crSelector = new Func<Pixel, double>(p => p.Cr);
		
		Parallel.For(0, blocksY, by =>
		{
			for (int bx = 0; bx < blocksX; bx++)
			{
				List<byte> localBytes = new List<byte>();
				
				// _y
				double[,] subMatrix = GetSubMatrix(matrix, by * DCTSize, DCTSize, bx * DCTSize, DCTSize, _ySelector);
				ShiftMatrixValues(subMatrix, -128);
				var channelFreqs = DCT.DCT2D(subMatrix);
				var quantizedFreqs = Quantize(channelFreqs, quality);
				var quantizedBytes = ZigZagScan(quantizedFreqs);
				localBytes.AddRange(quantizedBytes);
				
				// cb
				subMatrix = GetSubMatrix(matrix, by * DCTSize, DCTSize, bx * DCTSize, DCTSize, _cbSelector);
				ShiftMatrixValues(subMatrix, -128);
				channelFreqs = DCT.DCT2D(subMatrix);
				quantizedFreqs = Quantize(channelFreqs, quality);
				quantizedBytes = ZigZagScan(quantizedFreqs);
				localBytes.AddRange(quantizedBytes);
				
				// cr
				subMatrix = GetSubMatrix(matrix, by * DCTSize, DCTSize, bx * DCTSize, DCTSize, _crSelector);
				ShiftMatrixValues(subMatrix, -128);
				channelFreqs = DCT.DCT2D(subMatrix);
				quantizedFreqs = Quantize(channelFreqs, quality);
				quantizedBytes = ZigZagScan(quantizedFreqs);
				localBytes.AddRange(quantizedBytes);
			
				blocks[by * blocksX + bx] = localBytes;
			}
		});
		
		List<byte> allQuantizedBytes = new List<byte>(matrix.Height * matrix.Width * 3);
		foreach (var blockBytes in blocks)
			allQuantizedBytes.AddRange(blockBytes);

		byte[] compressedBytes = HuffmanCodec.Encode(allQuantizedBytes, out var decodeTable, out var bitsCount);

		return new CompressedImage
		{
			Quality = quality,
			CompressedBytes = compressedBytes,
			BitsCount = bitsCount,
			DecodeTable = decodeTable,
			Height = matrix.Height,
			Width = matrix.Width
		};
	}

	private static Matrix Uncompress(CompressedImage image)
	{
		var result = new Matrix(image.Height, image.Width);
		int blocksY = image.Height / DCTSize;
		int blocksX = image.Width / DCTSize;

		byte[] allQuantizedBytes = HuffmanCodec.Decode(image.CompressedBytes, image.DecodeTable, image.BitsCount);

		Parallel.For(0, blocksY, by =>
		{
			for (int bx = 0; bx < blocksX; bx++)
			{
				var _y = new double[DCTSize, DCTSize];
				var cb = new double[DCTSize, DCTSize];
				var cr = new double[DCTSize, DCTSize];

				var channels = new double[][,] { _y, cb, cr };

				for (int c = 0; c < 3; c++)
				{
					var channel = channels[c];

					int blockIndex = (by * blocksX + bx) * 3;
					int byteStart = blockIndex * DCTSize * DCTSize + c * DCTSize * DCTSize;

					var quantizedBytes = new byte[DCTSize * DCTSize];
					Array.Copy(allQuantizedBytes, byteStart, quantizedBytes, 0, quantizedBytes.Length);

					var quantizedFreqs = ZigZagUnScan(quantizedBytes);
					var channelFreqs = DeQuantize(quantizedFreqs, image.Quality);
					DCT.IDCT2D(channelFreqs, channel);
					ShiftMatrixValues(channel, 128);
				}
				
				for (int y = 0; y < DCTSize; y++)
				{
					for (int x = 0; x < DCTSize; x++)
					{
						Span<Pixel> localSpan = result.PixelsSpan;
						int globalY = by * DCTSize + y;
						int globalX = bx * DCTSize + x;
						localSpan[globalY * image.Width + globalX] = new Pixel(_y[y, x], cb[y, x], cr[y, x], PixelFormat.YCbCr);
					}
				}
			}
		});

		return result;
	}
	

	private static void ShiftMatrixValues(double[,] subMatrix, int shiftValue)
	{
		int height = subMatrix.GetLength(0);
		int width = subMatrix.GetLength(1);

		for (int y = 0; y < height; y++)
		for (int x = 0; x < width; x++)
			subMatrix[y, x] += shiftValue;
	}

	private static void SetPixels(Matrix matrix, double[,] a, double[,] b, double[,] c, PixelFormat format,
		int yOffset, int xOffset)
	{
		int height = a.GetLength(0);
		int width = a.GetLength(1);

		for (int y = 0; y < height; y++)
		for (int x = 0; x < width; x++)
			matrix[yOffset + y, xOffset + x] = new Pixel(a[y, x], b[y, x], c[y, x], format);
	}

	private static double[,] GetSubMatrix(Matrix matrix, int yOffset, int yLength, int xOffset, int xLength,
		Func<Pixel, double> componentSelector)
	{
		double[,] result = new double[yLength, xLength];
		for (int j = 0; j < yLength; j++)
		for (int i = 0; i < xLength; i++)
			result[j, i] = componentSelector(matrix[yOffset + j, xOffset + i]);
		return result;
	}
	
	private static IEnumerable<byte> ZigZagScan(byte[,] channelFreqs)
	{
		return new byte[]
		{
			channelFreqs[0, 0], channelFreqs[0, 1], channelFreqs[1, 0], channelFreqs[2, 0], channelFreqs[1, 1],
			channelFreqs[0, 2], channelFreqs[0, 3], channelFreqs[1, 2],
			channelFreqs[2, 1], channelFreqs[3, 0], channelFreqs[4, 0], channelFreqs[3, 1], channelFreqs[2, 2],
			channelFreqs[1, 3], channelFreqs[0, 4], channelFreqs[0, 5],
			channelFreqs[1, 4], channelFreqs[2, 3], channelFreqs[3, 2], channelFreqs[4, 1], channelFreqs[5, 0],
			channelFreqs[6, 0], channelFreqs[5, 1], channelFreqs[4, 2],
			channelFreqs[3, 3], channelFreqs[2, 4], channelFreqs[1, 5], channelFreqs[0, 6], channelFreqs[0, 7],
			channelFreqs[1, 6], channelFreqs[2, 5], channelFreqs[3, 4],
			channelFreqs[4, 3], channelFreqs[5, 2], channelFreqs[6, 1], channelFreqs[7, 0], channelFreqs[7, 1],
			channelFreqs[6, 2], channelFreqs[5, 3], channelFreqs[4, 4],
			channelFreqs[3, 5], channelFreqs[2, 6], channelFreqs[1, 7], channelFreqs[2, 7], channelFreqs[3, 6],
			channelFreqs[4, 5], channelFreqs[5, 4], channelFreqs[6, 3],
			channelFreqs[7, 2], channelFreqs[7, 3], channelFreqs[6, 4], channelFreqs[5, 5], channelFreqs[4, 6],
			channelFreqs[3, 7], channelFreqs[4, 7], channelFreqs[5, 6],
			channelFreqs[6, 5], channelFreqs[7, 4], channelFreqs[7, 5], channelFreqs[6, 6], channelFreqs[5, 7],
			channelFreqs[6, 7], channelFreqs[7, 6], channelFreqs[7, 7]
		};
	}

	private static byte[,] ZigZagUnScan(IReadOnlyList<byte> quantizedBytes)
	{
		return new byte[,]
		{
			{
				quantizedBytes[0], quantizedBytes[1], quantizedBytes[5], quantizedBytes[6], quantizedBytes[14],
				quantizedBytes[15], quantizedBytes[27], quantizedBytes[28]
			},
			{
				quantizedBytes[2], quantizedBytes[4], quantizedBytes[7], quantizedBytes[13], quantizedBytes[16],
				quantizedBytes[26], quantizedBytes[29], quantizedBytes[42]
			},
			{
				quantizedBytes[3], quantizedBytes[8], quantizedBytes[12], quantizedBytes[17], quantizedBytes[25],
				quantizedBytes[30], quantizedBytes[41], quantizedBytes[43]
			},
			{
				quantizedBytes[9], quantizedBytes[11], quantizedBytes[18], quantizedBytes[24], quantizedBytes[31],
				quantizedBytes[40], quantizedBytes[44], quantizedBytes[53]
			},
			{
				quantizedBytes[10], quantizedBytes[19], quantizedBytes[23], quantizedBytes[32], quantizedBytes[39],
				quantizedBytes[45], quantizedBytes[52], quantizedBytes[54]
			},
			{
				quantizedBytes[20], quantizedBytes[22], quantizedBytes[33], quantizedBytes[38], quantizedBytes[46],
				quantizedBytes[51], quantizedBytes[55], quantizedBytes[60]
			},
			{
				quantizedBytes[21], quantizedBytes[34], quantizedBytes[37], quantizedBytes[47], quantizedBytes[50],
				quantizedBytes[56], quantizedBytes[59], quantizedBytes[61]
			},
			{
				quantizedBytes[35], quantizedBytes[36], quantizedBytes[48], quantizedBytes[49], quantizedBytes[57],
				quantizedBytes[58], quantizedBytes[62], quantizedBytes[63]
			}
		};
	}

	private static byte[,] Quantize(double[,] channelFreqs, int quality)
	{
		int height = channelFreqs.GetLength(0);
		int width = channelFreqs.GetLength(1);

		byte[,] result = new byte[height, width];
		int[,] quant = GetQuantizationMatrixCached(quality);

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				result[y, x] = (byte)(channelFreqs[y, x] / quant[y, x]);
			}
		}

		return result;
	}

	private static double[,] DeQuantize(byte[,] quantizedBytes, int quality)
	{
		int height = quantizedBytes.GetLength(0);
		int width = quantizedBytes.GetLength(1);

		var quant = GetQuantizationMatrixCached(quality);

		double[,] result = new double[height, width];

		for (int y = 0; y < width; y++)
		{
			for (int x = 0; x < height; x++)
			{
				result[y, x] = ((sbyte)quantizedBytes[y, x]) * quant[y, x];
			}
		}

		return result;
	}

	private static int[,] GetQuantizationMatrix(int quality)
	{
		if (quality < 1 || quality > 99)
			throw new ArgumentException("quality must be in [1,99] interval");

		int multiplier = quality < 50 ? 5000 / quality : 200 - 2 * quality;

		int[,] result = new int[,]
		{
			{ 16, 11, 10, 16, 24, 40, 51, 61 },
			{ 12, 12, 14, 19, 26, 58, 60, 55 },
			{ 14, 13, 16, 24, 40, 57, 69, 56 },
			{ 14, 17, 22, 29, 51, 87, 80, 62 },
			{ 18, 22, 37, 56, 68, 109, 103, 77 },
			{ 24, 35, 55, 64, 81, 104, 113, 92 },
			{ 49, 64, 78, 87, 103, 121, 120, 101 },
			{ 72, 92, 95, 98, 112, 100, 103, 99 }
		};

		int width = result.GetLength(0);
		int height = result.GetLength(0);
		for (int y = 0; y < width; y++)
		{
			for (int x = 0; x < height; x++)
			{
				result[y, x] = (multiplier * result[y, x] + 50) / 100;
			}
		}

		return result;
	}
	
	public static unsafe Matrix FromBitmap(Bitmap bmp)
	{
		int height = bmp.Height - bmp.Height % 8;
		int width  = bmp.Width  - bmp.Width  % 8;

		var matrix = new Matrix(height, width);

		var rect = new Rectangle(0, 0, width, height);

		var data = bmp.LockBits(
			rect,
			ImageLockMode.ReadOnly,
			System.Drawing.Imaging.PixelFormat.Format24bppRgb);

		try
		{
			byte* ptr = (byte*)data.Scan0;
			int stride = data.Stride;

			for (int y = 0; y < height; y++)
			{
				byte* row = ptr + y * stride;

				for (int x = 0; x < width; x++)
				{
					byte b = row[x * 3 + 0];
					byte g = row[x * 3 + 1];
					byte r = row[x * 3 + 2];

					matrix[y, x] = new Pixel(r, g, b, PixelFormat.RGB);
				}
			}
		}
		finally
		{
			bmp.UnlockBits(data);
		}

		return matrix;
	}
}