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
    private readonly Func<FolderPane> _getPane;
    private bool _isFollowing;

    /// <summary>Initializes a new instance of the <see cref="FolderTree"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="getPane">Gets the pane whose folder the tree follows.</param>
    /// <param name="open">Opens a folder, and says whether in a new tab.</param>
    public FolderTree(FilesContext context, Func<FolderPane> getPane, Action<Folder, bool> open)
    {
        var session = context.Session;
        (_session, _getPane) = (session, getPane);
        Tree = new TreeView<Folder, long>(session.Places, static folder => folder.Id, static folder => folder.Children, item => new HStack(
            Drawing.ForFolder(context, () => item.Value, 17),
            new TextBlock(() => VisibleText.Of(item.Value.Name)) { MaxLines = 1, Trimming = TextTrimming.End }) { Spacing = 8 })
        {
            Name = "Folders",
            ItemText = static folder => VisibleText.Of(folder.Name),
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Tree.Bind.ItemFilter.BindTo(new Computed<Func<Folder, bool>?>(() => session.Options.ShowsHidden ? null : static folder => !folder.IsHidden));
        Tree.OnSelectionChanged(_ =>
        {
            if (!_isFollowing && Tree.Selection.Keys is { Count: 1 } && Tree.TryGetCurrent(out var folder) && Tree.Selection.Contains(folder.Id))
            {
                open(folder, false);
            }
        });
        Tree.OnActivatedApart(e => open(e.Value, true));

        // The first place is open from the start, so that nobody begins with a single line.
        new Follower<Folder?>(() => session.Places.Count > 0 ? session.Places[0] : null, place =>
        {
            if (place is not null)
            {
                Tree.Expanded.Add(place.Id);
            }
        }).StartWith(session);
        new Follower<HashSet<Folder>>(GetOpen, session.SetOpen).StartWith(session);
        new Follower<Folder?>(() => getPane().Current, Follow).StartWith(session);
    }

    /// <summary>Gets the tree.</summary>
    public TreeView<Folder, long> Tree { get; }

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
            if (!await Tree.RevealAsync(path) && _getPane().OpenFolder == folder)
            {
                Tree.Selection.Clear();
            }
        }
        finally
        {
            _isFollowing = _getPane().OpenFolder != folder;
        }
    }
}
