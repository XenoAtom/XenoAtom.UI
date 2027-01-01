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

    // The closed tabs that still write a file.
    private Task _ending = Task.CompletedTask;

    /// <param name="source">The apps.</param>
    /// <param name="app">The name or the process of an app to open, or <see langword="null"/> for the only one that runs.</param>
    public InspectorWindow(IAppSource source, string? app = null)
    {
        _source = source;
        _window = new Window("Inspector") { Width = 1100, Height = 720, MinWidth = 360, MinHeight = 320, PlacementKey = "inspector", Background = ThemeColor.Chassis };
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
            Content = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
                .Left(bar.IsVisible((_application.Features & PlatformFeatures.SystemMenu) != 0))
                .Center(new ZStack(_tabs, new If(() => !HasTabs, () => _open[0].CreateBar(hasTabs: false))) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }),
        }.Title(() => HasTabs || _window.Size.Width < RoomForTitle * _application.Theme.TextScale ? "" : null);
        _window.Content = new EdgeLayout()
            .Bottom(new Plate(CreateStatus()) { IsQuiet = true, Padding = new InsetsF64(10, 4), Margin = new InsetsF64(0, 3, 0, 0) })
            .Top(new If(() => Session.Problem is not null, CreateProblem))
            .Center(_tabs.ContentPart)
            .Margin(new InsetsF64(3, 0, 3, 3));
        _window.Closing += CloseAsync;
        _window.Closed += (_, _) => End();
        _window.StateChanged += (_, _) => TellShown();
        TellShown();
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

    public void OpenPalette()
    {
        // It has the other apps too.
        _ = Session.FindAppsAsync();
        _palette.Open(_window);
    }

    private InspectorTab AddTab()
    {
        var tab = new InspectorTab(this, _source);
        tab.Tab.Closing += async e => e.IsCanceled = !await CanLoseAsync(tab, "Close the tab");
        tab.Tab.Closed += (_, _) => Close(tab);
        tab.Session.IsElsewhere = instance => _open.Any(other => other != tab && !other.Session.IsRecorded && other.Session.App?.Instance == instance);
        _open.Add(tab);
        _tabs.Add(tab.Tab);
        return tab;
    }

    /// <summary>Asks before a recording goes that is in no file.</summary>
    /// <param name="tab">The tab with it.</param>
    /// <param name="action">What somebody wants to do.</param>
    /// <returns>Whether it can go, or there is none.</returns>
    private async Task<bool> CanLoseAsync(InspectorTab tab, string action)
    {
        if (!tab.Session.IsRecording)
        {
            return true;
        }

        var go = new DialogButton(action) { IsDangerous = true };
        return await Dialog.AskAsync(_window, $"{tab.Session.App?.Name} is being recorded.", "What is recorded until now is lost then. To keep it, save it first.", go, DialogButton.Cancel) == go;
    }

    private async ValueTask CloseAsync(WindowClosingEvent e)
    {
        foreach (var tab in _open.ToArray())
        {
            if (!await CanLoseAsync(tab, "Close the window"))
            {
                e.IsCanceled = true;
                return;
            }
        }

        // The process ends with the window, and a file would be cut off.
        await Task.WhenAll([_ending, .. _open.Select(static tab => EndAsync(tab.Session))]);
    }

    /// <summary>Ends all connections. Nobody is asked when the application ends, and what goes on after that has no thread of its own any more.</summary>
    private void End()
    {
        foreach (var tab in _open)
        {
            tab.Session.Dispose();
        }

        _source.Dispose();
    }

    /// <summary>Ends a session after its files are written. For that it can still ask which values have become a secret.</summary>
    private static async Task EndAsync(InspectorSession session)
    {
        session.IsShown = false;
        await session.Saving.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        session.Dispose();
    }

    private async Task ConnectAgainAsync()
    {
        var tab = Current;
        if (await CanLoseAsync(tab, "Connect again"))
        {
            tab.Session.IsRecording = false;
            await tab.Session.ConnectAgainAsync();
        }
    }

    private async Task ShowAppsAsync()
    {
        var tab = Current;
        if (await CanLoseAsync(tab, "Show all apps"))
        {
            tab.Session.Disconnect();
        }
    }

    private void Close(InspectorTab tab)
    {
        _open.Remove(tab);
        _ending = Task.WhenAll(_ending, EndAsync(tab.Session));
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
        var isSeen = (_window.State & (WindowState.Hidden | WindowState.Covered)) == 0;
        foreach (var tab in _open)
        {
            (tab.Session.IsShown, tab.Session.IsWindowSeen) = (tab == current, isSeen);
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

    /// <summary>Gets whether a name or a number of the command line means this app.</summary>
    internal static bool IsWanted(RunningApp app, string wanted)
        => app.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase) || app.ProcessId.ToString(CultureInfo.InvariantCulture) == wanted;

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private async void Start(string? wanted)
    {
        if (wanted is not null && File.Exists(wanted))
        {
            await OpenAsync(new FileGrant(Path.GetFullPath(wanted)));
            return;
        }

        await Session.FindAppsAsync();
        var apps = Session.Apps.Where(app => wanted is null || IsWanted(app, wanted)).ToArray();
        if (apps is [var only])
        {
            await Session.ConnectAsync(only);
        }
    }

    /// <summary>Makes all commands, the menu behind the button at the name of the app, and the menus that macOS shows in the menu bar of the system.</summary>
    private MenuBar CreateMenuBar(Command newTab)
    {
        var (app, view) = (new MenuBarItem("App"), new MenuBarItem("View"));
        AddApp(new Command("Connect again", ConnectAgainAsync) { Icon = Icons.Sync, Gesture = KeyGesture.Primary(Key.R), CanExecute = () => Session.App is not null && !Session.IsRecorded });
        AddApp(new Command("Show all apps", ShowAppsAsync) { Icon = Icons.List, CanExecute = () => Session.App is not null });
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
        if (await FileDialog.OpenAsync(_window, SaveDialog.Filter) is { } file)
        {
            await OpenAsync(file);
        }
    }

    private async Task OpenAsync(FileGrant file)
    {
        // A file that is none leaves all as it is, so it is read before there is a tab. Meanwhile somebody can have gone to another one, or closed the window.
        var (recording, problem) = await InspectorSession.ReadAsync(file);
        if (_window.Application is null)
        {
            return;
        }

        if (recording is null)
        {
            await Dialog.AskAsync(_window, $"{file.Name} cannot be opened.", problem!, new DialogButton("Close"));
            return;
        }

        await GetFree().Session.OpenAsync(recording);
    }

    public async Task ShowMessagesAsync()
    {
        var lines = await Session.ReadMessagesAsync();
        if (_window.Application is null)
        {
            return;
        }

        await new Dialog("Exceptions and warnings", new ScrollViewer(new TextBlock(string.Join('\n', lines)) { Kind = TextKind.Code, IsSelectable = true }) { MaxHeight = 400 }, new DialogButton("Close")).ShowAsync(_window);
    }

    /// <summary>What is wrong with the app, above its last state.</summary>
    private Visual CreateProblem() => new Plate(new EdgeLayout()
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
