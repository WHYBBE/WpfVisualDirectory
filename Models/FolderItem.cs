using System.Windows;
using System.Windows.Media;

namespace VisualDirectory.Models;

public record FolderItem
{
    public string Name { get; init; } = "";
    public string FullPath { get; init; } = "";
    public long Size { get; init; }
    public bool IsDirectory { get; init; }
    public List<FolderItem> Children { get; init; } = [];
}

public record TreemapNode
{
    public string Name { get; init; } = "";
    public string FullPath { get; init; } = "";
    public long Size { get; init; }
    public bool IsDirectory { get; init; }
    public Rect Rect { get; init; }
    public Color Color { get; init; }
    public int Depth { get; init; }
    public TreemapNode? Parent { get; init; }
    public List<TreemapNode> Children { get; init; } = [];
}
