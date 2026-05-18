using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VisualDirectory.Models;
using VisualDirectory.Services;

namespace VisualDirectory.Controls;

public class TreemapControl : FrameworkElement
{
    public static readonly DependencyProperty NodesProperty =
        DependencyProperty.Register(nameof(Nodes), typeof(List<TreemapNode>), typeof(TreemapControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HoveredNodeProperty =
        DependencyProperty.Register(nameof(HoveredNode), typeof(TreemapNode), typeof(TreemapControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public List<TreemapNode>? Nodes
    {
        get => (List<TreemapNode>?)GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public TreemapNode? HoveredNode
    {
        get => (TreemapNode?)GetValue(HoveredNodeProperty);
        set => SetValue(HoveredNodeProperty, value);
    }

    public event Action<TreemapNode>? NodeClicked;
    public event Action<TreemapNode?>? NodeHovered;

    private readonly List<(Rect Rect, TreemapNode Node)> _hitList = [];
    private readonly Pen _borderPen = new(new SolidColorBrush(Color.FromRgb(255, 255, 255)), 1.5);
    private readonly Pen _hoverBorderPen = new(new SolidColorBrush(Color.FromRgb(2, 136, 209)), 3);
    private readonly Pen _innerBorderPen = new(new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)), 0.5);
    private readonly Typeface _typeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private readonly Typeface _typefaceBold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    protected override void OnRender(DrawingContext dc)
    {
        _hitList.Clear();

        var bg = new LinearGradientBrush(
            Color.FromRgb(238, 238, 244),
            Color.FromRgb(245, 245, 250),
            90);
        dc.DrawRectangle(bg, null, new Rect(0, 0, RenderSize.Width, RenderSize.Height));

        if (Nodes == null) return;

        RenderNodes(dc, Nodes, 0);
    }

    private void RenderNodes(DrawingContext dc, List<TreemapNode> nodes, int parentDepth)
    {
        foreach (var node in nodes)
        {
            DrawNode(dc, node);

            if (node.Children.Count > 0)
            {
                RenderNodes(dc, node.Children, node.Depth);
            }
        }
    }

    private void DrawNode(DrawingContext dc, TreemapNode node)
    {
        var rect = node.Rect;
        if (rect.Width < 2 || rect.Height < 2) return;

        _hitList.Add((rect, node));

        var isHovered = IsNodeOrAncestorHovered(node);

        var baseColor = node.Color;
        var color = isHovered
            ? Color.FromRgb(
                (byte)Math.Min(baseColor.R + 40, 255),
                (byte)Math.Min(baseColor.G + 40, 255),
                (byte)Math.Min(baseColor.B + 40, 255))
            : baseColor;

        var hasChildren = node.Children.Count > 0;
        var pen = isHovered ? _hoverBorderPen : (node.Depth == 0 ? _borderPen : _innerBorderPen);

        if (isHovered && node.Depth > 0)
        {
            var glowRect = rect;
            glowRect.Inflate(1, 1);
            dc.DrawRectangle(Brushes.Transparent, new Pen(new SolidColorBrush(Color.FromArgb(40, 2, 136, 209)), 3), glowRect);
        }

        var innerRect = new Rect(rect.X + 0.75, rect.Y + 0.75, rect.Width - 1.5, rect.Height - 1.5);

        if (hasChildren)
        {
            var headerH = Math.Min(20, rect.Height * 0.25);
            var headerRect = new Rect(innerRect.X, innerRect.Y, innerRect.Width, headerH);
            var bodyRect = new Rect(innerRect.X, innerRect.Y + headerH, innerRect.Width, innerRect.Height - headerH);

            var headerGrad = new LinearGradientBrush(
                Color.FromRgb((byte)Math.Min(color.R + 20, 255), (byte)Math.Min(color.G + 20, 255), (byte)Math.Min(color.B + 20, 255)),
                Color.FromRgb((byte)Math.Max(color.R - 10, 0), (byte)Math.Max(color.G - 10, 0), (byte)Math.Max(color.B - 10, 0)),
                90);
            dc.DrawRectangle(headerGrad, pen, innerRect);

            var bodyGrad = new LinearGradientBrush(
                Color.FromRgb((byte)Math.Max(color.R - 30, 0), (byte)Math.Max(color.G - 30, 0), (byte)Math.Max(color.B - 30, 0)),
                Color.FromRgb((byte)Math.Max(color.R - 45, 0), (byte)Math.Max(color.G - 45, 0), (byte)Math.Max(color.B - 45, 0)),
                90);
            dc.DrawRectangle(bodyGrad, null, bodyRect);

            var separatorPen = new Pen(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), 0.5);
            dc.DrawLine(separatorPen, new Point(bodyRect.X, bodyRect.Y), new Point(bodyRect.X + bodyRect.Width, bodyRect.Y));

            if (rect.Width > 40 && headerH > 10)
            {
                var nameText = new FormattedText(
                    node.Name,
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    _typefaceBold,
                    Math.Min(11, headerH * 0.65),
                    Brushes.White,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);
                nameText.MaxTextWidth = rect.Width - 10;
                nameText.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(nameText, new Point(rect.X + 4, rect.Y + 3));
            }
        }
        else
        {
            var gradient = new LinearGradientBrush(
                Color.FromRgb((byte)Math.Min(color.R + 10, 255), (byte)Math.Min(color.G + 10, 255), (byte)Math.Min(color.B + 10, 255)),
                Color.FromRgb((byte)Math.Max(color.R - 25, 0), (byte)Math.Max(color.G - 25, 0), (byte)Math.Max(color.B - 25, 0)),
                90);
            dc.DrawRectangle(gradient, pen, innerRect);

            if (rect.Width > 48 && rect.Height > 28)
            {
                var textPad = 5;
                var maxTextWidth = rect.Width - textPad * 2;
                var maxTextHeight = rect.Height - textPad * 2;

                if (maxTextWidth > 0 && maxTextHeight > 0)
                {
                    var nameText = new FormattedText(
                        node.Name,
                        System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        _typefaceBold,
                        Math.Min(13, maxTextHeight * 0.4),
                        Brushes.White,
                        VisualTreeHelper.GetDpi(this).PixelsPerDip);

                    nameText.MaxTextWidth = maxTextWidth;
                    nameText.Trimming = TextTrimming.CharacterEllipsis;

                    dc.DrawText(nameText, new Point(rect.X + textPad, rect.Y + textPad));

                    if (rect.Height > 48)
                    {
                        var sizeText = new FormattedText(
                            FolderScanner.FormatSize(node.Size),
                            System.Globalization.CultureInfo.CurrentCulture,
                            FlowDirection.LeftToRight,
                            _typeface,
                            Math.Min(11, maxTextHeight * 0.3),
                            new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                            VisualTreeHelper.GetDpi(this).PixelsPerDip);

                        sizeText.MaxTextWidth = maxTextWidth;
                        sizeText.Trimming = TextTrimming.CharacterEllipsis;

                        dc.DrawText(sizeText, new Point(rect.X + textPad, rect.Y + textPad + nameText.Height + 2));
                    }
                }
            }
        }
    }

    private bool IsNodeOrAncestorHovered(TreemapNode node)
    {
        var current = HoveredNode;
        if (current == null) return false;

        if (ReferenceEquals(node, current)) return true;

        var parent = current.Parent;
        while (parent != null)
        {
            if (ReferenceEquals(node, parent)) return true;
            parent = parent.Parent;
        }

        return false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);

        TreemapNode? found = null;
        for (var i = _hitList.Count - 1; i >= 0; i--)
        {
            if (_hitList[i].Rect.Contains(pos))
            {
                found = _hitList[i].Node;
                break;
            }
        }

        if (!ReferenceEquals(found, HoveredNode))
        {
            SetCurrentValue(HoveredNodeProperty, found);
            NodeHovered?.Invoke(found);
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetCurrentValue(HoveredNodeProperty, null);
        NodeHovered?.Invoke(null);
        InvalidateVisual();
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (HoveredNode is { } node && e.ChangedButton == MouseButton.Left)
        {
            NodeClicked?.Invoke(node);
        }
    }
}
