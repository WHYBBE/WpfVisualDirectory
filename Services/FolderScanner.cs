using System.Collections.Concurrent;
using VisualDirectory.Models;

namespace VisualDirectory.Services;

public static class FolderScanner
{
    private const int MaxDepth = 1;

    public static FolderItem Scan(string path, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var dirInfo = new DirectoryInfo(path);
        var item = ScanDirectory(dirInfo, ct, 0);

        progress?.Report(1.0);
        return item;
    }

    private static FolderItem ScanDirectory(DirectoryInfo dir, CancellationToken ct, int depth)
    {
        var item = new FolderItem
        {
            Name = dir.Name,
            FullPath = dir.FullName,
            IsDirectory = true
        };

        try
        {
            DirectoryInfo[] subDirs;
            try
            {
                subDirs = dir.EnumerateDirectories().ToArray();
            }
            catch (UnauthorizedAccessException) { return item; }
            catch (DirectoryNotFoundException) { return item; }

            var children = new ConcurrentBag<FolderItem>();
            var childSize = 0L;

            if (depth < MaxDepth && subDirs.Length > 1)
            {
                var parallelOptions = new ParallelOptions
                {
                    CancellationToken = ct,
                    MaxDegreeOfParallelism = Environment.ProcessorCount
                };

                Parallel.ForEach(subDirs, parallelOptions, subDir =>
                {
                    try
                    {
                        ct.ThrowIfCancellationRequested();
                        if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;

                        var child = ScanDirectory(subDir, ct, depth + 1);
                        children.Add(child);
                        Interlocked.Add(ref childSize, child.Size);
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (DirectoryNotFoundException) { }
                    catch (OperationCanceledException) { throw; }
                });
            }
            else
            {
                foreach (var subDir in subDirs)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;

                        var child = ScanDirectory(subDir, ct, depth + 1);
                        children.Add(child);
                        childSize += child.Size;
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (DirectoryNotFoundException) { }
                }
            }

            try
            {
                foreach (var file in dir.EnumerateFiles())
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        var fileSize = file.Length;
                        children.Add(new FolderItem
                        {
                            Name = file.Name,
                            FullPath = file.FullName,
                            Size = fileSize,
                            IsDirectory = false
                        });
                        childSize += fileSize;
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (FileNotFoundException) { }
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (DirectoryNotFoundException) { }

            var childList = children.ToList();
            item = item with { Children = childList, Size = childSize };
        }
        catch (UnauthorizedAccessException) { }
        catch (DirectoryNotFoundException) { }
        catch (OperationCanceledException) { throw; }

        return item;
    }

    public static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var size = (double)bytes;
        var unit = 0;

        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.##} {units[unit]}";
    }
}
