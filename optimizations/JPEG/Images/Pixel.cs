using JPEG.Images;

public struct Pixel
{
    public double R, G, B;
    public double Y, Cb, Cr;

    public Pixel(double y, double cb, double cr, PixelFormat format)
    {
        Y = y; Cb = cb; Cr = cr;
        if (format is not PixelFormat.RGB) return;
        R = (298.082 * Y + 408.583 * Cr) / 256.0 - 222.921;
        G = (298.082 * Y - 100.291 * Cb - 208.120 * Cr) / 256.0 + 135.576;
        B = (298.082 * Y + 516.412 * Cb) / 256.0 - 276.836;
    }
}