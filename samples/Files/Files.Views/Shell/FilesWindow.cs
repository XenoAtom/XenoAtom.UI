// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Files.Model;
using Files.Views;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace Files.Shell;

/// <summary>The window of the app: the folders at the left, the files of one in the middle, and what is in the selected one at the right.</summary>
public sealed class FilesWindow
{
    // In units with texts of 100 %. Below, the preview goes first and then the tree.
    private const double RoomForPreview = 1000;
    private const double RoomForTree = 700;
    private const double RoomForNames = 860;

    private readonly Application _application = Application.Current;
    private readonly FilesSession _session;
    private readonly Window _window;
    private readonly State<Side> _shown = new(Side.None);
    private readonly State<bool> _hidesTree = new(false);
    private readonly State<bool> _hidesPreview = new(false);
    private readonly FilePreview _preview;
    private readonly FileActions _actions;
    private readonly FileGrid _files;
    private readonly FolderTree _tree;
    private readonly SearchBox _search;
    private readonly Breadcrumb<Folder> _way;
    private readonly CommandPalette _palette = new();

    private FilesWindow(IFileSource source)
    {
        var zone = _application.TimeProvider.LocalTimeZone;
        _session = new FilesSession(source, _application.TimeProvider, CultureInfo.CurrentCulture);
        _preview = new FilePreview(source);
        _window = new Window("Files") { Width = 1200, Height = 752, MinSize = new SizeF64(420, 320), PlacementKey = "main", Background = ThemeColor.Chassis };
        var view = _session.View;
        _actions = new FileActions(_session, _window, zone);
        _files = new FileGrid(_session, zone, Open, _actions.Rename) { TryAgain = Refresh };
        _tree = new FolderTree(_session, () => _shown.Value = Side.None);
        _way = new Breadcrumb<Folder>(new Computed<Folder?>(() => _session.Current), static folder => folder.Parent, static folder => folder.Name)
        {
            Name = "Way",
            ItemIcon = static folder => folder.Place is null ? null : FolderTree.GetIcon(folder),
            PathText = static folder => folder.Path,
            GoToPath = _session.GoToAsync,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        _way.OnChosen(e => _session.Open(e.Value));
        _actions.Attach(_files, _tree.Tree, _way);
        _search = new SearchBox { Name = "Search", Placeholder = "Search" }.Width(() => Math.Clamp(_window.Size.Width * .22, 120 * TextScale, 260 * TextScale));
        _search.ResultCount(() => _search.Term.Length > 0 && !view.IsSearching ? view.Items.Count : null);
        _ = new Follower<string>(() => _search.Term, term => view.Filter = view.Filter with { Term = term }).Start();
        _ = new Follower<FileEntry?>(() => view.Selection.Keys.Count == 1 && view.GetSelected() is [var entry] ? entry : null, _preview.Show).Start();
        _ = new Follower<Folder?>(() => _session.Current, _ => _search.Text = "").Start();

        var hasRoomForTree = new Computed<bool>(() => _window.Size.Width >= RoomForTree * TextScale);
        var hasRoomForPreview = new Computed<bool>(() => _window.Size.Width >= RoomForPreview * TextScale);
        var hasTree = new Computed<bool>(() => hasRoomForTree.Value && !_hidesTree.Value);
        var hasPreview = new Computed<bool>(() => hasRoomForPreview.Value && !_hidesPreview.Value);

        // In a small window one side takes the place of the files.
        var side = new Computed<Side>(() => _shown.Value switch
        {
            Side.Tree when !hasRoomForTree.Value => Side.Tree,
            Side.Preview when !hasRoomForPreview.Value => Side.Preview,
            _ => Side.None,
        });
        var showTree = new Command("Show folders", () => Toggle(Side.Tree, hasRoomForTree.Value, _hidesTree)) { Icon = Icons.Sidebar, Gesture = KeyGesture.Primary(Key.B), CheckedWhen = () => hasTree.Value || side.Value == Side.Tree };
        var showPreview = new Command("Show preview", () => Toggle(Side.Preview, hasRoomForPreview.Value, _hidesPreview)) { Icon = Icons.Eye, Gesture = KeyGesture.Primary(Key.P), CheckedWhen = () => hasPreview.Value || side.Value == Side.Preview };
        var bar = CreateMenuBar(showTree, showPreview);

        var tree = new ContentSlot(_tree.Tree);
        var preview = new ContentSlot(PreviewPane.Create(_session, _preview, zone).Margin(new InsetsF64(16, 12)));
        var center = new Splitter(
            new Plate(new ZStack(
                _files.Grid.IsVisible(() => side.Value == Side.None),
                new If(() => side.Value == Side.Tree, tree.Take),
                new If(() => side.Value == Side.Preview, preview.Take))) { Padding = default },
            new If(hasPreview, () => new Plate(preview.Take()) { Padding = default, MinWidth = 180 })) { Share = .72 };
        var body = new DockLayout()
            .Top(new Plate(CreateTop()) { IsQuiet = true, Padding = new InsetsF64(6, 4), Margin = new InsetsF64(0, 0, 0, 3) })
            .Bottom(new Plate(CreateStatus()) { IsQuiet = true, Padding = new InsetsF64(10, 4), Margin = new InsetsF64(0, 3, 0, 0) })
            .Center(new Splitter(new If(hasTree, () => new Plate(tree.Take()) { IsQuiet = true, Padding = default, MinWidth = 140 }), center) { Share = .2 });
        _window.TitleBar = new TitleBar { Icon = new Icon(Icons.Folder), Subtitle = source.Name, Content = bar };
        _window.Content = new FilesContent(body.Margin(new InsetsF64(3, 0, 3, 3)), _session.Dispose);
        _session.Told += text => Toast.Show(_window, text);
        _window.StateChanged += (_, _) => Watch();
        Watch();
        Start();
    }

    internal FilesSession Session => _session;

    internal FileChanges Changes => _actions.Changes;

    internal DataGrid<FileEntry, long> Grid => _files.Grid;

    internal TreeView<Folder, long> Tree => _tree.Tree;

    internal SearchBox Search => _search;

    internal FilePreview Preview => _preview;

    private double TextScale => _application.Theme.TextScale;

    /// <summary>Creates the window.</summary>
    /// <param name="source">Where the files are.</param>
    /// <returns>The window.</returns>
    public static Window Create(IFileSource source) => Create(source, out _);

    internal static Window Create(IFileSource source, out FilesWindow files)
    {
        ArgumentNullException.ThrowIfNull(source);
        files = new FilesWindow(source);
        return files._window;
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private async void Start() => await _session.StartAsync();

    /// <summary>Looks for changes only while somebody can see the window.</summary>
    private void Watch() => _session.IsWatched = (_window.State & (WindowState.Hidden | WindowState.Covered)) == 0;

    private void Refresh() => _session.RefreshAll();

    private void Toggle(Side side, bool hasRoom, State<bool> hides)
    {
        if (hasRoom)
        {
            hides.Value = !hides.Value;
        }
        else
        {
            _shown.Value = _shown.Value == side ? Side.None : side;
        }
    }

    private async void Open(FileEntry entry)
    {
        if (_session.GetFolder(entry) is { } folder)
        {
            _session.Open(folder);
        }
        else if (_session.Source.GetLocalPath(entry.Path) is { } path && _application.Launcher is { } launcher)
        {
            if (!await launcher.OpenAsync(new FileGrant(path)))
            {
                Toast.Show(_window, $"No app opens {entry.Name}.");
            }
        }
        else
        {
            Toast.Show(_window, "This disk is only played, so no other app can open its files.");
        }
    }

    private Visual CreateTop()
    {
        var back = new Command("Back", _session.GoBack) { Icon = Icons.Left, Gesture = new KeyGesture(Key.Left, KeyModifiers.Alt), CanExecute = () => _session.CanGoBack };
        var forward = new Command("Forward", _session.GoForward) { Icon = Icons.Right, Gesture = new KeyGesture(Key.Right, KeyModifiers.Alt), CanExecute = () => _session.CanGoForward };
        var up = new Command("Up", _ => _session.GoUpAsync()) { Icon = Icons.Up, Gesture = new KeyGesture(Key.Up, KeyModifiers.Alt), CanExecute = () => _session.CanGoUp };
        foreach (var command in (Command[])[back, forward, up])
        {
            _window.Commands.Add(command);
        }

        return new DockLayout()
            .Left(new HStack(Button.IconOnly(back).Kind(ButtonKind.Quiet), Button.IconOnly(forward).Kind(ButtonKind.Quiet), Button.IconOnly(up).Kind(ButtonKind.Quiet)) { Spacing = 2, Margin = new InsetsF64(0, 0, 6, 0) })
            .Right(_search.Margin(new InsetsF64(6, 0, 0, 0)))
            .Center(_way);
    }

    private MenuBar CreateMenuBar(Command showTree, Command showPreview)
    {
        var view = _session.View;
        var hidden = new Command("Show hidden files", () => view.Filter = view.Filter with { ShowsHidden = !view.Filter.ShowsHidden }) { Gesture = KeyGesture.Primary(Key.H), CheckedWhen = () => view.Filter.ShowsHidden };
        var refresh = new Command("Read again", Refresh) { Icon = Icons.Sync, Gesture = new KeyGesture(Key.F5) };
        var search = new Command("Search", () => _search.Focus()) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F), Importance = CommandImportance.High };
        var goTo = new Command("Go to a path", () => _way.BeginEdit()) { Gesture = KeyGesture.Primary(Key.L) };
        var menu = new MenuBarItem("View");
        foreach (var command in (Command[])[search, goTo, showTree, showPreview, hidden, refresh])
        {
            _window.Commands.Add(command);
            menu.Menu.Add(new MenuItem(command));
        }

        var bar = new MenuBar(_actions.CreateFileMenu(), _actions.CreateEditMenu(), menu);
        var find = new Command("Run a command", () => _palette.Open(_window)) { Gesture = KeyGesture.Primary(Key.K) };
        _window.Commands.Add(find);
        _palette.Add(bar);
        return bar;
    }

    private StatusBar CreateStatus()
    {
        var view = _session.View;
        var selected = new Computed<(int Count, long Size)>(() =>
        {
            var entries = view.GetSelected();
            return (entries.Count, entries.Sum(static entry => entry.Size));
        });
        return new StatusBar(
            new StatusItem("").Text(() => GetCount(view)),
            new StatusItem("").Text(() => selected.Value is var (count, size) && size > 0 ? $"{FileTexts.GetCount(count, "is selected", "are selected")}, {FileTexts.GetSize(size)}" : FileTexts.GetCount(selected.Value.Count, "is selected", "are selected")).IsVisible(() => selected.Value.Count > 0),
            new StatusItem("").Text("Searching…").IsVisible(() => view.IsSearching)) { ShowsKeys = true };
    }

    private static string GetCount(FolderView view) => view.Filter.Term.Length > 0
        ? $"{FileTexts.GetCount(view.Items.Count, "item", "items")} found{(view.HasMore ? ". There are more" : "")}"
        : FileTexts.GetCount(view.Items.Count, "item", "items");

    /// <summary>All in the window. When it goes, nobody reads the disk any more. A window that closes can still stay, because the user wants to wait for a copy.</summary>
    private sealed class FilesContent(Visual content, Action left) : Component
    {
        protected override Visual Build() => content;

        protected override void OnDetached()
        {
            left();
            base.OnDetached();
        }
    }

    /// <summary>What a small window shows in place of the files.</summary>
    private enum Side
    {
        None,
        Tree,
        Preview,
    }
}
