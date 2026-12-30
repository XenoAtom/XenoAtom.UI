// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The window of the inspector.</summary>
internal sealed class InspectorWindow
{
    // In units with texts of 100 %. Below, the tree and the details take turns, and the button of the palette has only its icon.
    private const double RoomForBoth = 720;
    private const double Places = 47;
    private const double RoomForSearch = 760;
    private const double RoomForTree = 330;

    private readonly Application _application = Application.Current;
    private readonly Window _window;
    private readonly CommandPalette _palette = new();
    private readonly State<bool> _isDetail = new(false);
    private readonly State<InspectorPlace> _place = new(InspectorPlace.Tree);
    private readonly TreePage _tree;
    private readonly TimeLinePage _timeLine;
    private readonly DetailsPage _details;

    /// <param name="source">The apps.</param>
    /// <param name="app">The name or the process of an app to open, or <see langword="null"/> for the only one that runs.</param>
    public InspectorWindow(IAppSource source, string? app = null)
    {
        Session = new InspectorSession(source, _application);
        _window = new Window("Inspector") { Width = 1100, Height = 720, MinSize = new SizeF64(360, 320), PlacementKey = "inspector", Background = ThemeColor.Chassis };
        bool HasBoth() => _window.Size.Width - Places >= RoomForBoth * TextScale;
        _tree = new TreePage(Session, () => _isDetail.Value = true, HasBoth);
        _timeLine = new TimeLinePage(Session, HasBoth);
        Session.Revealed += _ => Go(InspectorPlace.Tree);
        _details = new DetailsPage(Session, () => _isDetail.Value = false, HasBoth);
        var bar = CreateMenuBar();
        var find = new Command("Run a command", () => _palette.Open(_window)) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.K) };
        _window.Commands.Add(find);
        _palette.Add(bar).Add("Apps", () => Session.Apps.Select(other => new Command($"Inspect {other.Name}, process {other.ProcessId.ToString(CultureInfo.InvariantCulture)}", () => Session.ConnectAsync(other))));
        _window.TitleBar = new TitleBar { Icon = new Icon(Icons.Eye), Content = CreateSearch(bar, find) }.Subtitle(() => Session.App?.Name);
        var places = new NavigationList<InspectorPlace>(_place, InspectorPlace.Tree, InspectorPlace.TimeLine)
        {
            Name = "Places",
            ShowsNames = false,
            ItemText = GetName,
            ItemIcon = static place => place == InspectorPlace.Tree ? Icons.Tree : Icons.Timer,
        }.OnChosen(e => Go(e.Value));
        var tree = new Plate(_tree.Content) { Padding = default }.MinWidth(() => HasBoth() ? RoomForTree * TextScale : 0).IsVisible(() => HasBoth() || !_isDetail.Value);
        var details = new Plate(_details.Content) { Padding = default }.IsVisible(() => HasBoth() || _isDetail.Value);
        _window.Content = new DockLayout()
            .Bottom(new Plate(CreateStatus()) { IsQuiet = true, Padding = new InsetsF64(10, 4), Margin = new InsetsF64(0, 3, 0, 0) })
            .Top(new If(() => Session.Problem is not null, CreateProblem))
            .Center(new ZStack(
                new If(() => Session.App is null, () => new Plate(AppsPage.Create(Session, OpenAsync)) { Padding = default }),
                new If(() => Session.App is not null, () => new DockLayout()
                    .Left(new Plate(places) { IsQuiet = true, Padding = default, Margin = new InsetsF64(0, 0, 3, 0) }.Width(() => 44 * TextScale))
                    .Center(new ZStack(
                        new If(() => _place.Value == InspectorPlace.Tree, () => new Splitter(tree, details) { Share = .42 }) { KeepsContent = true },
                        new If(() => _place.Value == InspectorPlace.TimeLine, () => new Plate(_timeLine.Content) { Padding = default }) { KeepsContent = true }))) { KeepsContent = true }))
            .Margin(new InsetsF64(3, 0, 3, 3));
        _window.Closing += e =>
        {
            Session.Dispose();
            return default;
        };
        Start(app);
    }

    public InspectorSession Session { get; }

    public Window Window => _window;

    internal TreePage Tree => _tree;

    internal TimeLinePage TimeLine => _timeLine;

    private double TextScale => _application.Theme.TextScale;

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private async void Start(string? wanted)
    {
        if (wanted is not null && File.Exists(wanted))
        {
            await Session.OpenAsync(new FileGrant(Path.GetFullPath(wanted)));
            return;
        }

        await Session.FindAppsAsync();
        var apps = Session.Apps.Where(app => wanted is null || app.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase) || app.ProcessId.ToString(CultureInfo.InvariantCulture) == wanted).ToArray();
        if (apps is [var only])
        {
            await Session.ConnectAsync(only);
        }
    }

    private MenuBar CreateMenuBar()
    {
        var app = new MenuBarItem("App");
        Add(app, new Command("Connect again", () => Session.ConnectAgainAsync()) { Icon = Icons.Sync, Gesture = KeyGesture.Primary(Key.R), CanExecute = () => Session.App is not null && !Session.IsRecorded });
        app.Menu.Add(new MenuSeparator());
        Add(app, new Command("Open a recording", OpenAsync) { Icon = Icons.FolderOpen, Gesture = KeyGesture.Primary(Key.O) });
        Add(app, new Command("Save a recording", () => SaveDialog.ShowAsync(Session, _window)) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S), CanExecute = () => Session.App is not null && !Session.IsRecorded });
        Add(app, new Command("Record frames and changes", () => Session.IsRecording = !Session.IsRecording) { Gesture = KeyGesture.Primary(Key.E), CheckedWhen = () => Session.IsRecording, CanExecute = () => Session.CanAsk && !Session.IsRecorded });
        app.Menu.Add(new MenuSeparator());
        Add(app, new Command("Exceptions and warnings", ShowMessagesAsync) { Icon = Icons.Warning, CanExecute = () => Session.State?.Messages > 0 });
        Add(app, new Command("Show all apps", Session.Disconnect) { Icon = Icons.List, CanExecute = () => Session.App is not null });
        var view = new MenuBarItem("View");
        foreach (var (place, key) in new[] { (InspectorPlace.Tree, Key.T), (InspectorPlace.TimeLine, Key.L) })
        {
            Add(view, new Command(GetName(place), () => Go(place)) { Gesture = KeyGesture.Primary(key), CheckedWhen = () => _place.Value == place, CanExecute = () => Session.App is not null });
        }

        view.Menu.Add(new MenuSeparator());
        foreach (var tab in Enum.GetValues<DetailTab>())
        {
            Add(view, new Command($"{tab}", () => Show(tab)) { Gesture = KeyGesture.Primary(Key.D1 + (int)tab), CheckedWhen = () => Session.Tab == tab, CanExecute = () => Session.App is not null });
        }

        view.Menu.Add(new MenuSeparator());
        Add(view, new Command("Find a node", FocusSearch) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F), CanExecute = () => Session.App is not null });
        Add(view, new Command("Pick with the pointer in the app", () => Session.IsPicking = !Session.IsPicking) { Icon = Icons.Target, Gesture = KeyGesture.Primary(Key.P), CheckedWhen = () => Session.IsPicking, CanExecute = () => Session.CanAsk && !Session.IsRecorded });
        return new MenuBar(app, view);

        void Add(MenuBarItem item, Command command)
        {
            _window.Commands.Add(command);
            item.Menu.Add(new MenuItem(command));
        }
    }

    private static string GetName(InspectorPlace place) => place == InspectorPlace.Tree ? "Tree" : "Time line";

    private void Go(InspectorPlace place) => _place.Value = Session.Place = place;

    private async Task OpenAsync()
    {
        if (await FileDialog.OpenAsync(_window, SaveDialog.Filter) is { } file)
        {
            await Session.OpenAsync(file);
        }
    }

    private async Task ShowMessagesAsync()
    {
        var lines = await Session.ReadMessagesAsync();
        await new Dialog("Exceptions and warnings", new ScrollViewer(new TextBlock(string.Join('\n', lines)) { Kind = TextKind.Code, IsSelectable = true }) { MaxHeight = 400 }, new DialogButton("Close")).ShowAsync(_window);
    }

    private void Show(DetailTab tab)
    {
        Go(InspectorPlace.Tree);
        _isDetail.Value = true;
        _details.Show(tab);
    }

    private void FocusSearch()
    {
        Go(InspectorPlace.Tree);
        _isDetail.Value = false;
        _application.Dispatcher.Post(() => _tree.Search.Focus());
    }

    /// <summary>The menus, and a wide button that opens the palette. In a narrow window it has only its icon.</summary>
    private HStack CreateSearch(MenuBar bar, Command find)
    {
        var hasText = new Computed<bool>(() => _window.Size.Width >= RoomForSearch * TextScale);
        var wide = new Button(new HStack(
            new Icon(Icons.Search) { Color = ThemeColor.InkFaint },
            new TextBlock(find.Text) { Color = ThemeColor.InkSoft }.Grow(1),
            new TextBlock(find.Gesture.ToString(_application.KeyboardStyle)) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch })
            .Name(find.Text).Click(() => _palette.Open(_window)).Width(() => 260 * TextScale).IsVisible(hasText);
        return new HStack(bar, new HStack().Grow(1), wide, Button.IconOnly(find).Kind(ButtonKind.Quiet).IsVisible(() => !hasText.Value), new HStack().Grow(1).IsVisible(hasText)) { HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    /// <summary>What is wrong with the app, above its last state.</summary>
    private Visual CreateProblem() => new Plate(new DockLayout()
        .Right(new Button("Connect again") { VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(12, 0, 0, 0) }.IsVisible(() => Session.Link == LinkState.Ended).Click(async () => await Session.ConnectAgainAsync()))
        .Center(new HStack(
            new Lamp().State(() => Session.Link == LinkState.Ended ? LampState.Off : LampState.Caution),
            new TextBlock(() => Session.Problem ?? "") { IsSelectable = true }.Grow(1)) { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch }))
    { Padding = new InsetsF64(12, 8), Margin = new InsetsF64(0, 0, 0, 3) };

    private StatusBar CreateStatus() => new StatusBar(
        new StatusItem("").Text(() => Session.Link switch
        {
            LinkState.Connecting => "Connecting",
            LinkState.Connected => Session.IsRecorded ? "Recorded" : Session.IsRecording ? "Recording" : "Connected",
            LinkState.Hanging => "Not answering",
            LinkState.Ended => "Ended",
            _ => "No app",
        }).Lamp(() => Session.Link switch
        {
            LinkState.Connecting => LampState.Busy,
            LinkState.Connected => Session.IsRecorded ? LampState.Off : LampState.Ok,
            LinkState.Hanging => LampState.Caution,
            _ => LampState.Off,
        }),
        new StatusItem("Read-only").IsVisible(() => Session is { IsReadOnly: true, App: not null, IsRecorded: false })) { ShowsKeys = true }
        .End(
            new StatusItem("Process").Value(() => Session.App?.ProcessId.ToString(CultureInfo.InvariantCulture)).IsVisible(() => Session is { App: not null, IsRecorded: false }),
            new StatusItem("Window").Value(() => Session.State?.Windows is [{ } first, ..] ? TreeLook.GetSize(first.Width, first.Height) : null).IsVisible(() => Session.State?.Windows.Count > 0));
}
