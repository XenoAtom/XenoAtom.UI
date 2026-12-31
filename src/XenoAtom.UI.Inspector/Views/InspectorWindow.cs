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
    // In units with texts of 100 %.
    private const double RoomForTitle = 560;

    private readonly IAppSource _source;
    private readonly Application _application = Application.Current;
    private readonly Window _window;
    private readonly CommandPalette _palette = new();
    private readonly List<Command> _appCommands = [];
    private readonly List<Command> _viewCommands = [];
    private readonly TabView _tabs;
    private readonly BindableList<InspectorTab> _open = [];

    /// <param name="source">The apps.</param>
    /// <param name="app">The name or the process of an app to open, or <see langword="null"/> for the only one that runs.</param>
    public InspectorWindow(IAppSource source, string? app = null)
    {
        _source = source;
        _window = new Window("Inspector") { Width = 1100, Height = 720, MinSize = new SizeF64(360, 320), PlacementKey = "inspector", Background = ThemeColor.Chassis };
        Find = new Command("Run a command", OpenPalette) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.K) };
        _window.Commands.Add(Find);
        var newTab = new Command("New tab", () => Select(AddTab())) { Icon = Icons.Plus, Gesture = KeyGesture.Primary(Key.N) };
        _tabs = new TabView { HasContentApart = true, Padding = default, NewTabCommand = newTab, Name = "Apps and recordings" }.IsVisible(() => HasTabs).OnSelectionChanged(_ => TellShown());
        AddTab();
        var bar = CreateMenuBar(newTab);
        _palette.Add("App", () => _appCommands).Add("View", () => _viewCommands)
            .Add("Apps", () => Session.Apps.Select(other => new Command($"Inspect {other.Name}, process {other.ProcessId.ToString(CultureInfo.InvariantCulture)}", () => InspectAsync(other))));
        _window.TitleBar = new TitleBar
        {
            Icon = new Icon(Icons.Eye) { Color = ThemeColor.AccentInk },
            Content = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
                .Left(bar.IsVisible((_application.Features & PlatformFeatures.SystemMenu) != 0))
                .Center(new ZStack(_tabs, new If(() => !HasTabs, () => _open[0].CreateBar(hasTabs: false))) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }),
        }.Title(() => HasTabs || _window.Size.Width < RoomForTitle * _application.Theme.TextScale ? "" : null);
        _window.Content = new DockLayout()
            .Bottom(new Plate(CreateStatus()) { IsQuiet = true, Padding = new InsetsF64(10, 4), Margin = new InsetsF64(0, 3, 0, 0) })
            .Top(new If(() => Session.Problem is not null, CreateProblem))
            .Center(_tabs.ContentPart)
            .Margin(new InsetsF64(3, 0, 3, 3));
        _window.Closing += e =>
        {
            foreach (var tab in _open)
            {
                tab.Session.Dispose();
            }

            _source.Dispose();
            return default;
        };
        Start(app);
    }

    /// <summary>Gets what the open tab shows.</summary>
    public InspectorSession Session => Current.Session;

    public Window Window => _window;

    /// <summary>Gets the menu of the app, which the bar of each tab opens.</summary>
    public Menu Menu { get; } = new();

    /// <summary>Gets the command that opens the palette.</summary>
    public Command Find { get; }

    /// <summary>Gets whether there is more than one tab. A single one looks like a window without tabs.</summary>
    public bool HasTabs => _open.Count > 1;

    /// <summary>Gets the open tab.</summary>
    internal InspectorTab Current => _open.FirstOrDefault(static tab => tab.Tab.IsSelected) ?? _open[0];

    internal TabView Tabs => _tabs;

    internal TreePage Tree => Current.Tree;

    internal TimeLinePage TimeLine => Current.TimeLine;

    /// <summary>Gets what a tab says. Two processes of the same program have their numbers.</summary>
    public string GetName(InspectorTab tab)
    {
        if (tab.Session.App is not { } app)
        {
            return "New tab";
        }

        if (tab.Session.IsRecorded)
        {
            return $"{app.Name}, recorded";
        }

        var hasTwin = _open.Any(other => other != tab && !other.Session.IsRecorded && other.Session.App is { } running && running.Name == app.Name && running.ProcessId != app.ProcessId);
        return hasTwin ? $"{app.Name} {app.ProcessId.ToString(CultureInfo.InvariantCulture)}" : app.Name;
    }

    public void OpenPalette() => _palette.Open(_window);

    private InspectorTab AddTab()
    {
        var tab = new InspectorTab(this, _source);
        tab.Tab.Closing += async e => e.IsCanceled = tab.Session.IsRecording && await AskToEndAsync(tab);
        tab.Tab.Closed += (_, _) => Close(tab);
        _open.Add(tab);
        _tabs.Add(tab.Tab);
        _ = tab.Session.FindAppsAsync();
        return tab;
    }

    /// <summary>Asks before a recording goes that is in no file.</summary>
    /// <returns>Whether the tab stays.</returns>
    private async Task<bool> AskToEndAsync(InspectorTab tab)
    {
        var close = new DialogButton("Close the tab") { IsDangerous = true };
        return await Dialog.AskAsync(_window, $"{tab.Session.App?.Name} is being recorded.", "What is recorded until now goes with the tab. To keep it, save it first.", close, DialogButton.Cancel) != close;
    }

    private void Close(InspectorTab tab)
    {
        _open.Remove(tab);
        tab.Session.Dispose();
        TellShown();
    }

    private void Select(InspectorTab tab)
    {
        _tabs.SelectedTab = tab.Tab;
        TellShown();
    }

    /// <summary>Gets a tab for something else: the open one while it shows nothing, or a new one.</summary>
    private InspectorTab GetFree()
    {
        if (Session.App is not null)
        {
            Select(AddTab());
        }

        return Current;
    }

    /// <summary>An app whose tab nobody sees is asked for nothing.</summary>
    private void TellShown()
    {
        var current = Current;
        foreach (var tab in _open)
        {
            tab.Session.IsShown = tab == current;
        }
    }

    /// <summary>Shows an app: in the tab that has it already, or in one of its own.</summary>
    internal Task InspectAsync(RunningApp app)
    {
        if (_open.FirstOrDefault(tab => tab.Session is { IsRecorded: false, App: { } shown } && shown.Instance == app.Instance) is { } known)
        {
            Select(known);
            return Task.CompletedTask;
        }

        return GetFree().Session.ConnectAsync(app);
    }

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
    private MenuBar CreateMenuBar(Command newTab)
    {
        var (app, view) = (new MenuBarItem("App"), new MenuBarItem("View"));
        AddApp(new Command("Connect again", () => Session.ConnectAgainAsync()) { Icon = Icons.Sync, Gesture = KeyGesture.Primary(Key.R), CanExecute = () => Session.App is not null && !Session.IsRecorded });
        AddApp(new Command("Show all apps", () => Session.Disconnect()) { Icon = Icons.List, CanExecute = () => Session.App is not null });
        AddApp(newTab);
        AddLine(app);
        AddApp(new Command("Open a recording", OpenAsync) { Icon = Icons.FolderOpen, Gesture = KeyGesture.Primary(Key.O) });
        AddApp(new Command("Save a recording", () => SaveDialog.ShowAsync(Session, _window)) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S), CanExecute = () => Session.App is not null && !Session.IsRecorded });
        AddApp(new Command("Record frames and changes", ToggleRecording) { Gesture = KeyGesture.Primary(Key.E), CheckedWhen = () => Session.IsRecording, CanExecute = () => Session.CanAsk && !Session.IsRecorded });
        AddLine(app);
        AddApp(new Command("Exceptions and warnings", ShowMessagesAsync) { Icon = Icons.Warning, CanExecute = () => Session.State?.Messages > 0 });
        foreach (var (place, key) in new[] { (InspectorPlace.Tree, Key.T), (InspectorPlace.TimeLine, Key.L) })
        {
            AddView(new Command(InspectorTab.GetName(place), () => Current.Go(place)) { Gesture = KeyGesture.Primary(key), CheckedWhen = () => Current.Place == place, CanExecute = () => Session.App is not null });
        }

        view.Menu.Add(new MenuSeparator());
        foreach (var tab in Enum.GetValues<DetailTab>())
        {
            AddView(new Command($"{tab}", () => Current.Show(tab)) { Gesture = KeyGesture.Primary(Key.D1 + (int)tab), CheckedWhen = () => Session.Tab == tab, CanExecute = () => Session.App is not null });
        }

        view.Menu.Add(new MenuSeparator());
        AddView(new Command("Find a node", () => Current.FocusSearch()) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F), CanExecute = () => Session.App is not null });
        AddView(new Command("Pick with the pointer in the app", () => Session.IsPicking = !Session.IsPicking) { Icon = Icons.Target, Gesture = KeyGesture.Primary(Key.P), CheckedWhen = () => Session.IsPicking, CanExecute = () => Session.CanAsk && !Session.IsRecorded });
        return new MenuBar(app, view);

        void AddApp(Command command)
        {
            _window.Commands.Add(command);
            _appCommands.Add(command);
            app.Menu.Add(new MenuItem(command));
            Menu.Add(new MenuItem(command));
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
            Menu.Add(new MenuSeparator());
        }
    }

    public void ToggleRecording() => Session.IsRecording = !Session.IsRecording;

    /// <summary>Shows a recording that somebody chooses, beside what is there.</summary>
    public async Task OpenAsync()
    {
        // A file that is none leaves all as it is, so it is read before there is a tab.
        var from = Session;
        if (await FileDialog.OpenAsync(_window, SaveDialog.Filter) is { } file && await from.ReadAsync(file) is { } recording)
        {
            await GetFree().Session.OpenAsync(recording);
        }
    }

    public async Task ShowMessagesAsync()
    {
        var lines = await Session.ReadMessagesAsync();
        await new Dialog("Exceptions and warnings", new ScrollViewer(new TextBlock(string.Join('\n', lines)) { Kind = TextKind.Code, IsSelectable = true }) { MaxHeight = 400 }, new DialogButton("Close")).ShowAsync(_window);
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
        }).Lamp(() => Current.Lamp),
        new StatusItem("Read-only").IsVisible(() => Session is { IsReadOnly: true, App: not null, IsRecorded: false })) { ShowsKeys = true }
        .End(
            new StatusItem("Process").Value(() => Session.App?.ProcessId.ToString(CultureInfo.InvariantCulture)).IsVisible(() => Session is { App: not null, IsRecorded: false }),
            new StatusItem("Window").Value(() => Session.State?.Windows is [{ } first, ..] ? TreeLook.GetSize(first.Width, first.Height) : null).IsVisible(() => Session.State?.Windows.Count > 0));

}
