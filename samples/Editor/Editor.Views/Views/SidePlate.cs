// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Files.Views;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Editor.Views;

/// <summary>The files of the open folder, as a tree with a field above it that filters it.</summary>
internal sealed class SidePlate
{
    private readonly EditorContext _context;
    private readonly Func<OpenText?> _getActive;
    private readonly Action<string, bool> _open;
    private int _following;

    /// <summary>Initializes a new instance of the <see cref="SidePlate"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="getActive">Gets the text in which the keys work.</param>
    /// <param name="open">Opens a file by its path, and says whether it stays open.</param>
    public SidePlate(EditorContext context, Func<OpenText?> getActive, Action<string, bool> open)
    {
        (_context, _getActive, _open) = (context, getActive, open);
        Filter = new SearchBox { Name = "Filter files", Placeholder = "Filter files", HorizontalAlignment = HorizontalAlignment.Stretch };
        var refresh = new Command("Read the folder again", () => context.Session.Folder?.Refresh()) { Icon = Icons.Sync };
        var close = new Command("Close all folders", () => Expanded.Clear()) { Icon = Icons.Collapse };
        var more = new Button(new Icon(Icons.MoreVertical)) { Name = "Options of the tree", Kind = ButtonKind.Quiet };
        var menu = new Menu(
            new MenuItem(close),
            new MenuItem(refresh),
            new MenuSeparator(),
            new MenuItem(new Command("Show ignored files", () => context.Session.Folder!.ShowsIgnored ^= true) { CheckedWhen = () => context.Session.Folder?.ShowsIgnored == true }));
        more.Click(() => menu.Open(more));
        Visual = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Top(new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(8, 8, 6, 6) }.Right(more.Margin(new InsetsF64(4, 0, 0, 0))).Center(Filter))
            .Center(new ComputedVisual(Build) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
        _ = new Follower<string[]>(GetOpenFolders, ways => context.Session.Folder?.Watch(ways)).Start();
        _ = new Follower<(WorkFolder? Folder, string? Path)>(() => (context.Session.Folder, getActive()?.Path), state => Follow(state.Path)).Start();
    }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Gets the field that filters the tree.</summary>
    public SearchBox Filter { get; }

    /// <summary>Gets the tree, or <see langword="null"/> without a folder.</summary>
    public TreeView<TreeNode, string>? Tree { get; private set; }

    /// <summary>Gets the ways of the open folders.</summary>
    public ItemSelection<string> Expanded { get; } = new(StringComparer.Ordinal);

    /// <summary>Goes to a file or a folder in the tree.</summary>
    /// <param name="way">Its way.</param>
    /// <returns>Whether it is there.</returns>
    public Task<bool> RevealAsync(string way)
    {
        var path = new List<string>();
        for (var end = way.IndexOf('/'); end >= 0 && end < way.Length - 1; end = way.IndexOf('/', end + 1))
        {
            path.Add(way[..(end + 1)]);
        }

        path.Add(way);
        return Tree?.RevealAsync(path) ?? Task.FromResult(false);
    }

    private Visual? Build()
    {
        Tree = null;
        if (_context.Session.Folder is not { } folder)
        {
            return null;
        }

        var tree = Tree = new TreeView<TreeNode, string>(folder.Items, static node => node.Way, static node => node.Children, CreateRow)
        {
            Name = "Files",
            ItemText = static node => node.Name,
            Expanded = Expanded,
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => folder.Error ?? (Filter.Term.Length > 0 ? $"No open folder has a file with “{Filter.Term}”" : "This folder is empty")) { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, Margin = new InsetsF64(12) },
        };
        tree.Bind.ItemFilter.BindTo(new Computed<Func<TreeNode, bool>?>(() => Filter.Term is { Length: > 0 } term ? node => HasMatch(node, term) : null));
        tree.OnSelectionChanged(_ =>
        {
            if (_following == 0 && tree.Selection.Keys is { Count: 1 } && tree.TryGetCurrent(out var node) && !node.IsFolder && tree.Selection.Contains(node.Way))
            {
                _open(folder.GetPath(node.Way), false);
            }
        });
        tree.OnActivated(e =>
        {
            if (!e.Value.IsFolder)
            {
                _open(folder.GetPath(e.Value.Way), true);
            }
        });
        return tree;
    }

    private HStack CreateRow(State<TreeNode> item)
    {
        var sign = new ZStack(
            new If(() => item.Value.IsFolder, () => Drawing.ForFolder(_context, () => Expanded.Contains(item.Value.Way), () => item.Value.IsIgnored ? ThemeColor.InkOff : ThemeColor.InkFaint), () => Drawing.ForKind(_context, () => item.Value.Kind)));
        var name = new TextBlock(() => item.Value.Name) { MaxLines = 1, Trimming = TextTrimming.End }.Color(() => item.Value.IsIgnored ? ThemeColor.InkFaint : ThemeColor.Ink);
        var change = new Drawing(_context, new SizeF64(7, 7), static (draw, place) => draw.Fill(place, place.Width / 2, ThemeColor.Signal)) { VerticalAlignment = VerticalAlignment.Center };
        return new HStack(sign, name, change.IsVisible(() => IsChanged(item.Value))) { Spacing = 8 };
    }

    private bool IsChanged(TreeNode node) => !node.IsFolder && _context.Session.Folder is { } folder && _context.Session.Find(folder.GetPath(node.Way)) is { IsChanged: true };

    /// <summary>A folder stays when something in it fits, as far as it was read.</summary>
    private static bool HasMatch(TreeNode node, string term)
    {
        if (node.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))
        {
            return true;
        }

        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase))
            {
                return true;
            }
        }

        if (node.Children is { IsLoaded: true } children)
        {
            foreach (var child in children.Items)
            {
                if (HasMatch(child, term))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Gets the folders that are open where somebody can see them.</summary>
    private string[] GetOpenFolders()
    {
        var open = new List<string>();
        if (_context.Session.Folder is { } folder)
        {
            Add(folder.Items);
        }

        return [.. open];

        void Add(BindableList<TreeNode> nodes)
        {
            foreach (var node in nodes)
            {
                if (node.Children is { } children && Expanded.Contains(node.Way))
                {
                    open.Add(node.Way);
                    Add(children.Items);
                }
            }
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Follow(string? path)
    {
        if (_context.Session.Folder is not { } folder || Tree is not { } tree)
        {
            return;
        }

        await folder.Loading;
        if (path is null || folder.GetWay(path) is not { } way)
        {
            _following++;
            tree.Selection.Clear();
            _following--;
            return;
        }

        if (tree.Selection.Contains(way))
        {
            return;
        }

        _following++;
        try
        {
            // Another one can be open before the disk has answered. Then the last one wins.
            if (!await RevealAsync(way) && _getActive()?.Path == path)
            {
                tree.Selection.Clear();
            }
        }
        finally
        {
            _following--;
        }
    }
}
