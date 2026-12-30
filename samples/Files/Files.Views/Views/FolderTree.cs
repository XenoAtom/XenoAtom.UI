// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>The tree of the folders. It follows the open folder, and opens the one that somebody selects.</summary>
internal sealed class FolderTree
{
    private readonly FilesSession _session;
    private bool _isFollowing;

    public FolderTree(FilesSession session, Action chosen)
    {
        _session = session;
        Tree = new TreeView<Folder, long>(session.Places, static folder => folder.Id, static folder => folder.Children)
        {
            Name = "Folders",
            ItemText = static folder => folder.Name,
            ItemIcon = GetIcon,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Tree.Bind.ItemFilter.BindTo(new Computed<Func<Folder, bool>?>(() => session.View.Filter.ShowsHidden ? null : static folder => !folder.IsHidden));
        Tree.OnSelectionChanged(_ =>
        {
            if (!_isFollowing && Tree.Selection.Keys is { Count: 1 } && Tree.TryGetCurrent(out var folder) && Tree.Selection.Contains(folder.Id))
            {
                session.Open(folder);
                chosen();
            }
        });
        // The first place is open from the start, so that nobody begins with a single line.
        _ = new Follower<Folder?>(() => session.Places.Count > 0 ? session.Places[0] : null, place =>
        {
            if (place is not null)
            {
                Tree.Expanded.Add(place.Id);
            }
        }).Start();
        _ = new Follower<HashSet<Folder>>(GetOpen, session.SetOpen).Start();
        _ = new Follower<Folder?>(() => session.Current, Follow).Start();
    }

    public TreeView<Folder, long> Tree { get; }

    /// <summary>Gets the icon of a folder.</summary>
    public static IconData GetIcon(Folder folder) => folder.Place switch
    {
        PlaceKind.Home => Icons.Home,
        PlaceKind.Disk => Icons.Storage,
        _ => folder.IsLink ? Icons.Link : Icons.Folder,
    };

    /// <summary>Gets the folders that are open where somebody can see them.</summary>
    private HashSet<Folder> GetOpen()
    {
        var open = new HashSet<Folder>();
        Add(_session.Places);
        return open;

        void Add(BindableList<Folder> folders)
        {
            foreach (var folder in folders)
            {
                if (Tree.Expanded.Contains(folder.Id))
                {
                    open.Add(folder);
                    Add(folder.Children.Items);
                }
            }
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Follow(Folder? folder)
    {
        if (folder is null || (Tree.TryGetCurrent(out var current) && current == folder && Tree.Selection.Contains(folder.Id)))
        {
            return;
        }

        var path = new List<long>();
        for (var part = folder; part is not null; part = part.Parent)
        {
            path.Insert(0, part.Id);
        }

        _isFollowing = true;
        try
        {
            // Another one can be open before the disk has answered. Then the last one wins.
            if (!await Tree.RevealAsync(path) && _session.Current == folder)
            {
                Tree.Selection.Clear();
            }
        }
        finally
        {
            _isFollowing = _session.Current != folder;
        }
    }
}
