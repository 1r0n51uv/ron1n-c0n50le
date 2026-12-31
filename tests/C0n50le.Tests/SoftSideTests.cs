using C0n50le.Core.Theming;

namespace C0n50le.Tests;

public class SoftSideTests
{
    private static byte[] Picture(int width, int height, Func<int, int, byte> value)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var i = (y * width + x) * 4;
                pixels[i] = pixels[i + 1] = pixels[i + 2] = value(x, y);
                pixels[i + 3] = 255;
            }
        return pixels;
    }

    [Fact]
    public void Covers_the_left_and_is_gone_on_the_right()
    {
        var pixels = Picture(160, 90, (_, _) => 200);
        SoftSide.Apply(pixels, 160, 90, 16 / 9.0);
        Assert.Equal([200, 200, 200, 255], pixels[..4]);
        Assert.Equal([0, 0, 0, 0], pixels[^4..]);
        for (var x = 1; x < 160; x++) Assert.True(pixels[x * 4 + 3] <= pixels[x * 4 - 1]);
        // Premultiplied: a colour never above its alpha.
        for (var i = 0; i < pixels.Length; i += 4) Assert.True(pixels[i] <= pixels[i + 3]);
    }

    [Fact]
    public void Blurs_the_details()
    {
        var pixels = Picture(160, 90, (x, y) => (x + y) % 2 == 0 ? (byte)255 : (byte)0);
        SoftSide.Apply(pixels, 160, 90, 16 / 9.0);
        Assert.InRange(pixels[(45 * 160 + 20) * 4], 115, 140);
    }

    [Fact]
    public void The_fade_follows_the_visible_part_of_a_wider_picture()
    {
        Assert.Equal(0, SoftSide.OnScreen(0.25, 32 / 9.0, 16 / 9.0), 6);
        Assert.Equal(1, SoftSide.OnScreen(0.75, 32 / 9.0, 16 / 9.0), 6);
        Assert.Equal(0.3, SoftSide.OnScreen(0.3, 4 / 3.0, 16 / 9.0), 6);
    }

    [Fact]
    public void Rejects_pixels_of_another_size() =>
        Assert.Throws<ArgumentException>(() => SoftSide.Apply(new byte[8], 160, 90, 1.78));
}
