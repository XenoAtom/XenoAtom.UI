// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using SystemApp.Model;
using SystemApp.Views;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace SystemApp.Shell;

/// <summary>The window of the app: its places at the left, one of them in the middle, and what is selected at the right.</summary>
public sealed class SystemWindow
{
    // In units with texts of 100 %. Below, the details go first, then the names of the places.
    private const double RoomForDetails = 1000;
    private const double RoomForNames = 720;
    private const double RoomForTitle = 540;
    private const double RoomForLoad = 600;

    private readonly Application _application = Application.Current;
    private readonly SystemSession _session;
    private readonly Window _window;
    private readonly State<Place> _place = new(Place.Entries);
    private readonly State<Entry?> _selected = new(null);
    private readonly State<bool> _isInline = new(false);
    private readonly State<int> _seenErrors = new(0);
    private readonly Dictionary<Entry, Window> _details = [];
    private readonly EntriesPage _entries;

    // For what is selected, where somebody can see it.
    private readonly EntryActor _actor;
    private readonly CommandPalette _palette = new();

    private SystemWindow(ISystemSource source)
    {
        _session = new SystemSession(source, _application.TimeProvider);
        var hasSeveral = (_application.Features & PlatformFeatures.SeveralWindows) != 0;
        _actor = new EntryActor(_session, () => _place.Value == Place.Entries ? _selected.Value : null, hasSeveral ? OpenWindow : null);
        _entries = new EntriesPage(_session, _selected, _actor, entry =>
        {
            if (hasSeveral)
            {
                OpenWindow(entry);
            }
            else
            {
                _isInline.Value = true;
            }
        }, IsNarrow);
        _window = new Window("System") { Width = 1200, Height = 752, MinSize = new SizeF64(420, 320), PlacementKey = "main", Background = ThemeColor.Chassis };
        var names = new Computed<bool>(() => _window.Size.Width >= RoomForNames * TextScale);
        var hasRoom = new Computed<bool>(() => _window.Size.Width >= RoomForDetails * TextScale);
        var showsDetails = new Computed<bool>(() => _place.Value == Place.Entries && _selected.Value is not null && (hasRoom.Value || _isInline.Value));
        var showsOnlyDetails = new Computed<bool>(() => showsDetails.Value && !hasRoom.Value);

        // Whether a page leaves its title out, because its controls need the room.
        bool IsNarrow() => _window!.Size.Width < RoomForTitle * TextScale;

        // With one window, there is no other place for the lines of the selected one.
        ComputedVisual CreateDetails() => new(() => _selected.Value is { } entry ? EntryDetails.Create(entry, _actor, hasLog: !hasSeveral) : new TextBlock(""));
        var bar = CreateMenuBar();
        var find = new Command("Search or run a command", () => _palette.Open(_window)) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.K) };
        _window.Commands.Add(find);
        _palette.Add(bar).Add("Services", () => _session.Entries.Where(static entry => entry.Key.Service is not null).Select(entry => new Command($"Show {entry.Sample.Name}", () => Show(entry))));
        _window.TitleBar = new TitleBar { Icon = new Icon(Icons.Chip), Subtitle = source.Name, Content = CreateSearch(bar, find) };
        var places = new NavigationList<Place>(_place, Enum.GetValues<Place>())
        {
            Name = "Places",
            ItemText = GetName,
            ItemIcon = static place => place switch { Place.Overview => Icons.Overview, Place.Entries => Icons.Services, Place.Storage => Icons.Storage, _ => Icons.Log },
            ItemGroup = static place => place == Place.Log ? "Care" : "Machine",
            ItemNumber = place => place switch
            {
                Place.Entries => _session.Entries.Count,
                Place.Storage => _session.Snapshot?.Disks.Count(static disk => disk.Used >= disk.Total * OtherPages.Full) is > 0 and var full ? full : null,
                Place.Log => _place.Value != Place.Log && _session.ErrorCount - _seenErrors.Value is > 0 and var unseen ? unseen : null,
                _ => null,
            },
            UrgentWhen = static place => place is Place.Storage or Place.Log,
        }.ShowsNames(names);
        var pages = new ZStack(
            new If(() => _place.Value == Place.Overview, () => OtherPages.CreateOverview(_session, Show)),
            new If(() => _place.Value == Place.Entries && !showsOnlyDetails.Value, () => _entries.Content) { KeepsContent = true },
            new If(() => _place.Value == Place.Storage, () => OtherPages.CreateStorage(_session)),
            new If(() => _place.Value == Place.Log, () =>
            {
                _application.Dispatcher.Post(SeeErrors);
                return OtherPages.CreateLog(_session, IsNarrow);
            }),
            new If(() => showsOnlyDetails.Value, () => new DockLayout()
                .Top(new HStack(new Button(new HStack(new Icon(Icons.Left), "Back") { Spacing = 6 }).Kind(ButtonKind.Quiet).Click(() => _isInline.Value = false)))
                .Center(CreateDetails()).Padding(new InsetsF64(16, 8, 16, 16))));
        var body = new DockLayout()
            .Bottom(new Plate(CreateStatus()) { IsQuiet = true, Padding = new InsetsF64(10, 4), Margin = new InsetsF64(0, 3, 0, 0) })
            .Left(new Plate(places) { IsQuiet = true, Padding = default, Margin = new InsetsF64(0, 0, 3, 0) }.Width(() => (names.Value ? 188 : 44) * TextScale))
            .Right(new If(() => showsDetails.Value && hasRoom.Value, () => new Plate(CreateDetails().Opacity(GetOpacity)) { Margin = new InsetsF64(3, 0, 0, 0) }.Width(() => 268 * TextScale)))
            .Center(new DockLayout()
                .Bottom(new If(() => _place.Value == Place.Entries && !showsOnlyDetails.Value && _window.Size.Height >= RoomForLoad * TextScale, CreateLoad))
                .Center(new Plate(pages) { Padding = default }).Opacity(GetOpacity));
        _window.Content = new SystemContent(body.Margin(new InsetsF64(3, 0, 3, 3)), End);
        _session.Reported += SeeErrors;
        Watch(_window);
        Run();
    }

    internal SystemSession Session => _session;

    internal DataGrid<Entry, EntryKey> Grid => _entries.Grid;

    /// <summary>Values that nobody has measured now are fainter.</summary>
    private double GetOpacity() => _session.LostSince is null ? 1 : .55;

    private double TextScale => _application.Theme.TextScale;

    /// <summary>Creates the window. It measures while somebody can see it.</summary>
    /// <param name="source">The computer.</param>
    /// <returns>The window.</returns>
    public static Window Create(ISystemSource source) => Create(source, out _);

    internal static Window Create(ISystemSource source, out SystemWindow system)
    {
        ArgumentNullException.ThrowIfNull(source);
        system = new SystemWindow(source);
        return system._window;
    }

    private string GetName(Place place) => place switch { Place.Overview => "Overview", Place.Entries => _session.Source.HasServices ? "Services" : "Processes", Place.Storage => "Storage", _ => "Log" };

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private async void Run() => await _session.RunAsync();

    private MenuBar CreateMenuBar()
    {
        var file = new MenuBarItem("Process");
        foreach (var command in _actor.All)
        {
            _window.Commands.Add(command);
            file.Menu.Add(new MenuItem(command) { IsDanger = command == _actor.ForceStop });
        }

        var view = new MenuBarItem("View");
        foreach (var place in Enum.GetValues<Place>())
        {
            var command = new Command(GetName(place), () => _place.Value = place) { Gesture = KeyGesture.Primary(Key.D1 + (int)place), CheckedWhen = () => _place.Value == place };
            _window.Commands.Add(command);
            view.Menu.Add(new MenuItem(command));
        }

        var filter = new Command("Filter", () =>
        {
            _place.Value = Place.Entries;
            _isInline.Value = false;
            _application.Dispatcher.Post(() => _entries.Search.Focus());
        }) { Icon = Icons.Filter, Gesture = KeyGesture.Primary(Key.F), Importance = CommandImportance.High };
        _window.Commands.Add(filter);
        view.Menu.Add(new MenuSeparator());
        view.Menu.Add(new MenuItem(filter));
        return new MenuBar(file, view);
    }

    /// <summary>The menus, and a wide button that opens the palette. In a narrow window it has only its icon.</summary>
    private HStack CreateSearch(MenuBar bar, Command find)
    {
        var hasText = new Computed<bool>(() => _window.Size.Width >= RoomForNames * TextScale);
        var wide = new Button(new HStack(
            new Icon(Icons.Search) { Color = ThemeColor.InkFaint },
            new TextBlock(find.Text) { Color = ThemeColor.InkSoft }.Grow(1),
            new TextBlock(find.Gesture.ToString(_application.KeyboardStyle)) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch })
            .Name(find.Text).Click(() => _palette.Open(_window)).Width(() => 300 * TextScale).IsVisible(hasText);
        return new HStack(bar, new HStack().Grow(1), wide, Button.IconOnly(find).Kind(ButtonKind.Quiet).IsVisible(() => !hasText.Value), new HStack().Grow(1).IsVisible(hasText)) { HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>The load of the computer below the grid, when the window is high enough.</summary>
    private Visual CreateLoad() => new Plate(new VStack(
        EntryLook.CreateReading("Processor", () => Units.GetLoad(_session.Snapshot?.Load ?? double.NaN), "%", "60 s").Margin(new InsetsF64(12, 8, 12, 0)),
        new Scope { Name = "Processor", Maximum = 100, Unit = "%", Format = "0.0", History = _session.Loads, Height = 130 }) { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch }) { Padding = default, Margin = new InsetsF64(0, 3, 0, 0) };

    private StatusBar CreateStatus() => new StatusBar(
        new StatusItem("").Text(() => EntryLook.GetLost(_session)).Lamp(LampState.Fault).IsVisible(() => _session.LostSince is not null),
        CreateCount(EntryState.Running, "running"),
        CreateCount(EntryState.Changing, "starting"),
        CreateCount(EntryState.Failed, "failed")) { ShowsKeys = true }
        .End(
            new StatusItem("CPU") { Unit = "%" }.Value(() => Units.GetLoad(_session.Snapshot?.Load ?? double.NaN)),
            new StatusItem("MEM") { Unit = "GiB" }.Value(() => Units.GetGibibytes(_session.Snapshot?.MemoryUsed)));

    private StatusItem CreateCount(EntryState state, string text)
    {
        var count = new Computed<int>(() => _session.Snapshot?.Entries.Count(entry => entry.State == state) ?? 0);
        return new StatusItem("").Text(() => $"{count.Value} {text}").Lamp(() => EntryLook.GetLamp(state)).IsVisible(() => count.Value > 0 && _session.LostSince is null);
    }

    /// <summary>Whoever looks at the log sees its errors.</summary>
    private void SeeErrors()
    {
        if (_place.Peek() == Place.Log)
        {
            _seenErrors.Value = _session.ErrorCount;
        }
    }

    /// <summary>Shows an entry in the grid.</summary>
    private void Show(Entry entry)
    {
        _place.Value = Place.Entries;
        _isInline.Value = false;
        _entries.ClearFilter();
        _entries.Grid.Selection.Set(entry.Key);
        _selected.Value = entry;
        _application.Dispatcher.Post(() =>
        {
            if (_entries.Grid.IndexOf(entry.Key) is >= 0 and var index)
            {
                _entries.Grid.GoTo(index);
                _entries.Grid.Focus();
            }
        });
    }

    private void OpenWindow(Entry entry)
    {
        if (_details.TryGetValue(entry, out var known))
        {
            known.Activate();
            return;
        }

        var window = new Window(entry.Sample.Name) { Width = 420, Height = 560, MinSize = new SizeF64(300, 420), PlacementKey = "details", Background = ThemeColor.Chassis };
        var actor = new EntryActor(_session, () => entry, open: null);
        foreach (var command in actor.All)
        {
            window.Commands.Add(command);
        }

        window.Content = new SystemContent(new Plate(new DockLayout()
            .Bottom(new TextBlock(() => EntryLook.GetLost(_session)).Color(ThemeColor.CautionInk).Margin(new InsetsF64(0, 8, 0, 0)).IsVisible(() => _session.LostSince is not null))
            .Center(EntryDetails.Create(entry, actor, hasLog: true).Opacity(GetOpacity))) { Margin = new InsetsF64(3, 0, 3, 3), Padding = new InsetsF64(16) }, () =>
        {
            _details.Remove(entry);
            Watch();
        });
        _details.Add(entry, window);
        Watch(window);
        _application.Show(window);
    }

    private void Watch(Window window)
    {
        window.StateChanged += (_, _) => Watch();
        Watch();
    }

    private void End()
    {
        foreach (var window in _details.Values.ToArray())
        {
            window.Close();
        }

        _session.Dispose();
    }

    /// <summary>Measures only while somebody can see a window of the app.</summary>
    private void Watch() => _session.IsWatched = IsSeen(_window) || _details.Values.Any(IsSeen);

    private static bool IsSeen(Window window) => (window.State & (WindowState.Hidden | WindowState.Covered)) == 0;

    /// <summary>All in a window. It tells when the window goes, whoever closes it: <see cref="Window.Closing"/> only comes when the user or the system wants that.</summary>
    private sealed class SystemContent(Visual content, Action left) : Component
    {
        protected override Visual Build() => content;

        protected override void OnDetached()
        {
            left();
            base.OnDetached();
        }
    }

    /// <summary>The places of the app.</summary>
    private enum Place
    {
        Overview,
        Entries,
        Storage,
        Log,
    }
}
