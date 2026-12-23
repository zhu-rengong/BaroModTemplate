using System.Runtime.InteropServices;

namespace ContentPackageBuilder;

internal static class PaletteQuantizer
{
    private const int MaximumColors = 256;
    private const int ColorChannels = 4;

    private static readonly ChannelComparer[] Comparers =
    [
        new(0),
        new(1),
        new(2),
        new(3),
    ];

    internal static byte[] Quantize(byte[] rgba, int maxColors, out byte[] paletteRgb, out byte[] paletteAlpha)
    {
        var histogram = BuildHistogram(rgba);
        var points = CreatePoints(histogram);
        var boxes = Split(points, Math.Clamp(maxColors, 2, MaximumColors));
        var palette = CreatePalette(points, boxes);
        AssignIndices(points, palette);

        paletteRgb = new byte[palette.Length * 3];
        paletteAlpha = new byte[palette.Length];

        for (var i = 0; i < palette.Length; i++)
        {
            paletteRgb[(i * 3) + 0] = palette[i].Red;
            paletteRgb[(i * 3) + 1] = palette[i].Green;
            paletteRgb[(i * 3) + 2] = palette[i].Blue;
            paletteAlpha[i] = palette[i].Alpha;
        }

        return CreateIndices(rgba, points);
    }

    private static Dictionary<uint, int> BuildHistogram(byte[] rgba)
    {
        var histogram = new Dictionary<uint, int>(rgba.Length / 8);

        for (var i = 0; i < rgba.Length; i += ColorChannels)
        {
            var alpha = rgba[i + 3];

            if (alpha is 0)
            {
                continue;
            }

            var key = Pack(rgba[i], rgba[i + 1], rgba[i + 2], alpha);
            CollectionsMarshal.GetValueRefOrAddDefault(histogram, key, out _)++;
        }

        return histogram;
    }

    private static ColorPoint[] CreatePoints(Dictionary<uint, int> histogram)
    {
        var points = new ColorPoint[histogram.Count];
        var index = 0;

        foreach (var (key, weight) in histogram)
        {
            points[index++] = ColorPoint.Create(key, weight);
        }

        return points;
    }

    private static List<Box> Split(ColorPoint[] points, int maxColors)
    {
        var boxes = new List<Box>(maxColors);
        var queue = new PriorityQueue<Box, double>();

        if (points.Length == 0)
        {
            return boxes;
        }

        var root = CreateBox(points, 0, points.Length);
        boxes.Add(root);
        queue.Enqueue(root, -root.Error);

        while (boxes.Count < maxColors - 1 && queue.TryDequeue(out var box, out _))
        {
            if (box.Count < 2 || box.Error <= 0)
            {
                continue;
            }

            var channel = WidestChannel(box);
            var split = SplitIndex(points, box, channel);
            boxes.Remove(box);

            var left = CreateBox(points, box.Start, split - box.Start);
            var right = CreateBox(points, split, box.Start + box.Count - split);
            boxes.Add(left);
            boxes.Add(right);
            queue.Enqueue(left, -left.Error);
            queue.Enqueue(right, -right.Error);
        }

        return boxes;
    }

    private static int WidestChannel(Box box)
    {
        var channel = 0;
        var range = box.Range(0);

        for (var candidate = 1; candidate < ColorChannels; candidate++)
        {
            var candidateRange = box.Range(candidate);

            if (candidateRange <= range)
            {
                continue;
            }

            channel = candidate;
            range = candidateRange;
        }

        return channel;
    }

    private static int SplitIndex(ColorPoint[] points, Box box, int channel)
    {
        Array.Sort(points, box.Start, box.Count, Comparers[channel]);

        var target = box.Weight / 2.0;
        var accumulated = 0.0;
        var split = box.Start + 1;

        for (var i = box.Start; i < box.Start + box.Count; i++)
        {
            accumulated += points[i].Weight;

            if (accumulated < target)
            {
                continue;
            }

            split = i + 1;
            break;
        }

        return Math.Clamp(split, box.Start + 1, box.Start + box.Count - 1);
    }

    private static Box CreateBox(ColorPoint[] points, int start, int count)
    {
        var box = new Box(start, count);

        for (var i = start; i < start + count; i++)
        {
            var point = points[i];
            var weight = point.Weight;
            box.Weight += weight;
            box.SumRed += point.Red * weight;
            box.SumGreen += point.Green * weight;
            box.SumBlue += point.Blue * weight;
            box.SumAlpha += point.Alpha * weight;
            box.SumSquares += weight * ((point.Red * point.Red) + (point.Green * point.Green) + (point.Blue * point.Blue) + (point.Alpha * point.Alpha));
            box.MinRed = Math.Min(box.MinRed, point.Red);
            box.MinGreen = Math.Min(box.MinGreen, point.Green);
            box.MinBlue = Math.Min(box.MinBlue, point.Blue);
            box.MinAlpha = Math.Min(box.MinAlpha, point.Alpha);
            box.MaxRed = Math.Max(box.MaxRed, point.Red);
            box.MaxGreen = Math.Max(box.MaxGreen, point.Green);
            box.MaxBlue = Math.Max(box.MaxBlue, point.Blue);
            box.MaxAlpha = Math.Max(box.MaxAlpha, point.Alpha);
        }

        return box;
    }

    private static PalettePoint[] CreatePalette(ColorPoint[] points, List<Box> boxes)
    {
        var palette = new PalettePoint[boxes.Count + 1];
        palette[0] = new PalettePoint(0, 0, 0, 0);

        for (var i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];

            if (box.Weight <= 0 || box.SumAlpha <= 0)
            {
                continue;
            }

            var red = ToByte(box.SumRed * 255.0 / box.SumAlpha);
            var green = ToByte(box.SumGreen * 255.0 / box.SumAlpha);
            var blue = ToByte(box.SumBlue * 255.0 / box.SumAlpha);
            var alpha = ToByte(box.SumAlpha / box.Weight);
            palette[i + 1] = new PalettePoint(red, green, blue, alpha);
        }

        return palette;
    }

    private static void AssignIndices(ColorPoint[] points, PalettePoint[] palette)
    {
        for (var i = 0; i < points.Length; i++)
        {
            var point = points[i];
            var best = 1;
            var bestDistance = double.MaxValue;

            for (var candidate = 1; candidate < palette.Length; candidate++)
            {
                var red = point.Red - palette[candidate].PremultipliedRed;
                var green = point.Green - palette[candidate].PremultipliedGreen;
                var blue = point.Blue - palette[candidate].PremultipliedBlue;
                var alpha = point.Alpha - palette[candidate].Alpha;
                var distance = (red * red) + (green * green) + (blue * blue) + (alpha * alpha);

                if (distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                best = candidate;
            }

            point.Index = (byte)best;
            points[i] = point;
        }
    }

    private static byte[] CreateIndices(byte[] rgba, ColorPoint[] points)
    {
        var lookup = new Dictionary<uint, byte>(points.Length);

        foreach (var point in points)
        {
            lookup[point.Key] = point.Index;
        }

        var indices = new byte[rgba.Length / ColorChannels];

        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            var offset = pixel * ColorChannels;
            var alpha = rgba[offset + 3];

            if (alpha is 0)
            {
                continue;
            }

            indices[pixel] = lookup[Pack(rgba[offset], rgba[offset + 1], rgba[offset + 2], alpha)];
        }

        return indices;
    }

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value), 0.0, 255.0);

    private static uint Pack(byte red, byte green, byte blue, byte alpha) =>
        ((uint)red << 24) | ((uint)green << 16) | ((uint)blue << 8) | alpha;

    private readonly record struct PalettePoint(byte Red, byte Green, byte Blue, byte Alpha)
    {
        internal double PremultipliedRed => Red * Alpha / 255.0;

        internal double PremultipliedGreen => Green * Alpha / 255.0;

        internal double PremultipliedBlue => Blue * Alpha / 255.0;
    }

    private struct ColorPoint
    {
        internal uint Key;
        internal double Red;
        internal double Green;
        internal double Blue;
        internal double Alpha;
        internal int Weight;
        internal byte Index;

        internal static ColorPoint Create(uint key, int weight)
        {
            var red = (byte)(key >> 24);
            var green = (byte)(key >> 16);
            var blue = (byte)(key >> 8);
            var alpha = (byte)key;
            var alphaFactor = alpha / 255.0;

            return new ColorPoint
            {
                Key = key,
                Red = red * alphaFactor,
                Green = green * alphaFactor,
                Blue = blue * alphaFactor,
                Alpha = alpha,
                Weight = weight,
            };
        }
    }

    private sealed class Box(int start, int count)
    {
        internal int Start { get; } = start;

        internal int Count { get; } = count;

        internal double Weight;

        internal double SumRed;

        internal double SumGreen;

        internal double SumBlue;

        internal double SumAlpha;

        internal double SumSquares;

        internal double MinRed = double.MaxValue;

        internal double MinGreen = double.MaxValue;

        internal double MinBlue = double.MaxValue;

        internal double MinAlpha = double.MaxValue;

        internal double MaxRed = double.MinValue;

        internal double MaxGreen = double.MinValue;

        internal double MaxBlue = double.MinValue;

        internal double MaxAlpha = double.MinValue;

        internal double Error => Weight <= 0
            ? 0
            : SumSquares - (((SumRed * SumRed) + (SumGreen * SumGreen) + (SumBlue * SumBlue) + (SumAlpha * SumAlpha)) / Weight);

        internal double Range(int channel) => channel switch
        {
            0 => MaxRed - MinRed,
            1 => MaxGreen - MinGreen,
            2 => MaxBlue - MinBlue,
            _ => MaxAlpha - MinAlpha,
        };
    }

    private sealed class ChannelComparer(int channel) : IComparer<ColorPoint>
    {
        public int Compare(ColorPoint x, ColorPoint y) => channel switch
        {
            0 => x.Red.CompareTo(y.Red),
            1 => x.Green.CompareTo(y.Green),
            2 => x.Blue.CompareTo(y.Blue),
            _ => x.Alpha.CompareTo(y.Alpha),
        };
    }
}
