using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;

namespace BetterMusicControl.Core;

/// <summary>
/// Pure image processing used by the artwork cache. These methods only touch
/// the supplied paths and are safe to call on a worker thread.
/// </summary>
public static class CoverImageProcessor
{
    public static Vector4 ExtractAccent(string coverPath, Vector4 fallback)
    {
        if (string.IsNullOrWhiteSpace(coverPath) || !File.Exists(coverPath))
        {
            return fallback;
        }

        try
        {
            using var image = Image.FromFile(coverPath);
            using var bitmap = new Bitmap(image);
            var stepX = Math.Max(1, bitmap.Width / 28);
            var stepY = Math.Max(1, bitmap.Height / 28);
            var weightSum = 0f;
            var colorSum = Vector3.Zero;

            for (var y = 0; y < bitmap.Height; y += stepY)
            {
                for (var x = 0; x < bitmap.Width; x += stepX)
                {
                    var pixel = bitmap.GetPixel(x, y);
                    if (pixel.A < 96)
                    {
                        continue;
                    }

                    var maximum = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B));
                    var minimum = Math.Min(pixel.R, Math.Min(pixel.G, pixel.B));
                    var colorfulness = (maximum - minimum) / 255.0;
                    var luminance = (pixel.R * 0.2126 + pixel.G * 0.7152 + pixel.B * 0.0722) / 255.0;
                    if (luminance < 0.035 || luminance > 0.97)
                    {
                        continue;
                    }

                    var midpoint = Math.Max(0.0, 1.0 - Math.Abs(luminance - 0.52) * 1.35);
                    var weight = (float)(0.12 + colorfulness * 2.25 + midpoint * 0.45);
                    colorSum += new Vector3(pixel.R, pixel.G, pixel.B) / 255f * weight;
                    weightSum += weight;
                }
            }

            if (weightSum < 0.001f)
            {
                return fallback;
            }

            var color = colorSum / weightSum;
            var range = Math.Max(color.X, Math.Max(color.Y, color.Z))
                        - Math.Min(color.X, Math.Min(color.Y, color.Z));
            if (range < 0.09f)
            {
                return fallback;
            }

            var peak = Math.Max(color.X, Math.Max(color.Y, color.Z));
            var scale = peak > 0.75f ? 0.75f / peak : peak < 0.22f ? 0.22f / Math.Max(peak, 0.01f) : 1f;
            return new Vector4(
                Math.Clamp(color.X * scale, 0.05f, 0.85f),
                Math.Clamp(color.Y * scale, 0.05f, 0.85f),
                Math.Clamp(color.Z * scale, 0.05f, 0.85f),
                1f);
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>
    /// Writes a square, blurred PNG. Returns <paramref name="outputPath"/> on
    /// success and an empty string for a missing/corrupt/unsupported image.
    /// </summary>
    public static string BuildBlurredBackdrop(string coverPath, string outputPath, int size = 64, int radius = 4)
    {
        if (string.IsNullOrWhiteSpace(coverPath)
            || !File.Exists(coverPath)
            || string.IsNullOrWhiteSpace(outputPath)
            || size < 8
            || radius < 1)
        {
            return string.Empty;
        }

        var directory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrEmpty(directory))
        {
            return string.Empty;
        }

        var tempPath = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(directory);
            using var source = Image.FromFile(coverPath);
            using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Black);
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                var side = Math.Min(source.Width, source.Height);
                graphics.DrawImage(
                    source,
                    new Rectangle(0, 0, size, size),
                    new Rectangle((source.Width - side) / 2, (source.Height - side) / 2, side, side),
                    GraphicsUnit.Pixel);
            }

            var pixels = new int[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    pixels[y * size + x] = bitmap.GetPixel(x, y).ToArgb();
                }
            }

            pixels = BoxBlur(pixels, size, size, radius);
            pixels = BoxBlur(pixels, size, size, radius);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    bitmap.SetPixel(x, y, Color.FromArgb(pixels[y * size + x]));
                }
            }

            bitmap.Save(tempPath, ImageFormat.Png);
            File.Move(tempPath, outputPath, overwrite: true);
            return outputPath;
        }
        catch
        {
            return string.Empty;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
            }
        }
    }

    public static int[] BoxBlur(int[] source, int width, int height, int radius)
    {
        if (source.Length != width * height || width <= 0 || height <= 0 || radius < 1)
        {
            return source.ToArray();
        }

        var horizontal = new int[source.Length];
        var result = new int[source.Length];
        var count = radius * 2 + 1;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                long alpha = 0, red = 0, green = 0, blue = 0;
                for (var offset = -radius; offset <= radius; offset++)
                {
                    var color = source[y * width + Math.Clamp(x + offset, 0, width - 1)];
                    alpha += (color >> 24) & 0xFF;
                    red += (color >> 16) & 0xFF;
                    green += (color >> 8) & 0xFF;
                    blue += color & 0xFF;
                }

                horizontal[y * width + x] = ((int)(alpha / count) << 24)
                    | ((int)(red / count) << 16)
                    | ((int)(green / count) << 8)
                    | (int)(blue / count);
            }
        }

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                long alpha = 0, red = 0, green = 0, blue = 0;
                for (var offset = -radius; offset <= radius; offset++)
                {
                    var color = horizontal[Math.Clamp(y + offset, 0, height - 1) * width + x];
                    alpha += (color >> 24) & 0xFF;
                    red += (color >> 16) & 0xFF;
                    green += (color >> 8) & 0xFF;
                    blue += color & 0xFF;
                }

                result[y * width + x] = ((int)(alpha / count) << 24)
                    | ((int)(red / count) << 16)
                    | ((int)(green / count) << 8)
                    | (int)(blue / count);
            }
        }

        return result;
    }
}
