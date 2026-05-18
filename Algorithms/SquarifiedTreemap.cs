using System.Windows;
using System.Windows.Media;
using VisualDirectory.Models;

namespace VisualDirectory.Algorithms;

public static class SquarifiedTreemap
{
    private const int MaxDepth = 3;
    private const double MinSideForRecurse = 30;

    public static List<TreemapNode> Layout(IReadOnlyList<FolderItem> items, Rect bounds, Color baseColor)
    {
        if (items.Count == 0) return [];

        var totalSize = items.Sum(i => (double)i.Size);
        if (totalSize <= 0) return [];

        var sorted = items.OrderByDescending(i => i.Size).ToList();
        var colorPalette = GeneratePalette(baseColor, sorted.Count);

        return LayoutRecursive(sorted, bounds, colorPalette, 0, null);
    }

    private static List<TreemapNode> LayoutRecursive(List<FolderItem> items, Rect bounds, List<Color> palette, int depth, TreemapNode? parent)
    {
        if (items.Count == 0) return [];

        var totalSize = items.Sum(i => (double)i.Size);
        if (totalSize <= 0) return [];

        var sorted = items.OrderByDescending(i => i.Size).ToList();
        var normalized = sorted.Select(i => (double)i.Size / totalSize * bounds.Width * bounds.Height).ToList();

        var results = new List<TreemapNode>();
        var remaining = new List<double>(normalized);
        var remainingItems = new List<FolderItem>(sorted);
        var currentBounds = bounds;

        var colorIndex = 0;

        while (remaining.Count > 0)
        {
            var isVertical = currentBounds.Width >= currentBounds.Height;
            var side = isVertical ? currentBounds.Height : currentBounds.Width;

            if (side <= 0) break;

            var row = new List<double>();
            var rowItems = new List<FolderItem>();
            var rowIndices = new List<int>();

            var bestAspect = double.MaxValue;

            for (var i = 0; i < remaining.Count; i++)
            {
                var testRow = new List<double>(row) { remaining[i] };
                var aspect = WorstAspect(testRow, side);
                if (aspect <= bestAspect)
                {
                    row.Add(remaining[i]);
                    rowItems.Add(remainingItems[i]);
                    rowIndices.Add(i);
                    bestAspect = aspect;
                }
                else
                {
                    break;
                }
            }

            var rowSum = row.Sum();
            if (rowSum <= 0) break;

            var rowLength = rowSum / side;

            var offset = 0.0;
            for (var i = 0; i < row.Count; i++)
            {
                var itemLength = row[i] / rowLength;
                if (itemLength <= 0) continue;

                double rx, ry, rw, rh;
                if (isVertical)
                {
                    rx = currentBounds.X;
                    ry = currentBounds.Y + offset;
                    rw = rowLength;
                    rh = itemLength;
                }
                else
                {
                    rx = currentBounds.X + offset;
                    ry = currentBounds.Y;
                    rw = itemLength;
                    rh = rowLength;
                }

                if (rw <= 0 || rh <= 0) continue;

                var item = rowItems[i];
                var color = palette[colorIndex % palette.Count];
                colorIndex++;

                var node = new TreemapNode
                {
                    Name = item.Name,
                    FullPath = item.FullPath,
                    Size = item.Size,
                    IsDirectory = item.IsDirectory,
                    Rect = new Rect(rx, ry, rw, rh),
                    Color = color,
                    Depth = depth,
                    Parent = parent
                };

                if (item.IsDirectory && item.Children.Count > 0
                    && depth < MaxDepth
                    && rw >= MinSideForRecurse && rh >= MinSideForRecurse)
                {
                    var pad = Math.Min(4, Math.Min(rw, rh) * 0.04);
                    var headerH = Math.Min(20, rh * 0.25);
                    var innerBounds = new Rect(rx + pad, ry + headerH, rw - pad * 2, rh - headerH - pad);

                    if (innerBounds.Width > 8 && innerBounds.Height > 8)
                    {
                        var childPalette = GeneratePalette(color, item.Children.Count);
                        var childNodes = LayoutRecursive(
                            item.Children.Where(c => c.Size > 0).ToList(),
                            innerBounds,
                            childPalette,
                            depth + 1,
                            node);
                        node = node with { Children = childNodes };
                    }
                }

                results.Add(node);
                offset += itemLength;
            }

            for (var i = rowIndices.Count - 1; i >= 0; i--)
            {
                remaining.RemoveAt(rowIndices[i]);
                remainingItems.RemoveAt(rowIndices[i]);
            }

            var newW = currentBounds.Width - (isVertical ? rowLength : 0);
            var newH = currentBounds.Height - (isVertical ? 0 : rowLength);
            if (newW <= 0 || newH <= 0) break;

            if (isVertical)
            {
                currentBounds = new Rect(currentBounds.X + rowLength, currentBounds.Y, newW, newH);
            }
            else
            {
                currentBounds = new Rect(currentBounds.X, currentBounds.Y + rowLength, newW, newH);
            }
        }

        return results;
    }

    private static double WorstAspect(List<double> row, double side)
    {
        if (row.Count == 0 || side <= 0) return double.MaxValue;

        var rowSum = row.Sum();
        var rowLength = rowSum / side;

        if (rowLength <= 0) return double.MaxValue;

        var worst = 0.0;
        foreach (var area in row)
        {
            var itemLength = area / rowLength;
            var aspect = Math.Max(rowLength / Math.Max(itemLength, 0.001), itemLength / Math.Max(rowLength, 0.001));
            worst = Math.Max(worst, aspect);
        }

        return worst;
    }

    private static List<Color> GeneratePalette(Color baseColor, int count)
    {
        var colors = new List<Color>();
        var hue = RgbToHsv(baseColor.R, baseColor.G, baseColor.B);

        for (var i = 0; i < count; i++)
        {
            var h = (hue.H + i * 47) % 360;
            var s = 0.55 + (i % 3) * 0.1;
            var v = 0.70 + (i % 4) * 0.06;
            colors.Add(HsvToRgb(h, Math.Min(s, 0.80), Math.Min(v, 0.92)));
        }

        return colors;
    }

    private static (double H, double S, double V) RgbToHsv(byte r, byte g, byte b)
    {
        var rf = r / 255.0;
        var gf = g / 255.0;
        var bf = b / 255.0;

        var max = Math.Max(rf, Math.Max(gf, bf));
        var min = Math.Min(rf, Math.Min(gf, bf));
        var delta = max - min;

        double h;
        if (delta == 0) h = 0;
        else if (max == rf) h = 60 * (((gf - bf) / delta) % 6);
        else if (max == gf) h = 60 * (((bf - rf) / delta) + 2);
        else h = 60 * (((rf - gf) / delta) + 4);

        if (h < 0) h += 360;

        var s = max == 0 ? 0 : delta / max;
        return (h, s, max);
    }

    private static Color HsvToRgb(double h, double s, double v)
    {
        var c = v * s;
        var x = c * (1 - Math.Abs((h / 60) % 2 - 1));
        var m = v - c;

        double rf, gf, bf;
        if (h < 60) { rf = c; gf = x; bf = 0; }
        else if (h < 120) { rf = x; gf = c; bf = 0; }
        else if (h < 180) { rf = 0; gf = c; bf = x; }
        else if (h < 240) { rf = 0; gf = x; bf = c; }
        else if (h < 300) { rf = x; gf = 0; bf = c; }
        else { rf = c; gf = 0; bf = x; }

        return Color.FromRgb(
            (byte)Math.Round((rf + m) * 255),
            (byte)Math.Round((gf + m) * 255),
            (byte)Math.Round((bf + m) * 255)
        );
    }
}
