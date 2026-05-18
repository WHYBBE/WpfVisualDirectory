using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VisualDirectory.Algorithms;
using VisualDirectory.Models;
using VisualDirectory.Services;
using Microsoft.Win32;

namespace VisualDirectory;

public partial class MainWindow : Window
{
    private FolderItem? _root;
    private FolderItem? _current;
    private readonly Stack<FolderItem> _navStack = new();
    private CancellationTokenSource? _cts;

    private static readonly (string Name, Color Base)[] Palettes =
    [
        ("Ocean", Color.FromRgb(79, 195, 247)),
        ("Sunset", Color.FromRgb(255, 112, 67)),
        ("Forest", Color.FromRgb(102, 187, 106)),
        ("Violet", Color.FromRgb(149, 117, 205)),
        ("Amber", Color.FromRgb(255, 179, 0)),
        ("Rose", Color.FromRgb(236, 64, 122)),
        ("Teal", Color.FromRgb(38, 166, 154)),
        ("Slate", Color.FromRgb(96, 125, 139)),
    ];

    public MainWindow()
    {
        InitializeComponent();
        Treemap.NodeClicked += OnNodeClicked;
        Treemap.NodeHovered += OnNodeHovered;
        SizeChanged += (_, _) => RenderCurrent();

        foreach (var p in Palettes)
            PaletteCombo.Items.Add(p.Name);
        PaletteCombo.SelectedIndex = 0;

        ThemeCombo.SelectedIndex = 0;

        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && Directory.Exists(args[1]))
        {
            LoadFolder(args[1]);
        }
    }

    private void SelectFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select a folder to visualize"
        };

        if (dialog.ShowDialog() == true)
        {
            LoadFolder(dialog.FolderName);
        }
    }

    private void RefreshClick(object sender, RoutedEventArgs e)
    {
        if (_current?.FullPath is { } path)
        {
            LoadFolder(path);
        }
    }

    private async void LoadFolder(string path)
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        StatusText.Text = "Scanning...";
        RefreshBtn.IsEnabled = false;

        try
        {
            var progress = new Progress<double>(_ => { });
            var item = await Task.Run(() => FolderScanner.Scan(path, progress, ct), ct);

            _root = item;
            _current = item;
            _navStack.Clear();

            Dispatcher.Invoke(() =>
            {
                RenderCurrent();
                UpdateBreadcrumb();
                StatusText.Text = "Ready";
                TotalInfo.Text = $"Total: {FolderScanner.FormatSize(item.Size)} | {item.Children.Count} items";
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            StatusText.Text = $"Error: {ex.Message}";
        }
        finally
        {
            RefreshBtn.IsEnabled = true;
        }
    }

    private void RenderCurrent()
    {
        if (_current == null) return;

        var w = Treemap.ActualWidth > 0 ? Treemap.ActualWidth : RenderSize.Width - 40;
        var h = Treemap.ActualHeight > 0 ? Treemap.ActualHeight : RenderSize.Height - 40;

        if (w <= 0 || h <= 0) return;

        var rect = new Rect(4, 4, w - 8, h - 8);
        var visibleChildren = _current.Children.Where(c => c.Size > 0).ToList();

        var nodes = SquarifiedTreemap.Layout(visibleChildren, rect, SelectedPaletteBase);
        Treemap.Nodes = nodes;
    }

    private Color SelectedPaletteBase => PaletteCombo.SelectedIndex >= 0
        ? Palettes[PaletteCombo.SelectedIndex].Base
        : Palettes[0].Base;

    private void PaletteChanged(object sender, SelectionChangedEventArgs e)
    {
        RenderCurrent();
    }

    private void ThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ThemeCombo.SelectedItem is ComboBoxItem selectedItem)
        {
            Application.Current.ThemeMode = selectedItem.Content.ToString() switch
            {
                "Light" => ThemeMode.Light,
                "Dark" => ThemeMode.Dark,
                _ => ThemeMode.System
            };
            Treemap.InvalidateVisual();
        }
    }

    private void UpdateBreadcrumb()
    {
        BreadcrumbPanel.Children.Clear();

        if (_root == null) return;

        var segments = new List<(string Name, FolderItem Item)>();
        segments.Add((_root.Name, _root));

        if (_current != null && _current != _root)
        {
            BuildBreadcrumbPath(_root, _current, segments);
        }

        for (var i = 0; i < segments.Count; i++)
        {
            if (i > 0)
            {
                var sep = new TextBlock
                {
                    Text = " \u203A ",
                    Style = (Style)FindResource("BodyTextBlockStyle"),
                    Foreground = (Brush)FindResource("TextFillColorSecondaryBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                BreadcrumbPanel.Children.Add(sep);
            }

            var isLast = i == segments.Count - 1;
            var btn = new Button
            {
                Content = segments[i].Name,
                Tag = segments[i].Item,
                Padding = new Thickness(6, 2, 6, 2),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontWeight = isLast ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isLast
                    ? (Brush)FindResource("TextFillColorPrimaryBrush")
                    : (Brush)FindResource("AccentTextFillColorPrimaryBrush")
            };
            btn.Click += BreadcrumbClick;
            BreadcrumbPanel.Children.Add(btn);
        }
    }

    private bool BuildBreadcrumbPath(FolderItem current, FolderItem target, List<(string, FolderItem)> path)
    {
        if (ReferenceEquals(current, target)) return true;

        foreach (var child in current.Children.Where(c => c.IsDirectory))
        {
            path.Add((child.Name, child));
            if (BuildBreadcrumbPath(child, target, path)) return true;
            path.RemoveAt(path.Count - 1);
        }

        return false;
    }

    private void BreadcrumbClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: FolderItem item })
        {
            NavigateTo(item);
        }
    }

    private void OnNodeClicked(TreemapNode node)
    {
        if (!node.IsDirectory) return;

        var target = FindFolderItem(_root, node.FullPath);
        if (target is { Children.Count: > 0 })
        {
            if (_current != null) _navStack.Push(_current);
            _current = target;
            RenderCurrent();
            UpdateBreadcrumb();
            TotalInfo.Text = $"Total: {FolderScanner.FormatSize(target.Size)} | {target.Children.Count} items";
        }
    }

    private static FolderItem? FindFolderItem(FolderItem? root, string fullPath)
    {
        if (root == null) return null;
        if (root.FullPath == fullPath) return root;

        foreach (var child in root.Children)
        {
            if (!child.IsDirectory) continue;
            if (child.FullPath == fullPath) return child;
            var found = FindFolderItem(child, fullPath);
            if (found != null) return found;
        }

        return null;
    }

    private void NavigateTo(FolderItem item)
    {
        _current = item;
        _navStack.Clear();
        RenderCurrent();
        UpdateBreadcrumb();
        TotalInfo.Text = $"Total: {FolderScanner.FormatSize(item.Size)} | {item.Children.Count} items";
    }

    private void OnNodeHovered(TreemapNode? node)
    {
        if (node == null)
        {
            HoverInfo.Text = "";
            return;
        }

        var type = node.IsDirectory ? "Folder" : "File";
        var percent = _current?.Size > 0 ? (double)node.Size / _current.Size * 100 : 0;
        HoverInfo.Text = $"{type}: {node.Name}  |  {FolderScanner.FormatSize(node.Size)}  |  {percent:F1}%";
    }

    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Back && _navStack.Count > 0)
        {
            _current = _navStack.Pop();
            RenderCurrent();
            UpdateBreadcrumb();
            if (_current != null)
                TotalInfo.Text = $"Total: {FolderScanner.FormatSize(_current.Size)} | {_current.Children.Count} items";
        }
        base.OnKeyDown(e);
    }
}
