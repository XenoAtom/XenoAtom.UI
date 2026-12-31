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

/// <summary>The window of the app: tabs in the title, the places at the left, the files of a folder in the middle, and what is in the selected one at the right.</summary>
public sealed class FilesWindow
{
    // In units with texts of 100 %. A smaller window loses the preview first, then the names of the places, and then the bar with their signs.
    private const double RoomForPreview = 1040;
    private const double RoomForNames = 820;
    private const double RoomForRail = 520;
    private const double RoomForTwo = 750;

    // Two folders need so much that the other parts go earlier.
    private const double RoomForPreviewBesideTwo = 1320;
    private const double RoomForNamesBesideTwo = 1012;
    private const double SideWidth = 244;
    private const double RailWidth = 54;
    private const double Seam = 3;

    private static readonly TimeSpan s_saveDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_lastSave = TimeSpan.FromSeconds(2);

    private readonly Application _application = Application.Current;
    private readonly FilesSession _session;
    private readonly FilesContext _context;
    private readonly IFilesStore? _store;
    private readonly Window _window;
    private readonly TabView _tabs;
    private readonly BindableList<OpenTab> _open = [];
    private readonly List<Folder> _closed = [];
    private readonly State<Side> _shown = new(Side.None);
    private readonly Computed<double> _room;
    private readonly PreviewPane _preview;
    private readonly FileActions _actions;
    private readonly SideBar _side;
    private readonly FolderTree _tree;
    private Command _places = null!;
    private readonly CommandPalette _palette = new();
    private string? _saved;
    private Task _write = Task.CompletedTask;
    private bool _isSaving;
    private bool _isReady;

    private FilesWindow(IFileSource source, IFilesStore? store, string? folder)
    {
        _store = store;
        _session = new FilesSession(source, _application.TimeProvider, CultureInfo.CurrentCulture);
        _window = new Window("Files") { Width = 1500, Height = 900, MinSize = new SizeF64(420, 320), PlacementKey = "main", Background = ThemeColor.Chassis };
        _context = new FilesContext(_session, _window);
        _room = new Computed<double>(() => _window.Size.Width / _context.TextScale);
        _actions = new FileActions(_context, () => Active, OpenFolder);
        var newTab = new Command("New tab", () => OpenTabOf(GetStart())) { Icon = Icons.Plus, Gesture = KeyGesture.Primary(Key.T) };
        _tabs = new TabView { HasContentApart = true, Padding = default, NewTabCommand = newTab, Name = "Open folders" };
        AddCommands(newTab);
        AddTab();

        _tree = new FolderTree(_context, () => Active.Pane, OpenFolder);
        _side = new SideBar(_context, () => Active.Pane, _tree, OpenFolder, () => IsRail);
        _preview = new PreviewPane(_context, () => Active.Pane, _actions);
        _actions.Attach(_tree.Tree);
        _actions.Attach(_side.Places);

        var back = new Command("Back to the files", () => _shown.Value = Side.None) { Icon = Icons.Left };
        var side = new ContentSlot(_side.Visual);
        var preview = new ContentSlot(_preview.Visual);

        // The files stand between the two others, and are read there, too.
        var body = new Grid().Columns(Track.Auto, Track.Share(1), Track.Auto).Rows(Track.Share(1))
            .Cell(0, 0, new If(() => HasSide, () => new Plate(side.Take()) { IsQuiet = true, Padding = default, Margin = new InsetsF64(0, 0, Seam, 0) }.Width(() => SideRoom)))
            .Cell(0, 1, new ZStack(
                _tabs.ContentPart.IsVisible(() => Front == Side.None || (Front == Side.Places && HasSide)),
                new If(() => Front == Side.Places && !HasSide, () => new Plate(side.Take()) { IsQuiet = true, Padding = default }),
                new If(() => Front == Side.Preview, () => new Plate(new DockLayout().Top(new Button(back) { Kind = ButtonKind.Quiet, HorizontalAlignment = HorizontalAlignment.Start, Margin = new InsetsF64(8) }).Center(preview.Take())) { Padding = default })) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch })
            .Cell(0, 2, new If(() => HasPreview, () => new Plate(preview.Take()) { Padding = default, Margin = new InsetsF64(Seam, 0, 0, 0) }.Width(() => Math.Clamp(_window.Size.Width * .23, 260 * _context.TextScale, 360 * _context.TextScale))));
        (body.HorizontalAlignment, body.VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

        // The tabs begin where the open folder does, so the open one is a piece of it.
        var bar = new TitleBar { Title = "", HorizontalAlignment = HorizontalAlignment.Stretch };
        var start = new Computed<double>(() => bar.SystemButtons.Width is > 0 and var system ? system + 4 : 12);
        // A window without room for the names of the places has a button for them.
        var places = new If(() => !HasNames, () => Button.IconOnly(_places).Kind(ButtonKind.Quiet), () => new Drawing(_context, new SizeF64(22, 22), static (draw, place) => draw.DrawChip(place, ThemeColor.Accent, Icons.Folder)));
        var sign = new HStack(places, new TextBlock("Files") { Kind = TextKind.Subheading }.IsVisible(() => HasSide && !IsRail)) { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        bar.Content = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Left(new ZStack(sign.IsVisible(() => !IsRail || !HasSide || bar.SystemButtons.Width <= 0)).Width(() => Math.Max(0, (HasSide ? SideRoom + (2 * Seam) - start.Value : 40 * _context.TextScale))))
            .Center(_tabs);
        _window.TitleBar = bar;
        _window.Content = new FilesContent(body.Margin(new InsetsF64(Seam, 0, Seam, Seam)), End);
        _session.Told += text => _context.Say(text);
        _window.StateChanged += (_, _) => Watch();

        // The keys work in the files whenever they work nowhere else: at the start, in a new tab, and when the list becomes tiles. What a small window shows in their place gets the keys, too.
        var last = Side.None;
        new Follower<(bool IsFree, Visual Main, bool IsThere, Side Front)>(() => (_window.FocusedVisual is null, Main, Main.Size.Height > 0, Front), state =>
        {
            var isNew = state.Front != last || (state.Front == Side.None && Active.IsNew);
            if (state.IsThere && (isNew || _window.FocusedVisual is null) && (state.Main is ItemsView ? state.Main.Focus() : state.Main.FocusFirst()))
            {
                last = state.Front;
                Active.IsNew &= state.Front != Side.None;
            }
        }).StartWith(_session);
        Watch();
        Start(folder);
    }

    /// <summary>What a small window shows in the place of the files.</summary>
    private enum Side
    {
        None,
        Places,
        Preview,
    }

    internal FilesSession Session => _session;

    internal FilesContext Context => _context;

    internal FileChanges Changes => _actions.Changes;

    internal FileActions Actions => _actions;

    internal TabView Tabs => _tabs;

    internal SideBar SideBar => _side;

    internal FilePreview Preview => _preview.Preview;

    internal TreeView<Folder, long> Tree => _tree.Tree;

    /// <summary>Gets the pane in which the keys work.</summary>
    internal PaneView Active => (_open.FirstOrDefault(static tab => tab.Tab.IsSelected) ?? _open[0]).Active;

    private bool HasTwo => _open.Any(static tab => tab.Tab.IsSelected && tab.Second is not null);

    private bool HasNames => _room.Value >= (HasTwo ? RoomForNamesBesideTwo : RoomForNames);

    private bool HasRoomForPreview => _room.Value >= (HasTwo ? RoomForPreviewBesideTwo : RoomForPreview);

    private bool IsRail => !HasNames && Front != Side.Places;

    private bool HasSide => _room.Value >= RoomForRail;

    private double SideRoom => (IsRail ? RailWidth : SideWidth) * _context.TextScale;

    private bool HasPreview => HasRoomForPreview && _session.Options.ShowsPreview;

    private Side Front => _shown.Value switch
    {
        Side.Places when !HasNames => Side.Places,
        Side.Preview when !HasPreview => Side.Preview,
        _ => Side.None,
    };

    /// <summary>Gets what fills the middle of the window.</summary>
    /// <summary>Gets whether the preview has the place of the files, because there is no room beside them.</summary>
    internal bool ShowsPreviewInFront => Front == Side.Preview;

    private Visual Main => Front switch
    {
        Side.Places => _side.Visual,
        Side.Preview => _preview.Visual,
        _ => Active.List.Current,
    };

    /// <summary>Creates the window.</summary>
    /// <param name="source">Where the files are.</param>
    /// <param name="store">Keeps the open tabs and the looks of the folders for the next start, or <see langword="null"/>.</param>
    /// <param name="folder">The folder that opens, or <see langword="null"/> for those of the last time.</param>
    /// <returns>The window.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public static Window Create(IFileSource source, IFilesStore? store, string? folder) => Create(source, store, folder, out _);

    internal static Window Create(IFileSource source, IFilesStore? store, string? folder, out FilesWindow files)
    {
        ArgumentNullException.ThrowIfNull(source);
        files = new FilesWindow(source, store, folder);
        return files._window;
    }

    /// <summary>Opens a folder in a tab of its own.</summary>
    internal void OpenTabOf(Folder? folder)
    {
        if (folder is not null)
        {
            var tab = AddTab();
            tab.Active.Pane.Open(folder);
            _tabs.SelectedTab = tab.Tab;
        }
    }

    /// <summary>Shows a second folder beside the open one, or takes it away.</summary>
    internal void ToggleTwo()
    {
        var tab = _open.First(static tab => tab.Tab.IsSelected);
        if (tab.Second is { } second)
        {
            tab.Second = null;
            tab.SetActive(tab.First);
            Close(second);
        }
        else if (tab.First.Pane.OpenFolder is { } folder)
        {
            tab.Second = CreatePane(tab);
            tab.Second.Pane.Open(folder);
            tab.SetActive(tab.Second);
        }
    }

    private Folder? GetStart() => _session.Places.FirstOrDefault(static place => place.Place == PlaceKind.Home) ?? _session.Places.FirstOrDefault();

    private OpenTab AddTab()
    {
        var tab = new OpenTab();
        tab.First = CreatePane(tab);
        tab.SetActive(tab.First);
        var isTwo = new Computed<bool>(() => tab.Second is not null);
        var hasRoom = new Computed<bool>(() => _tabs.ContentPart.Size.Width >= RoomForTwo * _context.TextScale);
        var content = new Splitter(
            new ZStack(tab.First.Visual).IsVisible(() => hasRoom.Value || tab.Active == tab.First),
            new ComputedVisual(() => hasRoom.Value || tab.Active == tab.Second ? tab.Second?.Visual : null));
        tab.Tab = new Tab("", content) { Mark = new HStack(Drawing.ForFolder(_context, () => tab.First.Pane.Current, 17), new If(() => isTwo.Value, () => Drawing.ForFolder(_context, () => tab.Second?.Pane.Current, 17))) { Spacing = 3 } };
        tab.Tab.Text(() => tab.Second?.Pane.Current is { } beside ? VisibleText.Of($"{tab.First.Pane.Current?.Name} | {beside.Name}") : VisibleText.Of(tab.First.Pane.Current?.Name ?? "Files"));
        tab.Tab.Tint(() => FileHues.Get(tab.First.Pane.Current?.Color ?? FolderColor.Blue));
        tab.Tab.CanClose(() => _open.Count > 1);
        tab.Tab.Closed += (_, _) => Close(tab);
        _actions.AttachDrop(tab.Tab, () => tab.Active.Pane.Current);
        _open.Add(tab);
        _tabs.Add(tab.Tab);
        return tab;
    }

    private PaneView CreatePane(OpenTab tab)
    {
        PaneView? view = null;
        view = new PaneView(
            _context,
            _session.CreatePane(),
            _actions,
            Open,
            () => tab.SetActive(view!),
            () => HasPreview,
            () => view == tab.First && _tabs.Tabs is [var first, ..] && first == tab.Tab && HasSide,
            () => tab.Second is null ? null : tab.Active == view);
        return view;
    }

    private void Close(OpenTab tab)
    {
        if (tab.First.Pane.OpenFolder is { } folder)
        {
            _closed.Add(folder);
        }

        _open.Remove(tab);
        Close(tab.First);
        if (tab.Second is { } second)
        {
            Close(second);
        }
    }

    private void Close(PaneView view)
    {
        _session.Close(view.Pane);
        view.Dispose();
    }

    private void OpenFolder(Folder folder, bool isApart)
    {
        _shown.Value = Side.None;
        if (isApart)
        {
            OpenTabOf(folder);
        }
        else
        {
            Active.Pane.Open(folder);
        }
    }

    private async void Open(FileEntry entry, bool isApart)
    {
        if (_session.GetFolder(entry) is { } folder)
        {
            OpenFolder(folder, isApart);
        }
        else if (_session.Source.GetLocalPath(entry.Path) is { } path && _application.Launcher is { } launcher)
        {
            if (!await launcher.OpenAsync(new FileGrant(path)))
            {
                _context.Say($"No app opens {VisibleText.Of(entry.Name)}.");
            }
        }
        else
        {
            _context.Say("This disk is only played, so no other app can open its files.");
        }
    }

    private void AddCommands(Command newTab)
    {
        var again = new Command("Open the closed tab again", () =>
        {
            OpenTabOf(_closed[^1]);
            _closed.RemoveAt(_closed.Count - 1);
        }) { Icon = Icons.History, Gesture = KeyGesture.Primary(Key.T, KeyModifiers.Shift), CanExecute = () => _open.Count > 0 && _closed.Count > 0 };
        var two = _context.TwoFolders = new Command("Two folders beside each other", ToggleTwo) { Icon = Icons.Columns, Gesture = KeyGesture.Primary(Key.D), CheckedWhen = () => HasTwo };
        var other = new Command("Go to the other folder", () =>
        {
            var tab = _open.First(static tab => tab.Tab.IsSelected);
            tab.SetActive(tab.Active == tab.First ? tab.Second! : tab.First);
            tab.Active.List.Current.Focus();
        }) { Gesture = new KeyGesture(Key.F6), CanExecute = () => HasTwo };
        var back = new Command("Back", () => Active.Pane.GoBack()) { Icon = Icons.Left, Gesture = new KeyGesture(Key.Left, KeyModifiers.Alt), CanExecute = () => Active.Pane.CanGoBack };
        var forward = new Command("Forward", () => Active.Pane.GoForward()) { Icon = Icons.Right, Gesture = new KeyGesture(Key.Right, KeyModifiers.Alt), CanExecute = () => Active.Pane.CanGoForward };
        var up = new Command("Up", _ => Active.Pane.GoUpAsync()) { Icon = Icons.Up, Gesture = new KeyGesture(Key.Up, KeyModifiers.Alt), CanExecute = () => Active.Pane.CanGoUp };
        var search = new Command("Search", () => Active.Head.Search.Focus()) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F), Importance = CommandImportance.High };
        var goTo = new Command("Go to a path", () => Active.Head.Way.BeginEdit()) { Gesture = KeyGesture.Primary(Key.L) };
        var places = _places = new Command("Show places", () => _shown.Value = _shown.Value == Side.Places ? Side.None : Side.Places) { Icon = Icons.Sidebar, Gesture = KeyGesture.Primary(Key.B), CanExecute = () => !HasNames, CheckedWhen = () => Front == Side.Places };
        var preview = _context.Preview = new Command("Show preview", TogglePreview) { Icon = Icons.Eye, Gesture = KeyGesture.Primary(Key.P), CheckedWhen = () => HasPreview || Front == Side.Preview };
        var hidden = new Command("Show hidden files", () => _session.Options = _session.Options with { ShowsHidden = !_session.Options.ShowsHidden }) { Gesture = KeyGesture.Primary(Key.H), CheckedWhen = () => _session.Options.ShowsHidden };
        var tiles = CreateLook("Show as tiles", FilesView.Tiles, Icons.Grid, Key.D1);
        var wall = CreateLook("Show as a wall of pictures", FilesView.Wall, Icons.Image, Key.D2);
        var list = CreateLook("Show as a list", FilesView.List, Icons.List, Key.D3);
        var refresh = new Command("Read again", _session.RefreshAll) { Icon = Icons.Sync, Gesture = new KeyGesture(Key.F5) };
        Command[] all = [newTab, again, two, other, back, forward, up, search, goTo, places, preview, hidden, tiles, wall, list, refresh];
        foreach (var command in all)
        {
            _window.Commands.Add(command);
        }

        _window.Commands.Add(new Command("Run a command", () => _palette.Open(_window)) { Gesture = KeyGesture.Primary(Key.K) });
        _palette.Add("Files", () => _actions.All);
        _palette.Add("View", () => all);

        Command CreateLook(string text, FilesView view, IconData icon, Key key)
            => new(text, () => Active.Pane.Look = Active.Pane.Look with { View = view }) { Icon = icon, Gesture = KeyGesture.Primary(key), CheckedWhen = () => Active.Pane.Look.View == view };
    }

    private void TogglePreview()
    {
        if (HasRoomForPreview)
        {
            _session.Options = _session.Options with { ShowsPreview = !_session.Options.ShowsPreview };
        }
        else
        {
            _shown.Value = _shown.Value == Side.Preview ? Side.None : Side.Preview;
        }
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private async void Start(string? folder)
    {
        await _session.StartAsync();
        var memory = FilesMemory.Read(_store is null ? null : await DiskThread.Run(_store.Read));
        if (_session.HasEnded)
        {
            return;
        }

        _session.Recall(memory);
        var pane = Active.Pane;
        if (folder is not null)
        {
            await pane.GoToAsync(folder);
        }
        else
        {
            var tab = _open[0];
            for (var i = 0; i < memory.Tabs.Count; i++)
            {
                // A folder that has gone since then has no tab any more.
                var known = memory.Tabs[i];
                var first = await _session.FindAsync(known.Path);
                if (_session.HasEnded)
                {
                    return;
                }

                if (first is null)
                {
                    continue;
                }

                tab = tab.First.Pane.OpenFolder is null ? tab : AddTab();
                tab.First.Pane.Open(first);
                if (known.Second is { } path && await _session.FindAsync(path) is { } second)
                {
                    if (_session.HasEnded)
                    {
                        return;
                    }

                    tab.Second = CreatePane(tab);
                    tab.Second.Pane.Open(second);
                }

                if (i == memory.SelectedTab)
                {
                    _tabs.SelectedTab = tab.Tab;
                }
            }
        }

        if (_session.HasEnded)
        {
            return;
        }

        if (pane.OpenFolder is null && GetStart() is { } start)
        {
            pane.Open(start);
        }

        _isReady = true;
        if (_store is not null)
        {
            new Follower<string>(() => GetMemory().Write(), Save).StartWith(_session);
        }
    }

    private FilesMemory GetMemory()
    {
        _ = _session.Version;
        var tabs = _tabs.Tabs.Select(tab => _open.FirstOrDefault(open => open.Tab == tab)).OfType<OpenTab>().Where(static tab => tab.First.Pane.Current is not null).ToArray();
        return new FilesMemory
        {
            Options = _session.Options,
            Pins = [.. _session.Pins.Select(static folder => folder.Path)],
            Folders = _session.GetKnownFolders(),
            Tabs = [.. tabs.Select(static tab => new KnownTab(tab.First.Pane.Current!.Path, tab.Second?.Pane.Current?.Path))],
            SelectedTab = Math.Max(0, Array.FindIndex(tabs, static tab => tab.Tab.IsSelected)),
        };
    }

    /// <summary>Writes what the app knows a moment after the last change, so that a slider does not write with each step.</summary>
    private async void Save(string text)
    {
        if (_isSaving)
        {
            return;
        }

        _isSaving = true;
        await Task.Delay(s_saveDelay, _application.TimeProvider);
        _isSaving = false;
        if (!_session.HasEnded)
        {
            await Write();
        }
    }

    /// <summary>Writes what the app knows, when it is something new. One write comes after the other, so the newest is the one that stays.</summary>
    private Task Write()
    {
        if (_isReady && _store is { } store && GetText() is var text && text != _saved)
        {
            _saved = text;
            var before = _write;
            _write = DiskThread.Run(() =>
            {
                before.Wait();
                try
                {
                    store.Write(text);
                }
                catch (Exception exception) when (DiskThread.IsFromDisk(exception))
                {
                    // It is tried again with the next change, and when the window closes.
                    Interlocked.CompareExchange(ref _saved, null, text);
                }

                return true;
            });
        }

        return _write;
    }

    private string GetText()
    {
        using var untracked = Run.Untracked();
        return GetMemory().Write();
    }

    /// <summary>Looks for changes only while somebody can see the window.</summary>
    private void Watch() => _session.IsWatched = (_window.State & (WindowState.Hidden | WindowState.Covered)) == 0;

    private void End()
    {
        // The program may end right after its window. A disk that does not answer holds it for a moment only.
        Write().Wait(s_lastSave);
        _session.Dispose();
        _context.Contents.Dispose();
        foreach (var tab in _open)
        {
            tab.First.Dispose();
            tab.Second?.Dispose();
        }
    }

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

    /// <summary>A tab with one folder, or with two beside each other.</summary>
    private sealed class OpenTab
    {
        private readonly State<PaneView?> _second = new(null);
        private readonly State<PaneView?> _active = new(null);

        public Tab Tab { get; set; } = null!;

        public PaneView First { get; set; } = null!;

        public PaneView? Second
        {
            get => _second.Value;
            set => _second.Value = value;
        }

        public PaneView Active => _active.Value!;

        public void SetActive(PaneView view) => _active.Value = view;
    }
}
