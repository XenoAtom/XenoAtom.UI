// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>The window of the inspector.</summary>
internal sealed class InspectorWindow
{
    // In units with texts of 100 %. Below, the tree and the details take turns, and the button of the palette has only its icon.
    private const double RoomForBoth = 720;
    private const double Places = 6;
    private const double RoomForPicture = 1240;
    private const double RoomForSearch = 900;
    private const double RoomForNames = 560;
    private const double RoomForTree = 330;
    private const double RoomForAgents = 90;
    private const double RoomForAll = 460;

    private readonly Application _application = Application.Current;
    private readonly Window _window;
    private readonly CommandPalette _palette = new();
    private readonly List<Command> _appCommands = [];
    private readonly List<Command> _viewCommands = [];
    private readonly Menu _menu = new();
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
        var hasPicture = new Computed<bool>(() => _window.Size.Width >= RoomForPicture * TextScale && !Session.IsRecorded);
        _tree = new TreePage(Session, () => _isDetail.Value = true, HasBoth);
        _timeLine = new TimeLinePage(Session, HasBoth);
        Session.Revealed += _ => Go(InspectorPlace.Tree);
        _details = new DetailsPage(Session, () => _isDetail.Value = false, HasBoth, () => hasPicture.Value);
        var bar = CreateMenuBar();
        var find = new Command("Run a command", () => _palette.Open(_window)) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.K) };
        _window.Commands.Add(find);
        _palette.Add("App", () => _appCommands).Add("View", () => _viewCommands)
            .Add("Apps", () => Session.Apps.Select(other => new Command($"Inspect {other.Name}, process {other.ProcessId.ToString(CultureInfo.InvariantCulture)}", () => Session.ConnectAsync(other))));
        _window.TitleBar = new TitleBar { Icon = new Icon(Icons.Eye) { Color = ThemeColor.AccentInk }, Content = CreateBar(bar, find, () => hasPicture.Value && _place.Value == InspectorPlace.Tree) }.Title(() => _window.Size.Width >= RoomForNames * TextScale ? null : "");
        var tree = new Plate(_tree.Content) { Padding = default }.MinWidth(() => HasBoth() ? RoomForTree * TextScale : 0).IsVisible(() => HasBoth() || !_isDetail.Value);
        var details = new Plate(_details.Content) { Padding = default, VerticalAlignment = VerticalAlignment.Stretch }.IsVisible(() => HasBoth() || _isDetail.Value);
        _window.Content = new DockLayout()
            .Bottom(new Plate(CreateStatus()) { IsQuiet = true, Padding = new InsetsF64(10, 4), Margin = new InsetsF64(0, 3, 0, 0) })
            .Top(new If(() => Session.Problem is not null, CreateProblem))
            .Center(new ZStack(
                new If(() => Session.App is null, () => new Plate(AppsPage.Create(Session, OpenAsync)) { Padding = default }),
                new If(() => Session.App is not null, () => new ZStack(
                    new If(() => _place.Value == InspectorPlace.Tree, () => new Splitter(new Splitter(tree, details) { Share = .42 }, new If(hasPicture, CreatePicture)) { Share = .56, VerticalAlignment = VerticalAlignment.Stretch }) { KeepsContent = true, VerticalAlignment = VerticalAlignment.Stretch },
                    new If(() => _place.Value == InspectorPlace.TimeLine, () => new Plate(_timeLine.Content) { Padding = default }) { KeepsContent = true })) { KeepsContent = true, VerticalAlignment = VerticalAlignment.Stretch }))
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

    /// <summary>Makes all commands, the menu behind the button at the name of the app, and the menus that macOS shows in the menu bar of the system.</summary>
    private MenuBar CreateMenuBar()
    {
        var (app, view) = (new MenuBarItem("App"), new MenuBarItem("View"));
        AddApp(new Command("Connect again", () => Session.ConnectAgainAsync()) { Icon = Icons.Sync, Gesture = KeyGesture.Primary(Key.R), CanExecute = () => Session.App is not null && !Session.IsRecorded });
        AddApp(new Command("Show all apps", Session.Disconnect) { Icon = Icons.List, CanExecute = () => Session.App is not null });
        AddLine(app);
        AddApp(new Command("Open a recording", OpenAsync) { Icon = Icons.FolderOpen, Gesture = KeyGesture.Primary(Key.O) });
        AddApp(new Command("Save a recording", () => SaveDialog.ShowAsync(Session, _window)) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S), CanExecute = () => Session.App is not null && !Session.IsRecorded });
        AddApp(new Command("Record frames and changes", ToggleRecording) { Gesture = KeyGesture.Primary(Key.E), CheckedWhen = () => Session.IsRecording, CanExecute = () => Session.CanAsk && !Session.IsRecorded });
        AddLine(app);
        AddApp(new Command("Exceptions and warnings", ShowMessagesAsync) { Icon = Icons.Warning, CanExecute = () => Session.State?.Messages > 0 });
        foreach (var (place, key) in new[] { (InspectorPlace.Tree, Key.T), (InspectorPlace.TimeLine, Key.L) })
        {
            AddView(new Command(GetName(place), () => Go(place)) { Gesture = KeyGesture.Primary(key), CheckedWhen = () => _place.Value == place, CanExecute = () => Session.App is not null });
        }

        view.Menu.Add(new MenuSeparator());
        foreach (var tab in Enum.GetValues<DetailTab>())
        {
            AddView(new Command($"{tab}", () => Show(tab)) { Gesture = KeyGesture.Primary(Key.D1 + (int)tab), CheckedWhen = () => Session.Tab == tab, CanExecute = () => Session.App is not null });
        }

        view.Menu.Add(new MenuSeparator());
        AddView(new Command("Find a node", FocusSearch) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F), CanExecute = () => Session.App is not null });
        AddView(new Command("Pick with the pointer in the app", () => Session.IsPicking = !Session.IsPicking) { Icon = Icons.Target, Gesture = KeyGesture.Primary(Key.P), CheckedWhen = () => Session.IsPicking, CanExecute = () => Session.CanAsk && !Session.IsRecorded });
        return new MenuBar(app, view);

        void AddApp(Command command)
        {
            _window.Commands.Add(command);
            _appCommands.Add(command);
            app.Menu.Add(new MenuItem(command));
            _menu.Add(new MenuItem(command));
        }

        void AddView(Command command)
        {
            _window.Commands.Add(command);
            _viewCommands.Add(command);
            view.Menu.Add(new MenuItem(command));
        }

        void AddLine(MenuBarItem item)
        {
            item.Menu.Add(new MenuSeparator());
            _menu.Add(new MenuSeparator());
        }
    }

    private void ToggleRecording() => Session.IsRecording = !Session.IsRecording;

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

    /// <summary>The app as a person sees it, all the time while there is room for it.</summary>
    private Plate CreatePicture()
    {
        if (Session.Tab == DetailTab.Picture)
        {
            _application.Dispatcher.Post(() => _details.Show(DetailTab.Properties));
        }

        var title = new TextBlock(() => Session.Picture is { } picture ? $"Window {picture.Window}, {TreeLook.GetSize(picture.Info.Width / picture.Info.Scale, picture.Info.Height / picture.Info.Scale)}" : "The window has no picture now") { Kind = TextKind.BodySmall, Color = ThemeColor.InkSoft, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center };
        var agents = new Switch(new TextBlock("Agents") { Kind = TextKind.BodySmall }) { VerticalAlignment = VerticalAlignment.Center }.IsOn(() => Session.ShowsAgents).IsVisible(() => Session.CanShowAgents).Tooltip("Shows the pointers of the agents in the picture").OnToggled(_ => Session.ShowsAgents = !Session.ShowsAgents);
        return new Plate(new DockLayout()
            .Top(new HStack(title.Grow(1), agents) { Spacing = 8, Margin = new InsetsF64(0, 0, 0, 8) })
            .Bottom(new If(() => Session.Agents.Connected.Count > 0, () => new ScrollViewer(AgentsView.Create(Session)) { Margin = new InsetsF64(0, 10, 0, 0) }.MaxHeight(() => Math.Max(120, _window.Size.Height * .35))))
            .Center(new PictureView(Session, isPane: true))) { VerticalAlignment = VerticalAlignment.Stretch };
    }

    private void Show(DetailTab tab)
    {
        Go(InspectorPlace.Tree);
        if (tab == DetailTab.Picture && Session.ShowsPicture)
        {
            return;
        }

        _isDetail.Value = true;
        _details.Show(tab);
    }

    private void FocusSearch()
    {
        Go(InspectorPlace.Tree);
        _isDetail.Value = false;
        _application.Dispatcher.Post(() => _tree.Search.Focus());
    }

    /// <summary>The app and its menu, the places, the palette, and what somebody turns on. In a narrow window only the icons stay.</summary>
    private HStack CreateBar(MenuBar bar, Command find, Func<bool> hasList)
    {
        var hasAgents = new Computed<bool>(() => Session.Agents.Connected.Count > 0 && !hasList());
        var hasText = new Computed<bool>(() => _window.Size.Width >= RoomForSearch * TextScale);
        var hasNames = new Computed<bool>(() => _window.Size.Width >= (RoomForNames + (hasAgents.Value ? RoomForAgents : 0)) * TextScale);

        // One button too many. The menu of the app and the palette have both commands.
        var isTight = new Computed<bool>(() => hasAgents.Value && _window.Size.Width < RoomForAll * TextScale);
        var app = new Button(new HStack(
            new Lamp().State(() => GetLamp()),
            new TextBlock(() => Session.App?.Name ?? "No app") { Kind = TextKind.LabelStrong, Wrapping = Drawing.Text.TextWrapping.NoWrap, Trimming = TextTrimming.End }.MaxWidth(() => (hasNames.Value ? 200 : isTight.Value ? 44 : 90) * TextScale),
            new Icon(Icons.ChevronDown) { Color = ThemeColor.InkFaint }) { Spacing = 7 }) { IsTool = true, Name = "App and recordings" };
        app.Clicked += (_, _) => _menu.Open(app);
        var places = new SegmentedControl<InspectorPlace>(_place, place => new HStack(
            new Icon(place == InspectorPlace.Tree ? Icons.Tree : Icons.ChartBar) { Color = place == InspectorPlace.Tree ? ThemeColor.Chart5 : ThemeColor.Chart2 },
            new TextBlock(GetName(place)).IsVisible(hasNames)) { Spacing = 6 }, InspectorPlace.Tree, InspectorPlace.TimeLine) { Name = "Places" }.OnChosen(e => Go(e.Value));

        // Also where only the icon is there.
        (places.Segments[0].Name, places.Segments[1].Name) = (GetName(InspectorPlace.Tree), GetName(InspectorPlace.TimeLine));
        var record = new ToggleButton(new HStack(
            new Icon(Icons.Record) { Color = ThemeColor.Fault },
            new TextBlock(() => Session.IsRecording ? "Recording" : "Record").IsVisible(hasNames)) { Spacing = 6 }).Name("Record frames and changes").IsOn(() => Session.IsRecording).IsEnabled(() => Session.CanAsk).OnToggled(_ => ToggleRecording());
        var messages = new Button(new HStack(
            new Icon(Icons.Warning) { Color = ThemeColor.CautionInk },
            new TextBlock(() => (Session.State?.Messages ?? 0).ToString("N0", CultureInfo.CurrentCulture))) { Spacing = 5 }) { Kind = ButtonKind.Quiet, Name = "Exceptions and warnings" }.Click(async () => await ShowMessagesAsync());
        var wide = new Button(new HStack(
            new Icon(Icons.Search) { Color = ThemeColor.InkFaint },
            new TextBlock(find.Text) { Color = ThemeColor.InkSoft }.Grow(1),
            new TextBlock(find.Gesture.ToString(_application.KeyboardStyle)) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch })
            .Name(find.Text).Click(() => _palette.Open(_window)).Width(() => 240 * TextScale).IsVisible(hasText);
        // Beside the picture is the list itself.
        Popup? popup = null;
        var agents = new Button(new HStack(
            new ForEach<AgentEntry, int>(() => Session.Agents.Connected.Take(hasNames.Value ? 3 : 1), static entry => entry.Agent.Number, static entry => new AgentDrop().Agent(() => entry.Value.Agent), new HStack { Spacing = 2 }) { VerticalAlignment = VerticalAlignment.Center },
            new TextBlock(() => Session.Agents.Connected.Count.ToString(CultureInfo.CurrentCulture)) { VerticalAlignment = VerticalAlignment.Center }.IsVisible(() => !isTight.Value)) { Spacing = 5 })
        { Kind = ButtonKind.Quiet, Name = "Who is connected" }.IsVisible(hasAgents);
        agents.Clicked += (_, _) => (popup ??= new Popup(new ScrollViewer(AgentsView.Create(Session)) { MaxHeight = 360 }.Width(() => 260 * TextScale))).Open(agents);
        return new HStack(
            bar.IsVisible((_application.Features & PlatformFeatures.SystemMenu) != 0),
            app,
            places.MinWidth(() => (hasNames.Value ? 190 : 80) * TextScale).IsVisible(() => Session.App is not null),
            new HStack().Grow(1),
            wide,
            Button.IconOnly(find).Kind(ButtonKind.Quiet).IsVisible(() => !hasText.Value && !(isTight.Value && Session.IsRecording)),
            agents,
            messages.IsVisible(() => Session.State?.Messages > 0 && hasNames.Value),
            record.IsVisible(() => Session is { App: not null, IsRecorded: false } && (!isTight.Value || Session.IsRecording))) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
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
        }).Lamp(() => GetLamp()),
        new StatusItem("Read-only").IsVisible(() => Session is { IsReadOnly: true, App: not null, IsRecorded: false })) { ShowsKeys = true }
        .End(
            new StatusItem("Process").Value(() => Session.App?.ProcessId.ToString(CultureInfo.InvariantCulture)).IsVisible(() => Session is { App: not null, IsRecorded: false }),
            new StatusItem("Window").Value(() => Session.State?.Windows is [{ } first, ..] ? TreeLook.GetSize(first.Width, first.Height) : null).IsVisible(() => Session.State?.Windows.Count > 0));

    private LampState GetLamp() => Session.Link switch
    {
        LinkState.Connecting => LampState.Busy,
        LinkState.Connected => Session.IsRecorded ? LampState.Off : LampState.Ok,
        LinkState.Hanging => LampState.Caution,
        _ => LampState.Off,
    };
}
