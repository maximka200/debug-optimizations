using System;
using System.Drawing;

namespace JPEG.Images;

public class Matrix
{
    private readonly Pixel[] _pixels;
    public Span<Pixel> PixelsSpan => _pixels.AsSpan();
    public int Height { get; }
    public int Width { get; }

    public Pixel this[int x, int y]
    {
        get => _pixels[x * Height + y];
        set => _pixels[x * Height + y] = value;
    }

    public Matrix(int height, int width)
    {
        Height = height;
        Width = width;

        _pixels = new Pixel[height * width];
        var span = _pixels.AsSpan();
        var pixel = new Pixel(0, 0, 0, PixelFormat.RGB);

        for (int i = 0; i < span.Length; i++)
            span[i] = pixel;
    }

    public static explicit operator Matrix(Bitmap bmp)
    {
        var height = bmp.Height - bmp.Height % 8;
        var width = bmp.Width - bmp.Width % 8;
        var matrix = new Matrix(height, width);

        var span = matrix._pixels.AsSpan();

        for (var j = 0; j < height; j++)
        {
            for (var i = 0; i < width; i++)
            {
                var pixel = bmp.GetPixel(i, j);
                span[j * height + i] = new Pixel(pixel.R, pixel.G, pixel.B, PixelFormat.RGB);
            }
        }

        return matrix;
    }

    public static explicit operator Bitmap(Matrix matrix)
    {
        var bmp = new Bitmap(matrix.Width, matrix.Height);
        var span = matrix._pixels.AsSpan();

        for (var j = 0; j < bmp.Height; j++)
        {
            for (var i = 0; i < bmp.Width; i++)
            {
                var pixel = span[j * matrix.Height + i];
                bmp.SetPixel(i, j, Color.FromArgb(ToByte(pixel.R), ToByte(pixel.G), ToByte(pixel.B)));
            }
        }

        return bmp;
    }

    public static int ToByte(double d)
    {
        var val = (int)d;
        if (val > byte.MaxValue) return byte.MaxValue;
        if (val < byte.MinValue) return byte.MinValue;
        return val;
    }
}