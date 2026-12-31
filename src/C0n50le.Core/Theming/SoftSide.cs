namespace C0n50le.Core.Theming;

/// <summary>
/// The blurred left side of a background, behind the home's logo and description: the same picture, small and blurred,
/// solid on the left and gone towards the right. Shown over the sharp picture at the same size, it reads as dark glass.
/// </summary>
public static class SoftSide
{
    /// <summary>The picture is worked on at this width; drawn full screen, that alone already softens it.</summary>
    public const int Width = 480;

    /// <summary>Where the blur starts to go and where it is gone, as fractions of the part of the picture on screen.</summary>
    public const double SolidUntil = 0.36, GoneAt = 0.74;

    private const int Radius = 5, Passes = 3;

    /// <summary>Blurs BGRA pixels in place and gives them the fading alpha (premultiplied, as WriteableBitmap wants).</summary>
    /// <param name="screenAspect">Width over height of the screen: a wider picture is cut at the sides, and the fade follows what is seen.</param>
    public static void Apply(byte[] pixels, int width, int height, double screenAspect)
    {
        if (width <= 0 || height <= 0 || pixels.Length != width * height * 4) throw new ArgumentException("Wrong pixel size.", nameof(pixels));
        var line = new byte[Math.Max(width, height) * 4];
        for (var pass = 0; pass < Passes; pass++)
        {
            for (var y = 0; y < height; y++) BlurLine(pixels, y * width * 4, 4, width, line);
            for (var x = 0; x < width; x++) BlurLine(pixels, x * 4, width * 4, height, line);
        }
        for (var x = 0; x < width; x++)
        {
            var alpha = Strength(OnScreen((x + 0.5) / width, (double)width / height, screenAspect));
            for (var i = x * 4; i < pixels.Length; i += width * 4)
            {
                pixels[i] = (byte)Math.Round(pixels[i] * alpha);
                pixels[i + 1] = (byte)Math.Round(pixels[i + 1] * alpha);
                pixels[i + 2] = (byte)Math.Round(pixels[i + 2] * alpha);
                pixels[i + 3] = (byte)Math.Round(255 * alpha);
            }
        }
    }

    /// <summary>From a place across the picture to one across the screen, when the picture fills it from the centre.</summary>
    public static double OnScreen(double across, double pictureAspect, double screenAspect) =>
        screenAspect > 0 && pictureAspect > screenAspect ? 0.5 + (across - 0.5) * pictureAspect / screenAspect : across;

    /// <summary>1 where the blur covers the picture, 0 where it is gone, with no visible start or end in between.</summary>
    public static double Strength(double across)
    {
        var t = Math.Clamp((GoneAt - across) / (GoneAt - SolidUntil), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>A moving average along a row or a column; the edge pixels repeat past the edges.</summary>
    private static void BlurLine(byte[] pixels, int start, int step, int count, byte[] line)
    {
        const int window = Radius * 2 + 1;
        for (var channel = 0; channel < 3; channel++)
        {
            for (var i = 0; i < count; i++) line[i] = pixels[start + i * step + channel];
            var sum = 0;
            for (var i = -Radius; i <= Radius; i++) sum += line[Math.Clamp(i, 0, count - 1)];
            for (var i = 0; i < count; i++)
            {
                pixels[start + i * step + channel] = (byte)((sum + window / 2) / window);
                sum += line[Math.Min(i + Radius + 1, count - 1)] - line[Math.Max(i - Radius, 0)];
            }
        }
    }
}
