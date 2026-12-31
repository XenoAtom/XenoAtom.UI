// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspector.Model;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>One app or one recording, with all that somebody has chosen in it.</summary>
internal sealed class InspectorTab
{
    private const double Places = 6;

    // In units with texts of 100 %. Below, the tree and the details take turns, and the button of the palette has only its icon.
    private const double RoomForBoth = 720;
    private const double RoomForPicture = 1240;
    private const double RoomForSearch = 900;
    private const double RoomForNames = 560;
    private const double RoomForTree = 330;
    private const double RoomForAgents = 90;
    private const double RoomForAll = 460;

    private readonly InspectorWindow _owner;
    private readonly Application _application = Application.Current;
    private readonly Window _window;
    private readonly State<bool> _isDetail = new(false);
    private readonly State<InspectorPlace> _place = new(InspectorPlace.Tree);
    private readonly Computed<bool> _hasPicture;
    private readonly DetailsPage _details;

    public InspectorTab(InspectorWindow owner, IAppSource source)
    {
        (_owner, _window) = (owner, owner.Window);
        Session = new InspectorSession(source, _application);
        bool HasBoth() => _window.Size.Width - Places >= RoomForBoth * TextScale;
        _hasPicture = new Computed<bool>(() => _window.Size.Width >= RoomForPicture * TextScale && !Session.IsRecorded);
        Tree = new TreePage(Session, () => _isDetail.Value = true, HasBoth);
        TimeLine = new TimeLinePage(Session, HasBoth);
        Session.Revealed += _ => Go(InspectorPlace.Tree);
        _details = new DetailsPage(Session, () => _isDetail.Value = false, HasBoth, () => _hasPicture.Value);
        var tree = new Plate(Tree.Content) { Padding = default }.MinWidth(() => HasBoth() ? RoomForTree * TextScale : 0).IsVisible(() => HasBoth() || !_isDetail.Value);
        var details = new Plate(_details.Content) { Padding = default, VerticalAlignment = VerticalAlignment.Stretch }.IsVisible(() => HasBoth() || _isDetail.Value);
        var content = new ZStack(
            new If(() => Session.App is null, () => new Plate(AppsPage.Create(Session, _owner.InspectAsync, _owner.OpenAsync)) { Padding = default }),
            new If(() => Session.App is not null, () => new ZStack(
                new If(() => _place.Value == InspectorPlace.Tree, () => new Splitter(new Splitter(tree, details) { Share = .42 }, new If(_hasPicture, CreatePicture)) { Share = .56, VerticalAlignment = VerticalAlignment.Stretch }) { KeepsContent = true, VerticalAlignment = VerticalAlignment.Stretch },
                new If(() => _place.Value == InspectorPlace.TimeLine, () => new Plate(TimeLine.Content) { Padding = default }) { KeepsContent = true })) { KeepsContent = true, VerticalAlignment = VerticalAlignment.Stretch }) { VerticalAlignment = VerticalAlignment.Stretch };
        Tab = new Tab("", new DockLayout()
            .Top(new If(() => _owner.HasTabs, () => new Plate(CreateBar(hasTabs: true)) { IsQuiet = true, Padding = new InsetsF64(6, 4), Margin = new InsetsF64(0, 0, 0, 3) }))
            .Center(content))
        {
            Mark = new ZStack(
                new Lamp().State(() => Lamp).IsVisible(() => !Session.IsRecorded && !Session.IsRecording),
                new Icon(Icons.Record) { Color = ThemeColor.Fault }.IsVisible(() => Session.IsRecording),
                new Icon(Icons.History) { Color = ThemeColor.InkSoft }.IsVisible(() => Session.IsRecorded)) { VerticalAlignment = VerticalAlignment.Center },
        }.Text(() => _owner.GetName(this)).Tint(() => Session.App is { } app ? AppsPage.GetColor(app.Name) : null).CanClose(() => _owner.HasTabs);
    }

    public InspectorSession Session { get; }

    public Tab Tab { get; }

    public TreePage Tree { get; }

    public TimeLinePage TimeLine { get; }

    public InspectorPlace Place => _place.Value;

    /// <summary>Gets how the app is, as a light.</summary>
    public LampState Lamp => Session.Link switch
    {
        LinkState.Connecting => LampState.Busy,
        LinkState.Connected => Session.IsRecorded ? LampState.Off : LampState.Ok,
        LinkState.Hanging => LampState.Caution,
        _ => LampState.Off,
    };

    private double TextScale => _application.Theme.TextScale;

    public static string GetName(InspectorPlace place) => place == InspectorPlace.Tree ? "Tree" : "Time line";

    public void Go(InspectorPlace place) => _place.Value = Session.Place = place;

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

    public void Show(DetailTab tab)
    {
        Go(InspectorPlace.Tree);
        if (tab == DetailTab.Picture && Session.ShowsPicture)
        {
            return;
        }

        _isDetail.Value = true;
        _details.Show(tab);
    }

    public void FocusSearch()
    {
        Go(InspectorPlace.Tree);
        _isDetail.Value = false;
        _application.Dispatcher.Post(() => Tree.Search.Focus());
    }

    /// <summary>The app and its menu, the places, the palette, and what somebody turns on. In a narrow window only the icons stay.</summary>
    /// <param name="hasTabs">Whether it is below the tabs, which have the name of the app already.</param>
    public Visual CreateBar(bool hasTabs)
    {
        var find = _owner.Find;
        var hasAgents = new Computed<bool>(() => Session.Agents.Connected.Count > 0 && !(_hasPicture.Value && _place.Value == InspectorPlace.Tree));
        var hasText = new Computed<bool>(() => _window.Size.Width >= RoomForSearch * TextScale);
        var hasNames = new Computed<bool>(() => _window.Size.Width >= (RoomForNames + (hasAgents.Value ? RoomForAgents : 0)) * TextScale);

        // One button too many. The menu of the app and the palette have both commands.
        var isTight = new Computed<bool>(() => hasAgents.Value && _window.Size.Width < RoomForAll * TextScale);
        var app = new Button(new HStack(
            new Lamp { IsVisible = !hasTabs }.State(() => Lamp),
            new TextBlock(() => hasTabs ? "App" : Session.App?.Name ?? "No app") { Kind = TextKind.LabelStrong, Wrapping = Drawing.Text.TextWrapping.NoWrap, Trimming = TextTrimming.End }.MaxWidth(() => (hasNames.Value ? 200 : isTight.Value ? 44 : 90) * TextScale),
            new Icon(Icons.ChevronDown) { Color = ThemeColor.InkFaint }) { Spacing = 7 }) { IsTool = true, Name = "App and recordings" };
        app.Clicked += (_, _) => _owner.Menu.Open(app);
        var places = new SegmentedControl<InspectorPlace>(_place, place => new HStack(
            new Icon(place == InspectorPlace.Tree ? Icons.Tree : Icons.ChartBar) { Color = place == InspectorPlace.Tree ? ThemeColor.Chart5 : ThemeColor.Chart2 },
            new TextBlock(GetName(place)).IsVisible(hasNames)) { Spacing = 6 }, InspectorPlace.Tree, InspectorPlace.TimeLine) { Name = "Places" }.OnChosen(e => Go(e.Value));

        // Also where only the icon is there.
        (places.Segments[0].Name, places.Segments[1].Name) = (GetName(InspectorPlace.Tree), GetName(InspectorPlace.TimeLine));
        var record = new ToggleButton(new HStack(
            new Icon(Icons.Record) { Color = ThemeColor.Fault },
            new TextBlock(() => Session.IsRecording ? "Recording" : "Record").IsVisible(hasNames)) { Spacing = 6 }).Name("Record frames and changes").IsOn(() => Session.IsRecording).IsEnabled(() => Session.CanAsk).OnToggled(_ => _owner.ToggleRecording());
        var messages = new Button(new HStack(
            new Icon(Icons.Warning) { Color = ThemeColor.CautionInk },
            new TextBlock(() => (Session.State?.Messages ?? 0).ToString("N0", CultureInfo.CurrentCulture))) { Spacing = 5 }) { Kind = ButtonKind.Quiet, Name = "Exceptions and warnings" }.Click(async () => await _owner.ShowMessagesAsync());
        var wide = new Button(new HStack(
            new Icon(Icons.Search) { Color = ThemeColor.InkFaint },
            new TextBlock(find.Text) { Color = ThemeColor.InkSoft }.Grow(1),
            new TextBlock(find.Gesture.ToString(_application.KeyboardStyle)) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch })
            .Name(find.Text).Click(() => _owner.OpenPalette()).Width(() => 240 * TextScale).IsVisible(hasText);
        // Beside the picture is the list itself.
        Popup? popup = null;
        var agents = new Button(new HStack(
            new ForEach<AgentEntry, int>(() => Session.Agents.Connected.Take(hasNames.Value ? 3 : 1), static entry => entry.Agent.Number, static entry => new AgentDrop().Agent(() => entry.Value.Agent), new HStack { Spacing = 2 }) { VerticalAlignment = VerticalAlignment.Center },
            new TextBlock(() => Session.Agents.Connected.Count.ToString(CultureInfo.CurrentCulture)) { VerticalAlignment = VerticalAlignment.Center }.IsVisible(() => !isTight.Value)) { Spacing = 5 })
        { Kind = ButtonKind.Quiet, Name = "Who is connected" }.IsVisible(hasAgents);
        agents.Clicked += (_, _) => (popup ??= new Popup(new ScrollViewer(AgentsView.Create(Session)) { MaxHeight = 360 }.Width(() => 260 * TextScale))).Open(agents);
        return new HStack(
            app,
            places.MinWidth(() => (hasNames.Value ? 190 : 80) * TextScale).IsVisible(() => Session.App is not null),
            new HStack().Grow(1),
            wide,
            Button.IconOnly(find).Kind(ButtonKind.Quiet).IsVisible(() => !hasText.Value && !(isTight.Value && Session.IsRecording)),
            agents,
            messages.IsVisible(() => Session.State?.Messages > 0 && hasNames.Value),
            record.IsVisible(() => Session is { App: not null, IsRecorded: false } && (!isTight.Value || Session.IsRecording))) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
    }
}
