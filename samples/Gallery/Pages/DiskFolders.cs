// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>The folders and files of this computer. A folder is read on another thread, and only when somebody opens it.</summary>
internal static class DiskFolders
{
    private static readonly EnumerationOptions s_all = new() { IgnoreInaccessible = false, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };

    public static Visual Create() => Create(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        OperatingSystem.IsWindows() ? DriveInfo.GetDrives().Where(static drive => drive.DriveType == DriveType.Fixed).Select(static drive => drive.Name) : null);

    /// <summary>The website gives the example a home folder and a single root, whatever computer takes the picture.</summary>
    internal static Visual Create(string home, IEnumerable<string>? drives)
    {
        var disk = new BindableList<Node> { new("Home", home, IsFolder: true, 0, null) };
        if (drives is null)
        {
            disk.Add(new Node("Computer", "/", IsFolder: true, 0, null));
        }
        else
        {
            disk.AddRange([.. drives.Select(static path => new Node(path, path, IsFolder: true, 0, null))]);
        }

        return new DataGrid<Node, string>(disk, static node => node.Path, static node => node.Children)
        {
            Name = "Disk",
            SelectionMode = SelectionMode.Several,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 300,
            Columns =
            {
                new TextColumn<Node>("Name", static node => node.Name) { Width = Track.Share(1).Min(180), Icon = static node => node.IsFolder ? Icons.Folder : Icons.File, Shown = VisibleText.Of },
                new NumberColumn<Node, double>("Size", static node => node.Size / 1000d) { Width = Track.Fixed(120), Format = "N1", Unit = "kB", HasValue = static node => !node.IsFolder },
                new TextColumn<Node>("Changed", static node => node.Changed?.ToString("g", CultureInfo.CurrentCulture)) { Width = Track.Fixed(150), Priority = 1, Order = static (a, b) => Nullable.Compare(a.Changed, b.Changed) },
            },
        };
    }

    private static Task<IReadOnlyList<Node>> ReadAsync(string path, CancellationToken cancellationToken) => Task.Run<IReadOnlyList<Node>>(() =>
    {
        var nodes = new List<Node>();
        foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos("*", s_all))
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A link can lead back to a folder around it.
            var isFolder = entry is DirectoryInfo && entry.LinkTarget is null;
            nodes.Add(new Node(entry.Name, entry.FullName, isFolder, entry is FileInfo { Exists: true } file ? file.Length : 0, entry.LastWriteTime));
        }

        nodes.Sort(static (a, b) => a.IsFolder != b.IsFolder ? b.IsFolder.CompareTo(a.IsFolder) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return nodes;
    }, cancellationToken);

    private sealed record Node(string Name, string Path, bool IsFolder, long Size, DateTime? Changed)
    {
        public LazyItems<Node>? Children { get; } = IsFolder ? new LazyItems<Node>(token => ReadAsync(Path, token)) : null;
    }
}
