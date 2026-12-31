// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Looks;
using Settings.Model;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace Settings.Views;

/// <summary>What an app decides about its settings.</summary>
public sealed record SettingsViewOptions
{
    /// <summary>Gets the pages that are written by hand, by the name of their group. Each other group gets a page from its schema.</summary>
    /// <example>
    /// <code>
    /// Pages = new Dictionary&lt;string, Func&lt;GroupEditor, SettingsPage&gt;&gt; { ["display"] = static group => new DisplayPage(group) }
    /// </code>
    /// </example>
    public IReadOnlyDictionary<string, Func<GroupEditor, SettingsPage>> Pages { get; init; } = new Dictionary<string, Func<GroupEditor, SettingsPage>>();

    /// <summary>Gets the icons of the groups, by their names.</summary>
    public IReadOnlyDictionary<string, IconData> Icons { get; init; } = new Dictionary<string, IconData>();

    /// <summary>
    /// Gets whether only a person can keep values that are tried, who has seen the question for a second, and whether a password that is not saved goes away when
    /// the user goes to another window. This is for the settings of a system, where another program must not answer.
    /// </summary>
    public bool NeedsPerson { get; init; }

    /// <summary>Gets the name of the group that is shown first, or <see langword="null"/> for the first one.</summary>
    public string? FirstGroup { get; init; }
}

/// <summary>All settings of a session: the list of the pages with a search at the side, and one page.</summary>
/// <remarks>It knows no window system and no source. An app puts it into a window, and asks <see cref="CanCloseAsync"/> before it closes.</remarks>
public sealed partial class SettingsView : Component
{
    // In units with texts of 100 %. Below, the list is a popup, and one plate has the whole window.
    private const double RoomForList = 640;

    // How long somebody has to see a question before the answer counts.
    private static readonly TimeSpan s_seenTime = TimeSpan.FromSeconds(1);

    private readonly SettingsViewOptions _options;
    private readonly Dictionary<GroupEditor, SettingsPage> _pages = [];
    private readonly BindableList<GroupEditor> _opened = [];
    private readonly State<string> _filter = new("");
    private readonly TextBox _search;
    private readonly State<string> _popupFilter = new("");
    private Popup? _popup;
    private Visual? _listPlace;
    private Window? _window;
    private SeenWatch? _seen;

    /// <summary>Initializes a new instance of the <see cref="SettingsView"/> class.</summary>
    /// <param name="session">The settings. All work with the source ends when the view leaves its window.</param>
    /// <param name="options">What the app decides.</param>
    public SettingsView(SettingsSession session, SettingsViewOptions options)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(options);
        (Session, _options) = (session, options);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        _search = CreateSearch(_filter);
        SaveCommand = CreateCommand(Icons.Save, static words => words.Save, () =>
        {
            Save(Page);
            return Task.CompletedTask;
        }, () => Page is { IsChanged: true, IsSaving: false } or { Progress: SaveProgress.NeedsConfirmation }, KeyGesture.Primary(Key.S));
        UndoCommand = CreateCommand(Icons.Undo, static words => words.Undo, () => StepAsync(isUndo: true), () => session.NextUndo is { Group.IsSaving: false }, KeyGesture.Primary(Key.Z));
        RedoCommand = CreateCommand(Icons.Redo, static words => words.Redo, () => StepAsync(isUndo: false), () => session.NextRedo is { Group.IsSaving: false }, KeyGesture.Primary(Key.Z, KeyModifiers.Shift));
        FindCommand = CreateCommand(Icons.Search, static words => words.FindSetting, () =>
        {
            Find();
            return Task.CompletedTask;
        }, () => Window is not null, KeyGesture.Primary(Key.F));
    }

    /// <summary>Gets the settings.</summary>
    public SettingsSession Session { get; }

    /// <summary>Gets the group whose page is shown.</summary>
    [Bindable]
    public partial GroupEditor? Page { get; private set; }

    /// <summary>Gets the command that saves the page that is shown. It belongs into the commands of the window, as the others do.</summary>
    public Command SaveCommand { get; }

    /// <summary>Gets the command that takes the last change back.</summary>
    public Command UndoCommand { get; }

    /// <summary>Gets the command that makes the last change again.</summary>
    public Command RedoCommand { get; }

    /// <summary>Gets the command that goes to the search.</summary>
    public Command FindCommand { get; }

    /// <summary>Gets whether the list of the pages is beside the page.</summary>
    private bool HasRoomForList => Window!.Size.Width >= RoomForList * TextScale;

    /// <summary>Gets how large the texts are. What holds texts grows with them.</summary>
    internal static double TextScale => Application.Current.Theme.TextScale;

    private SettingsWords Words => Session.Words;

    /// <summary>Shows the page of a group.</summary>
    /// <param name="group">The group.</param>
    public void Open(GroupEditor group) => Open(group, null, takesKeyboard: false);

    /// <summary>Shows a setting on its page, and gives it the keyboard.</summary>
    /// <param name="group">The group.</param>
    /// <param name="setting">The setting, or <see langword="null"/> for the first one of the group.</param>
    public void Open(GroupEditor group, Setting? setting) => Open(group, setting, takesKeyboard: true);

    /// <summary>Asks what to do with what is not saved.</summary>
    /// <returns>Whether the window can close.</returns>
    public async Task<bool> CanCloseAsync()
    {
        while (true)
        {
            while (Session.Groups.FirstOrDefault(static group => group.IsSaving) is { } saving)
            {
                // It can also be an undo that asks whether the old values work.
                Open(saving);
                await saving.WaitForEndAsync();
                if (saving.Notice is not null)
                {
                    return false;
                }
            }

            // Something else can have closed the window meanwhile, and then nobody is left to answer.
            if (Window is null)
            {
                return true;
            }

            // Somebody can have gone on writing while a question was open, so it looks again until nothing is left.
            var changed = Session.Groups.Where(static group => group.IsChanged).ToArray();
            if (changed.Length == 0)
            {
                return true;
            }

            var answer = await Dialog.AskAsync(this, Words.CloseQuestion, $"{Words.SomethingIsNotSaved}: {string.Join(", ", changed.Select(Words.GetGroupTitle))}", DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
            if (answer != DialogButton.Save)
            {
                return answer == DialogButton.Discard;
            }

            // All of them begin now, so what is written later was not part of the answer. Only one of them asks whether its new values work, because somebody has to see that.
            var asking = changed.FirstOrDefault(CanAsk);
            var groups = changed.Where(group => group == asking || !CanAsk(group)).ToArray();
            Open(asking ?? changed[0]);
            await Task.WhenAll(groups.Select(static group => group.SaveAsync()));
            if (Window is not null && groups.FirstOrDefault(static group => group.Notice is not null || group.HasProblem) is { } wrong)
            {
                Open(wrong, wrong.GetErrors().FirstOrDefault());
                return false;
            }
        }
    }

    private static bool CanAsk(GroupEditor group) => group.Schema?.Risk is SettingRisk.LosesConnection or SettingRisk.LosesScreen;

    /// <inheritdoc/>
    protected override Visual Build()
    {
        Open(Session.Groups);
        var pages = new ZStack(
            new ForEach<GroupEditor, string>(_opened, static group => group.Name, group => GetPage(group.Value).IsVisible(() => Page == group.Value), new ZStack()) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch },
            new If(() => Session.Groups.Count == 0, CreateNothing)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        var plate = new Plate(new EdgeLayout().Top(new If(() => !HasRoomForList, CreateListButton)).Center(pages)) { Padding = default }.FocusScope(FocusScope.Pane);
        var side = new Plate(CreateSide(_filter, _search, static () => { })) { IsQuiet = true, Padding = default }.MinWidth(static () => 180 * TextScale).MaxWidth(static () => 360 * TextScale).FocusScope(FocusScope.Pane).IsVisible(() => HasRoomForList);
        return new Splitter(side, plate) { Share = .25 };
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        Session.Saved += OnSaved;
        Session.NoticeGiven += OnNoticeGiven;
        _window = Window!;
        _window.StateChanged += OnWindowStateChanged;
        Watch(_window);
        if (_options.NeedsPerson)
        {
            var seen = _seen = _window.WatchSeen();
            Session.AcceptsAnswer = () => seen.IsAnsweredByPerson(s_seenTime);
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        Session.Saved -= OnSaved;
        Session.NoticeGiven -= OnNoticeGiven;
        _window!.StateChanged -= OnWindowStateChanged;
        _window = null;
        _seen?.Dispose();
        _seen = null;
        Session.IsWatched = false;
        Session.Dispose();
        base.OnDetached();
    }

    private TextBox CreateSearch(State<string> filter)
        => new TextBox { Prefix = new Icon(Icons.Search), IsClearable = true, HorizontalAlignment = HorizontalAlignment.Stretch }.Text(new Binding<string>(new SearchText(filter, TellFound), SearchAccessor.Default));

    /// <summary>Somebody who does not see the list hears what the search has found.</summary>
    private void TellFound(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            var found = Session.Search(text);
            Window?.Announce(found is [var first, ..]
                ? Words.GetFound(found.Count, $"{first.Title}, {first.Place}")
                : GetNothingFound(text));
        }
    }

    // Somebody can paste a whole file into the search.
    private string GetNothingFound(string text) => Words.GetNothingFound(VisibleText.Of(text, 100));

    private Command CreateCommand(IconData icon, Func<SettingsWords, string> text, Func<Task> execute, Func<bool> canExecute, KeyGesture gesture)
    {
        var command = new Command("", execute) { Icon = icon, CanExecute = canExecute, Gesture = gesture };
        command.Bind.Text.BindTo(new Computed<string>(() => text(Words)));
        return command;
    }

    private void Open(GroupEditor group, Setting? setting, bool takesKeyboard)
    {
        ArgumentNullException.ThrowIfNull(group);
        _popup?.Close();
        if (!_opened.Contains(group))
        {
            // A page that was opened once stays, with what somebody has written in its fields.
            _opened.Add(group);
        }

        Page = group;
        if (takesKeyboard)
        {
            GetPage(group).Focus(setting);
        }
    }

    /// <summary>Opens the first page as soon as the source has said which there are.</summary>
    private void Open(BindableList<GroupEditor> groups)
    {
        if (Page is null && groups.Count > 0)
        {
            Open(groups.FirstOrDefault(group => group.Name == _options.FirstGroup) ?? groups[0]);
        }
    }

    private SettingsPage GetPage(GroupEditor group)
    {
        if (!_pages.TryGetValue(group, out var page))
        {
            page = _options.Pages.GetValueOrDefault(group.Name)?.Invoke(group) ?? new SettingsPage(group);
            _pages.Add(group, page);
        }

        return page;
    }

    private void Find()
    {
        if (HasRoomForList)
        {
            _search.Focus();
        }
        else
        {
            OpenList();
        }
    }

    private void Save(GroupEditor? page)
    {
        if (page is { Progress: SaveProgress.NeedsConfirmation })
        {
            // The old values come back soon, and with Tab the way to the question can be long.
            _pages.GetValueOrDefault(page)?.FocusQuestion();
            return;
        }

        // The command does not wait for the end, or its key would not lead to the question. The group knows by itself whether it saves.
        _ = page?.SaveAsync();
    }

    private async Task StepAsync(bool isUndo)
    {
        if ((isUndo ? Session.NextUndo : Session.NextRedo) is { } step)
        {
            // Somebody has to see what changes, and the group can ask whether it works.
            Open(step.Group);
            await (isUndo ? Session.UndoAsync() : Session.RedoAsync());
        }
    }

    private void OnSaved(UndoStep step)
    {
        // What counts at once can be seen at once.
        if (!step.Group.SavesAtOnce)
        {
            Toast.Show(this, Words.SavedTitle, Session.NextUndo == step ? UndoCommand : null);
        }
    }

    /// <summary>Looks for changes that nobody has told only while somebody can see the window.</summary>
    private void Watch(Window window) => Session.IsWatched = (window.State & (WindowState.Hidden | WindowState.Covered)) == 0;

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        var window = (Window)sender!;
        Watch(window);
        if (_options.NeedsPerson && !window.IsActive)
        {
            foreach (var group in Session.Groups)
            {
                group.ForgetPasswords();
            }
        }
    }

    private void OnNoticeGiven(GroupEditor group, string text)
    {
        Window?.Announce(text, isUrgent: true);
        var page = _pages.GetValueOrDefault(group);
        page?.ShowMessages();

        // Save cannot be used while the question is asked, so nobody needs the keyboard there. A field keeps it, because somebody can be writing.
        if (group == Page && group.Progress == SaveProgress.NeedsConfirmation && Window?.FocusedVisual is { IsEffectivelyEnabled: false })
        {
            page?.FocusQuestion();
        }
    }

    /// <summary>The search, and below it the pages or what the search has found.</summary>
    private EdgeLayout CreateSide(State<string> filter, TextBox search, Action opened)
    {
        search.Name(() => Words.FindSetting).Placeholder(() => Words.FindSetting);

        // Enter takes the first one.
        search.OnSubmitted(_ =>
        {
            if (Session.Search(filter.Value) is [var first, ..])
            {
                Choose(first);
            }
        });
        var pages = new ForEach<GroupEditor, string>(Session.Groups, static group => group.Name, group => CreatePlace(group.Value, () =>
        {
            opened();
            Open(group.Value);
        }), new VStack { HorizontalAlignment = HorizontalAlignment.Stretch }.FocusScope(FocusScope.Group));
        var results = new ForEach<FoundSetting, (GroupEditor, Setting?)>(() => Session.Search(filter.Value), static item => (item.Group, item.Setting), item => CreateResult(item, Choose), new VStack { HorizontalAlignment = HorizontalAlignment.Stretch }.FocusScope(FocusScope.Group));
        var list = new VStack(
            new If(() => string.IsNullOrWhiteSpace(filter.Value), () => pages, () => results) { KeepsContent = true },
            new TextBlock(() => GetNothingFound(filter.Value)).Color(ThemeColor.InkFaint).Margin(8).IsVisible(() => !string.IsNullOrWhiteSpace(filter.Value) && Session.Search(filter.Value).Count == 0)) { Padding = new InsetsF64(8, 0, 8, 8), HorizontalAlignment = HorizontalAlignment.Stretch };
        return new EdgeLayout().Top(new VStack(search) { Padding = new InsetsF64(8, 8, 8, 4), HorizontalAlignment = HorizontalAlignment.Stretch }).Center(new ScrollViewer(list));

        void Choose(FoundSetting found)
        {
            opened();
            filter.Value = "";
            Open(found.Group, found.Setting);
        }
    }

    private VStack CreatePlace(GroupEditor group, Action open) => new(
        new TextBlock(() => group.Section is { } section ? Words.GetSection(section) : "") { Kind = TextKind.Overline }.Color(ThemeColor.InkFaint).Margin(new InsetsF64(8, 14, 8, 6)).IsVisible(() => IsFirstOfSection(group)),
        new Button(new HStack(
            new Icon(_options.Icons.GetValueOrDefault(group.Name) ?? Icons.Settings),
            new TextBlock(() => Words.GetGroupTitle(group)).Grow(1),
            new If(() => group.Notice is not null, () => new Icon(Icons.Warning).Color(ThemeColor.CautionInk)),
            new If(() => group.Notice is null && group.IsChanged && !group.SavesAtOnce, () => new Icon(Icons.Edit).Color(ThemeColor.InkSoft).Name(() => Words.NotSaved))) { Spacing = 8 })
            .Kind(ButtonKind.Quiet).Name(() => GetPlaceName(group)).IsChecked(() => Page == group).Click(open).HorizontalAlignment(HorizontalAlignment.Stretch).Use(PlaceButton.Default)) { HorizontalAlignment = HorizontalAlignment.Stretch };

    private string GetPlaceName(GroupEditor group)
    {
        // Who does not see the sign hears it.
        var title = Words.GetGroupTitle(group);
        return group.IsChanged && !group.SavesAtOnce ? $"{title}, {Words.NotSaved}" : title;
    }

    private bool IsFirstOfSection(GroupEditor group)
    {
        var index = Session.Groups.IndexOf(group);
        return group.Section is not null && (index <= 0 || Session.Groups[index - 1].Section != group.Section);
    }

    private static Button CreateResult(State<FoundSetting> found, Action<FoundSetting> choose)
        => new Button(new VStack(new TextBlock(() => found.Value.Title), new TextBlock(() => found.Value.Place) { Kind = TextKind.BodySmall }.Color(ThemeColor.InkFaint).IsVisible(() => found.Value.Place.Length > 0)))
            .Click(() => choose(found.Value)).HorizontalAlignment(HorizontalAlignment.Stretch).Use(PlaceButton.Default);

    private HStack CreateListButton()
    {
        var button = new Button(new HStack(new Icon(Icons.Menu), new TextBlock(() => Words.AllPages)) { Spacing = 8 }) { Kind = ButtonKind.Quiet };
        button.Click(OpenList);
        var place = new HStack(button) { Padding = new InsetsF64(8, 8, 8, 0) };
        _listPlace = place;
        return place;
    }

    private void OpenList()
    {
        // The list has just lost its room, and the button comes with the next frame.
        if (_listPlace is not { Window: not null } place)
        {
            return;
        }

        // What somebody has looked for last time would hide the pages.
        _popupFilter.Value = "";
        _popup ??= new Popup(new VStack(CreateSide(_popupFilter, CreateSearch(_popupFilter), () => _popup!.Close())) { MaxHeight = 480 }.Width(static () => 260 * TextScale)) { Padding = default };

        // Its place goes when there is room for the list, and the popup with it. At the button itself, Enter in the search would press it when the popup closes.
        _popup.Open(place);
    }

    private Visual CreateNothing() => new VStack(
        new TextBlock(() => Session.Failure is { } failure ? Words.GetReason(Words.SourceIsAway, failure) : Words.Loading).Color(ThemeColor.InkSoft),
        new Button(new TextBlock(() => Words.TryAgain)) { HorizontalAlignment = HorizontalAlignment.Start }.Click(() => _ = LoadAsync()).IsVisible(() => Session.Failure is not null)) { Spacing = 8, Padding = new InsetsF64(20, 16) };

    /// <summary>Reads the settings, and shows the first page.</summary>
    /// <returns>A task that ends when the pages are known.</returns>
    public async Task LoadAsync()
    {
        await Session.LoadAsync();
        Open(Session.Groups);
    }

    private sealed record SearchText(State<string> Filter, Action<string> Written);

    /// <summary>The text of a search, which tells when somebody has changed it.</summary>
    private sealed class SearchAccessor() : BindingAccessor<string>("Search", isReadOnly: false, isCorrected: false)
    {
        public static readonly SearchAccessor Default = new();

        public override string GetValue(object owner) => ((SearchText)owner).Filter.Value;

        public override void SetValue(object owner, string value)
        {
            var search = (SearchText)owner;
            search.Filter.Value = value;
            search.Written(value);
        }
    }
}
