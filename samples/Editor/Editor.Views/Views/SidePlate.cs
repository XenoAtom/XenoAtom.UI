// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Files.Model;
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
        NewFile = new Command("New file", () => _ = CreateAsync(isFolder: false)) { Icon = Icons.FilePlus, Gesture = KeyGesture.Primary(Key.N, KeyModifiers.Alt), CanExecute = () => context.Session.Folder is not null };
        NewFolder = new Command("New folder", () => _ = CreateAsync(isFolder: true)) { Icon = Icons.FolderPlus, CanExecute = NewFile.CanExecute };
        var more = new Button(new Icon(Icons.MoreVertical)) { Name = "Options of the tree", Kind = ButtonKind.Quiet };
        var menu = new Menu(
            new MenuItem(NewFile),
            new MenuItem(NewFolder),
            new MenuSeparator(),
            new MenuItem(close),
            new MenuItem(refresh),
            new MenuSeparator(),
            new MenuItem(new Command("Show ignored files", () => context.Session.Folder!.ShowsIgnored ^= true) { CheckedWhen = () => context.Session.Folder?.ShowsIgnored == true }));
        more.Click(() => menu.Open(more));
        Visual = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Top(new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new InsetsF64(8, 8, 6, 6) }.Right(more.Margin(new InsetsF64(4, 0, 0, 0))).Center(Filter))
            .Center(new ComputedVisual(Build) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
        Visual.Watch(GetOpenFolders, ways => context.Session.Folder?.Watch(ways)).Watch(() => (context.Session.Folder, getActive()?.Path), state => Follow(state.Path));
    }

    /// <summary>Gets the command that creates a file in the folder where somebody is.</summary>
    public Command NewFile { get; }

    /// <summary>Gets the command that creates a folder there.</summary>
    public Command NewFolder { get; }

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

        var tree = Tree = new TreeView<TreeNode, string>(folder.Items, static node => node.Way, static node => node.Children)
        {
            ItemContent = (item, _) => CreateRow(item),
            Name = "Files",
            ItemText = node => IsChanged(node) ? $"{VisibleText.Of(node.Name)}, {UIStrings.Of(_context.Window.Content!).TabIsNotSaved}" : VisibleText.Of(node.Name),
            ItemActions = [new("New file", Icons.Plus, node => CreateAsync(isFolder: false, node)) { ShownWhen = static node => node.IsFolder }],
            Expanded = Expanded,
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => folder.Error is { } error ? VisibleText.OfLines(error) : (Filter.Term.Length > 0 ? $"No open folder has a file with “{VisibleText.Of(Filter.Term, 100)}”" : "This folder is empty")) { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, Margin = new InsetsF64(12) },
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
        tree.Rename = new TreeRename<TreeNode>(static node => node.Name, Rename)
        {
            Validate = static (_, name) => FileNames.Check(name),

            // The ending says what a file is, so it stays unless somebody wants another one.
            GetSelected = static (node, name) => !node.IsFolder && name.LastIndexOf('.') is > 0 and var end ? end : name.Length,
        };
        var rename = new Command("Rename", () => { tree.BeginRename(); }) { Icon = Icons.Edit, Gesture = new KeyGesture(Key.F2), CanExecute = HasNode };
        var delete = new Command("Move to trash", () =>
        {
            if (tree.TryGetCurrent(out var node))
            {
                _ = _context.Session.MoveToTrashAsync(GetPath(folder, node));
            }
        }) { Icon = Icons.Trash, Gesture = OperatingSystem.IsMacOS() ? KeyGesture.Primary(Key.Backspace) : new KeyGesture(Key.Delete), CanExecute = HasNode };
        var copy = new Command("Copy the path", () =>
        {
            if (tree.TryGetCurrent(out var node) && _context.Application.Clipboard is { } clipboard)
            {
                _ = clipboard.SetTextAsync(GetPath(folder, node));
            }
        }) { Icon = Icons.Copy, CanExecute = HasNode };
        var show = new Command("Show in the system", async () =>
        {
            if (tree.TryGetCurrent(out var node) && (_context.Application.Launcher is not { } launcher || !await launcher.ShowInFolderAsync(new FileGrant(GetPath(folder, node)))))
            {
                _context.Say("The system does not show it.");
            }
        }) { Icon = Icons.External, CanExecute = () => folder.Disk.IsOfComputer && HasNode() };
        tree.Commands.Add(delete);
        tree.ContextMenu(() => HasNode()
            ? new Menu(new MenuItem(NewFile), new MenuItem(NewFolder), new MenuSeparator(), new MenuItem(copy), new MenuItem(show), new MenuSeparator(), new MenuItem(rename), new MenuItem(delete) { IsDanger = true })
            : new Menu(new MenuItem(NewFile), new MenuItem(NewFolder)));
        return tree;

        bool HasNode() => tree.TryGetCurrent(out _);
    }

    private static string GetPath(WorkFolder folder, TreeNode node) => folder.GetPath(node.Way.TrimEnd('/'));

    /// <summary>Asks for a name and creates a file or a folder.</summary>
    /// <param name="isFolder">Whether it is a folder.</param>
    /// <param name="place">The folder for it, or <see langword="null"/> for the one of the tree where somebody is.</param>
    private async Task CreateAsync(bool isFolder, TreeNode? place = null)
    {
        if (_context.Session.Folder is not { } folder)
        {
            return;
        }

        var way = place is not null ? place.Way : Tree is { } tree && tree.TryGetCurrent(out var node) ? node.IsFolder ? node.Way : node.Parent?.Way ?? "" : "";
        var name = await NameDialog.AskAsync(
            _context,
            $"New {(isFolder ? "folder" : "file")} in {VisibleText.Of(way.Length > 0 ? way.TrimEnd('/') : folder.Name)}",
            "Create",
            isFolder ? "A name, or several folders such as views/start" : "A name with its ending. Folders before it are made, too, such as views/Start.cs",
            "",
            NameDialog.CheckWay);
        if (name is not null && folder == _context.Session.Folder && await _context.Session.CreateAsync(way, name.TrimEnd('/'), isFolder) is { } created)
        {
            if (isFolder)
            {
                await RevealAsync(created);
            }
            else
            {
                _open(folder.GetPath(created), true);
            }
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void Rename(TreeNode node, string name)
    {
        if (_context.Session.Folder is not { } folder || name == node.Name)
        {
            return;
        }

        // A folder that is open stays open, and so does all in it.
        var (from, to) = (node.Way, $"{node.Parent?.Way}{name}{(node.IsFolder ? "/" : "")}");
        var opened = Expanded.Keys.Where(way => way.StartsWith(from, StringComparison.Ordinal) && node.IsFolder).ToArray();
        foreach (var way in opened)
        {
            Expanded.Add(to + way[from.Length..]);
        }

        var isDone = await _context.Session.RenameAsync(GetPath(folder, node), name);
        foreach (var way in opened)
        {
            Expanded.Remove(isDone ? way : to + way[from.Length..]);
        }

        // The tree goes to the open file by itself.
        if (isDone && !(_getActive()?.Path is { } path && folder.GetWay(path) == to))
        {
            await RevealAsync(to);
        }
    }

    private HStack CreateRow(State<TreeNode> item)
    {
        var sign = new ZStack(
            new If(() => item.Value.IsFolder, () => Drawing.ForFolder(_context, () => Expanded.Contains(item.Value.Way), () => item.Value.IsIgnored ? ThemeColor.InkOff : ThemeColor.InkFaint), () => Drawing.ForKind(_context, () => item.Value.Kind)));
        var name = new TextBlock(() => VisibleText.Of(item.Value.Name)) { MaxLines = 1, Trimming = TextTrimming.End }.Color(() => item.Value.IsIgnored ? ThemeColor.InkFaint : ThemeColor.Ink);
        var change = Drawing.ForChange(_context).VerticalAlignment(VerticalAlignment.Center);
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
