using StbImageSharp;

namespace ContentPackageBuilder;

internal sealed class TextureOptimizer
{
    private const double TargetRootMeanSquareError = 3.0;
    private const double MaximumRootMeanSquareError = 4.5;
    private const double BackgroundLevel = 128.0;

    private static readonly int[] ColorCandidates = [32, 64, 96, 160, 255];

    internal byte[]? TryOptimize(string sourcePath, out double error)
    {
        error = double.MaxValue;

        var decoded = ImageResult.FromMemory(File.ReadAllBytes(sourcePath), ColorComponents.RedGreenBlueAlpha);

        if (decoded is null)
        {
            return null;
        }

        byte[]? fallback = null;
        var fallbackError = double.MaxValue;

        foreach (var colors in ColorCandidates)
        {
            var encoded = Encode(decoded, colors, out var attemptError);

            if (encoded is null)
            {
                continue;
            }

            if (attemptError <= TargetRootMeanSquareError)
            {
                error = attemptError;
                return encoded;
            }

            if (attemptError >= fallbackError)
            {
                continue;
            }

            fallback = encoded;
            fallbackError = attemptError;
        }

        error = fallbackError;
        return fallbackError <= MaximumRootMeanSquareError ? fallback : null;
    }

    private static byte[]? Encode(ImageResult decoded, int colors, out double error)
    {
        error = double.MaxValue;

        var indices = PaletteQuantizer.Quantize(decoded.Data, colors, out var paletteRgb, out var paletteAlpha);
        var encoded = PngPaletteEncoder.Encode(decoded.Width, decoded.Height, indices, paletteRgb, paletteAlpha);
        var restored = ImageResult.FromMemory(encoded, ColorComponents.RedGreenBlueAlpha);

        if (restored is null || restored.Data.Length != decoded.Data.Length)
        {
            return null;
        }

        error = CalculateError(decoded.Data, restored.Data);
        return encoded;
    }

    private static double CalculateError(byte[] source, byte[] target)
    {
        var total = 0.0;

        for (var offset = 0; offset < source.Length; offset += 4)
        {
            total += SquaredDistance(source, target, offset);
        }

        return Math.Sqrt(total / (source.Length / 4 * 3));
    }

    private static double SquaredDistance(byte[] source, byte[] target, int offset)
    {
        var sourceAlpha = source[offset + 3] / 255.0;
        var targetAlpha = target[offset + 3] / 255.0;
        var red = Blend(source[offset], sourceAlpha) - Blend(target[offset], targetAlpha);
        var green = Blend(source[offset + 1], sourceAlpha) - Blend(target[offset + 1], targetAlpha);
        var blue = Blend(source[offset + 2], sourceAlpha) - Blend(target[offset + 2], targetAlpha);
        return (red * red) + (green * green) + (blue * blue);
    }

    private static double Blend(byte channel, double alpha) => (channel * alpha) + (BackgroundLevel * (1.0 - alpha));
}
