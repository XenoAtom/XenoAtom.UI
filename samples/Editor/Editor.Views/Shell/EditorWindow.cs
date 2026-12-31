// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using Editor.Model;
using Editor.Views;
using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Editor.Shell;

/// <summary>The window of the app: the folder and what runs in the title, the texts in the middle, and tools around them that the user puts where they should be.</summary>
public sealed class EditorWindow
{
    internal const string WriteLayout = "Write";
    internal const string RunLayout = "Run";

    internal static readonly DockKey FilesKey = "files";
    internal static readonly DockKey SearchKey = "search";
    internal static readonly DockKey ChangesKey = "changes";
    internal static readonly DockKey OutlineKey = "outline";
    internal static readonly DockKey ProblemsKey = "problems";
    internal static readonly DockKey OutputKey = "output";

    // In units with texts of 100 %. A smaller window folds its sides, one after the other. An icon at the edge shows a tool above the text then.
    private const double RoomForRight = 1040;
    private const double RoomForLeft = 720;
    private const double RoomForBottom = 520;
    private const double RoomForField = 900;
    private const double FieldWidth = 300;
    private const double LeadWidth = 220;
    private const double Seam = 3;
    private const int MostTargets = 20;

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan s_saveDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_lastSave = TimeSpan.FromSeconds(2);

    private readonly Application _application = Application.Current;
    private readonly EditorSession _session;
    private readonly EditorContext _context;
    private readonly Window _window;
    private readonly DockView _dock;
    private readonly EditorDocuments _documents;
    private readonly Dictionary<DockKey, DockPane> _tools;
    private readonly BindableList<FoldedSide> _folded = [];
    private readonly Computed<double> _room;
    private readonly SidePlate _tree;
    private readonly FindPane _find;
    private readonly OutlinePane _outline;
    private readonly ChangesPane _changes;
    private readonly ProblemPane _problems;
    private readonly EditorStore? _store;
    private readonly State<bool> _isReady = new(false);
    private readonly CommandPalette _palette = new();
    private readonly FilePalette _files;
    private readonly PlaceTrail _trail;
    private readonly State<int> _trailVersion = new(0);
    private int _going;

    // The layout from which a run has taken the window, until it is back there.
    private string? _beforeRun;

    private string? _saved;
    private Task _write = Task.CompletedTask;
    private bool _isSaving;

    private EditorWindow(IDisk disk, EditorStore? store, string? folder)
    {
        _store = store;
        _session = new EditorSession(disk, _application.TimeProvider);
        _window = new Window("Editor") { Width = 1500, Height = 900, MinWidth = 420, MinHeight = 320, PlacementKey = "main", Background = ThemeColor.Chassis };
        _window.Title(() => _session.Folder is { } open ? VisibleText.Of($"{ActiveFile?.Name ?? "Editor"} - {open.Name}") : "Editor");
        _context = new EditorContext(_session, _window);
        _room = new Computed<double>(() => _window.Size.Width / _context.TextScale);
        _dock = new DockView(CreatePane) { Name = "panes" };
        _documents = new EditorDocuments(_context, _dock, way =>
        {
            _dock.Show(FilesKey);
            _ = _tree!.RevealAsync(way);
        });
        _context.Commands = CreateCommands();
        _tree = new SidePlate(_context, () => Active?.Text, (path, stays) => Open(path, stays, takesFocus: stays));
        _find = new FindPane(_context, OpenLine);
        _outline = new OutlinePane(_context, () => ActiveFile, GoToPart);
        _changes = new ChangesPane(_context, OpenChange);
        _problems = new ProblemPane(_context, OpenProblem);
        _files = new FilePalette(_context, OpenAt);
        _trail = new PlaceTrail(_application.TimeProvider);
        _tools = CreateTools();
        _session.Told += (text, action, run) => _context.Say(text, action is null ? null : new Command(action, run!));
        _documents.Closed += text =>
        {
            _trail.Close(text);
            _trailVersion.Value++;
        };

        _dock.EmptyContent = new EmptySide(_context, (path, stays) => Open(path, stays));
        _dock.AddLayout(WriteLayout, new DockLayout(new DockGroup())
            .WithTools(DockSide.Left, new DockGroup(FilesKey, ChangesKey), 250)
            .WithTools(DockSide.Right, new DockGroup(OutlineKey, SearchKey), 280)
            .WithTools(DockSide.Bottom, new DockGroup(ProblemsKey, OutputKey), 200).Fold(DockSide.Bottom, true));
        _dock.AddLayout(RunLayout, new DockLayout(new DockGroup())
            .WithTools(DockSide.Left, new DockGroup(FilesKey, ChangesKey), 250).Fold(DockSide.Left, true)
            .WithTools(DockSide.Right, new DockGroup(OutlineKey, SearchKey), 280).Fold(DockSide.Right, true)
            .WithTools(DockSide.Bottom, DockSplit.Row(new DockGroup(OutputKey), new DockGroup(ProblemsKey)), 320)
            .WithCorners(DockCorners.Bottom));
        _dock.Closing += async e => e.IsCanceled = !await CanCloseAsync(e.Panes);

        var body = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Margin = new InsetsF64(Seam, 0, Seam, 0) }
            .Bottom(CreateStatus().IsVisible(() => !IsStart))

            // The dock is always there, because it also says what has closed when nothing is open any more.
            .Center(new ZStack(
                _dock.IsVisible(() => !IsStart),
                new If(() => IsStart, () => new Plate(new If(() => _isReady.Value, () => new StartView(_context, OpenFolder, OpenLast)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }) { Padding = default })
                { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch })
            { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });

        // A disk that is only played has no place for the files of the computer.
        Visual all = _session.Disk.IsOfComputer
            ? new DropZone("Let go to open it") { Hint = "A folder, or files", Icon = Icons.FolderOpen, IsOverlay = true, Content = body }.TakeFiles(OpenAll)
            : body;
        _window.TitleBar = CreateTitle();
        _window.Content = new ZStack(all, _files.Anchor) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        _window.StateChanged += (_, _) =>
        {
            if (_window.IsActive)
            {
                _session.CheckTexts();
            }
        };

        _window.Closing += async e => e.IsCanceled = !await CanCloseAsync();
        _window.Closed += (_, _) => End();

        // Some tools are there only with a folder, and with programs that find it.
        _window.Watch(() => (_session.Folder is null, _session.Run is null), _ =>
        {
            foreach (var key in _tools.Keys)
            {
                _dock.Refresh(key);
            }
        });
        _window.Watch(() => (_dock.LayoutName, _room.Value >= RoomForLeft, _room.Value >= RoomForRight, _window.Size.Height / _context.TextScale >= RoomForBottom, _isReady.Value), state =>
        {
            // What the last time has left comes first.
            if (state is { LayoutName: { } name, Item5: true })
            {
                Fit(name, DockSide.Left, state.Item2);
                Fit(name, DockSide.Right, state.Item3);
                Fit(name, DockSide.Bottom, state.Item4);
            }
        });

        // The keys work in the text whenever they work nowhere else.
        _window.Watch(() => _window.FocusedVisual is null && Active is not null, isLost =>
        {
            if (isLost && _dock.ActiveDocument is { } pane && _dock.Layout.WindowOf(pane.Key) is null)
            {
                _dock.Show(pane.Key);
            }
        });
        _window.Watch(GetPlace, place =>
        {
            if (place is not null && _going == 0)
            {
                _trail.Visit(place);
                _trailVersion.Value++;
            }
        });
        if (folder is not null)
        {
            OpenFolder(folder);
        }

        Start(hasFolder: folder is not null);
    }

    internal EditorSession Session => _session;

    internal EditorContext Context => _context;

    internal DockView Dock => _dock;

    internal EditorDocuments Documents => _documents;

    internal SidePlate Tree => _tree;

    internal FindPane Find => _find;

    internal OutlinePane Outline => _outline;

    internal ChangesPane Changes => _changes;

    internal ProblemPane Problems => _problems;

    internal FilePalette Files => _files;

    /// <summary>Gets whether all of the last time is there again.</summary>
    internal bool IsReady => _isReady.Value;

    /// <summary>Gets the text in which the keys work, or have worked last, or <see langword="null"/>.</summary>
    internal FileView? Active => _documents.Active;

    /// <summary>Gets the file of the active tab, which can also be one with its changes.</summary>
    private IOutlined? ActiveFile => Active ?? (IOutlined?)_documents.ActiveChanges;

    private bool HasFolder => _session.Folder is not null;

    /// <summary>Gets whether nothing is open.</summary>
    private bool IsStart => _session.Folder is null && _documents.IsEmpty;

    /// <summary>Creates the window.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="store">The folder of the app, or <see langword="null"/> when nothing is kept for the next start.</param>
    /// <param name="folder">The folder that opens, or <see langword="null"/> for the one of the last time.</param>
    /// <returns>The window.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="disk"/> is <see langword="null"/>.</exception>
    public static Window Create(IDisk disk, EditorStore? store, string? folder) => Create(disk, store, folder, out _);

    internal static Window Create(IDisk disk, EditorStore? store, string? folder, out EditorWindow editor)
    {
        ArgumentNullException.ThrowIfNull(disk);
        editor = new EditorWindow(disk, store, folder);
        return editor._window;
    }

    /// <summary>Opens a file.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="stays">Whether its tab stays when the next file is opened.</param>
    /// <param name="takesFocus">Whether the keyboard goes to its text.</param>
    internal FileView Open(string path, bool stays = true, bool takesFocus = true) => Open(_session.Open(path), stays, takesFocus);

    /// <summary>Opens a folder in the place of the one that is open.</summary>
    internal void OpenFolder(string path)
    {
        _documents.CloseUnchanged();
        _tree.Expanded.Clear();
        _session.OpenFolder(path);
    }

    internal void CloseFolder()
    {
        _documents.CloseUnchanged();
        _session.CloseFolder();
    }

    /// <summary>Gets whether somebody can see a tool now.</summary>
    internal bool IsSeen(DockKey key)
        => _dock.Layout is var layout && layout.GroupOf(key) is { IsFolded: false } group && group.Selected == key && layout.Find(key) is { IsClosed: false } && (layout.Maximized is not { } large || layout.GroupOf(large) == group) && _dock.Find(key) is not null;

    /// <summary>Saves all files, and builds or tests the folder.</summary>
    internal async Task RunAsync(RunKind kind)
    {
        if (_session.Run is not { Target: not null } run)
        {
            return;
        }

        // The programs read the files, and not what is in the window.
        foreach (var text in _session.Texts.Where(static text => text is { Path: not null, IsChanged: true }).ToArray())
        {
            if (_session.Texts.Contains(text) && !await SaveAsync(text))
            {
                return;
            }
        }

        // The folder can have closed during the saves.
        if (_session.HasEnded || run != _session.Run)
        {
            return;
        }

        if (_session.Options.FollowsRuns && _dock.LayoutName != RunLayout)
        {
            _beforeRun = _dock.LayoutName;
            _dock.ShowLayout(RunLayout);
        }

        var isRight = await run.RunAsync(kind);
        if (_session.HasEnded || run != _session.Run)
        {
            return;
        }

        // Who has gone to another layout meanwhile stays there, and so does who has something to repair.
        if (isRight && _beforeRun is { } before)
        {
            _beforeRun = null;
            if (_dock.LayoutName == RunLayout)
            {
                _dock.ShowLayout(before);
            }
        }
        else if (run.State == RunState.Failed && !IsSeen(ProblemsKey))
        {
            _tools[ProblemsKey].WantsAttention = true;
        }
    }

    private FileView Open(OpenText text, bool stays, bool takesFocus)
    {
        var view = _documents.Open(text, stays, takesFocus);
        _session.Touch(text);
        return view;
    }

    /// <summary>Opens what somebody has dropped on the window: a folder in the place of the open one, and each file.</summary>
    private async void OpenAll(FileList files)
    {
        foreach (var file in files)
        {
            if (file.Path is { } path && !_session.HasEnded)
            {
                if (await IsFolderAsync(path))
                {
                    OpenFolder(path);
                }
                else
                {
                    Open(path);
                }
            }
        }
    }

    private void OpenLast(string folder, string way)
    {
        OpenFolder(folder);
        Open(_session.Folder!.GetPath(way));
    }

    /// <summary>Says what a pane is: a tool, or a text.</summary>
    private DockPane? CreatePane(DockKey key)
    {
        if (!_tools.TryGetValue(key, out var tool))
        {
            return _documents.Create(key);
        }

        return key.Name switch
        {
            "files" or "search" => HasFolder,
            "changes" or "output" => _session.Run is not null,
            _ => true,
        } ? tool : null;
    }

    private Dictionary<DockKey, DockPane> CreateTools()
    {
        var output = new OutputPane(_context);
        return new Dictionary<DockKey, DockPane>
        {
            [FilesKey] = new DockPane("Files", () => _tree.Visual) { Icon = Icons.Folder, Tint = ThemeColor.Signal },
            [ChangesKey] = new DockPane("Changes", () => _changes.List) { Icon = Icons.Branch, Tint = ThemeColor.Chart2, Tools = _changes.Tools }
                .Badge(() => _session.Changes?.Status is { Changes.Length: > 0 and var count } ? $"{count}" : null).IsBusy(() => _session.Changes?.IsReading == true),
            [OutlineKey] = new DockPane("Outline", () => _outline.List) { Icon = Icons.Tree, Tint = ThemeColor.Chart5 },
            [SearchKey] = new DockPane("Search", () => _find.Visual) { Icon = Icons.Search, Tint = ThemeColor.Accent, Tools = _find.Tools, MinWidth = 260 }.IsBusy(() => _find.Search is { IsRunning: true }),
            [ProblemsKey] = new DockPane("Problems", () => _problems.List) { Icon = Icons.Warning, Tint = ThemeColor.Caution }
                .Badge(() => _problems.ErrorCount + _problems.WarningCount is > 0 and var count ? $"{count}" : null),
            [OutputKey] = new DockPane("Output", () => output) { Icon = Icons.Terminal, Tint = ThemeColor.Ok, Tools = Button.IconOnly(_context.Commands.Stop).Kind(ButtonKind.Quiet).IsVisible(() => IsRunning) }
                .IsBusy(() => IsRunning),
        };
    }

    private bool IsRunning => _session.Run is { State: RunState.Running };

    /// <summary>Folds a side for which the window has no room, and brings it back when there is some again. What the user has folded stays so.</summary>
    private void Fit(string layout, DockSide side, bool hasRoom)
    {
        var fold = new FoldedSide(layout, side);
        if (hasRoom)
        {
            if (_folded.Remove(fold))
            {
                _dock.Layout = _dock.Layout.Fold(side, false);
            }
        }
        else if (!_folded.Contains(fold) && _dock.Layout.Fold(side, true) is var next && !next.Equals(_dock.Layout))
        {
            _folded.Add(fold);
            _dock.Layout = next;
        }
    }

    /// <summary>Gets where the user is, or <see langword="null"/> while a file is still read. While somebody writes what to find in a file, the caret runs through matches that nobody has asked for.</summary>
    private TextPlace? GetPlace() => Active is { Text: { Document.IsLoading: false } text } view && (view.Editor.IsFocused || view.Editor.SearchStatus == TextSearchStatus.None)
        ? new TextPlace(text, text.Path, view.Editor.Line, view.Editor.Column)
        : null;

    // Like a handler of an event: nobody waits for the end.
    private async void GoTo(TextPlace? place)
    {
        if (place is null)
        {
            return;
        }

        // The way to a place is none that somebody wants to come back to.
        _going++;
        var text = place.Text is { } open && _session.Texts.Contains(open) ? open : place.Path is { } path ? _session.Open(path) : null;
        if (text is not null)
        {
            await EditorDocuments.GoToAsync(Open(text, stays: false, takesFocus: true), place.Line, place.Column);
        }

        _trailVersion.Value++;
        _application.Dispatcher.Post(() => _going--);
    }

    private void GoToPart(int line, bool takesFocus)
    {
        if (Active is { } view)
        {
            GoTo(Open(view.Text, stays: false, takesFocus), line, 1);
        }
        else if (_documents.ActiveChanges is { } changes)
        {
            // One look stays in the changes, and two clicks open the file.
            if (takesFocus && _session.Folder is { } folder)
            {
                GoTo(Open(folder.GetPath(changes.Way)), line, 1);
            }
            else
            {
                changes.GoTo(line);
            }
        }
    }

    private void OpenProblem(ProblemPane.Row problem, bool takesFocus)
    {
        if ((problem.Source ?? (problem.Path is { } path ? _session.Open(path) : null)) is not { } text)
        {
            return;
        }

        var view = Open(text, stays: false, takesFocus);
        if (problem.Line > 0)
        {
            GoTo(view, problem.Line, problem.Column);
        }
    }

    /// <summary>One look shows what is different, and two clicks open the file. Of a new one all is different.</summary>
    private void OpenChange(GitChange change, bool wantsFile)
    {
        if (_session.Folder is { } folder && change.Kind != GitChangeKind.Deleted && (wantsFile || change.Kind == GitChangeKind.New))
        {
            Open(folder.GetPath(change.Way), wantsFile, wantsFile);
        }
        else
        {
            _documents.OpenChanges(change);
        }
    }

    /// <summary>Asks once what becomes of the changes in all texts whose last pane closes.</summary>
    private Task<bool> CanCloseAsync(IReadOnlyList<DockPane> panes) => CanLoseAsync(async () =>
    {
        await WaitForSavesAsync(() => _documents.GetLast(panes));
        return _documents.GetLast(panes).Where(static text => text.IsChanged);
    });

    /// <summary>A window that closes asks only about what would be lost.</summary>
    private Task<bool> CanCloseAsync() => CanLoseAsync(async () =>
    {
        // A disk that does not answer must not hold the window for ever. The file has its old text or the new one then, and never a part.
        var patience = Task.Delay(s_patience, _session.Time);
        IReadOnlyList<OpenText> lost;
        do
        {
            await Task.WhenAny(WaitForSavesAsync(() => _session.Texts), patience);
            lost = await _session.KeepAllAsync();
        }
        while (_session.Texts.Any(static text => text.IsSaving) && !patience.IsCompleted);
        return lost;
    });

    /// <summary>Waits until no text is written any more. The user can save one while another one is waited for.</summary>
    private static async Task WaitForSavesAsync(Func<IEnumerable<OpenText>> getTexts)
    {
        while (getTexts().Where(static text => text.IsSaving).ToArray() is { Length: > 0 } texts)
        {
            await Task.WhenAll(texts.Select(static text => text.WaitAsync()));
        }
    }

    /// <summary>Asks about texts until nothing is left that nobody has decided about. The user can go on to write in each of them while the disk works.</summary>
    /// <param name="findAsync">Finds the texts whose changes are lost now.</param>
    private async Task<bool> CanLoseAsync(Func<Task<IEnumerable<OpenText>>> findAsync)
    {
        var discarded = new Dictionary<OpenText, TextState>();
        while ((await findAsync()).Where(text => !discarded.TryGetValue(text, out var state) || state != text.State).ToArray() is { Length: > 0 } texts)
        {
            if (!await AskAsync(texts, discarded))
            {
                return false;
            }
        }

        return true;
    }

    private async Task<bool> AskAsync(OpenText[] texts, Dictionary<OpenText, TextState> discarded)
    {
        // Something else can have closed the window while a text was written, and then nobody is left to answer.
        if (_session.HasEnded)
        {
            return false;
        }

        var (question, details) = texts is [var one]
            ? (one.Outside == OutsideChange.Gone ? $"Write {VisibleText.Of(one.Name)} again?" : $"Save the changes in {VisibleText.Of(one.Name)}?", one.Outside == OutsideChange.Gone ? "The file is not on the disk any more. This is the only copy of its text." : "Nobody can bring them back later.")
            : ($"Save the changes in {texts.Length} files?", string.Join(", ", texts.Take(6).Select(static text => VisibleText.Of(text.Name))) + (texts.Length > 6 ? " and others" : ""));
        var answer = await Dialog.AskAsync(_window.Content!, question, details, DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
        if (answer == DialogButton.Discard)
        {
            // Only what is there now. Who goes on to write in one of them is asked again.
            foreach (var text in texts)
            {
                discarded[text] = text.State;
            }

            return true;
        }

        if (answer != DialogButton.Save)
        {
            return false;
        }

        foreach (var text in texts)
        {
            // The user can have closed it meanwhile, and its changes with it.
            if (_session.Texts.Contains(text) && !await SaveAsync(text))
            {
                return false;
            }
        }

        return true;
    }

    private void OpenLine(FoundLine line, bool stays) => Select(Open(line.File.Path, stays, takesFocus: stays), line);

    // Like a handler of an event: nobody waits for the end.
    private static async void Select(FileView view, FoundLine line)
    {
        try
        {
            await view.Text.Document.Loading;
        }
        catch (Exception)
        {
            // The view says why it cannot be read.
            return;
        }

        var document = view.Text.Document;
        if (line.Index < document.LineCount)
        {
            var (place, match) = (document.GetLine(line.Index), line.Matches[0]);
            var start = Math.Min(place.End, place.Start + match.Start);
            view.Editor.SelectRange(start, Math.Min(place.End, start + match.Length));
        }
    }

    private TitleBar CreateTitle()
    {
        var bar = new TitleBar { Title = "", HorizontalAlignment = HorizontalAlignment.Stretch };
        var commands = _context.Commands;
        var field = new Button(new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(new Icon(Icons.Search) { Color = ThemeColor.InkFaint, VerticalAlignment = VerticalAlignment.Center })
            .Right(new KeyCap(commands.GoToFile.Gesture) { VerticalAlignment = VerticalAlignment.Center })
            .Center(new TextBlock("Go to a file") { Color = ThemeColor.InkFaint, MaxLines = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(8, 0) })) { Name = "Go to a file", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }
            .Width(() => FieldWidth * _context.TextScale).Click(GoToFile);
        var hasField = new Computed<bool>(() => HasFolder && _room.Value >= RoomForField);
        var layouts = new SegmentedControl<string>(new Computed<string>(() => _dock.LayoutName ?? WriteLayout), WriteLayout, RunLayout) { Name = "Layout", VerticalAlignment = VerticalAlignment.Center }
            .OnChosen(e => _dock.ShowLayout(e.Value));
        bar.Content = new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Left(CreateLead())
            .Right(new HStack(
                new ToolBar(commands.GoToFile).VerticalAlignment(VerticalAlignment.Center).IsVisible(() => HasFolder && !hasField.Value),
                CreateRunButton().VerticalAlignment(VerticalAlignment.Center).IsVisible(() => _session.Run?.Target is not null && !IsRunning),
                new Button(commands.Stop) { VerticalAlignment = VerticalAlignment.Center }.IsVisible(() => IsRunning),
                layouts.IsVisible(() => _session.Run is not null && hasField.Value),
                new ToolBar(commands.FindInFiles, commands.RunCommand).VerticalAlignment(VerticalAlignment.Center).IsVisible(() => HasFolder)) { Spacing = 10 })
            .Center(field.IsVisible(() => hasField.Value));
        return bar;
    }

    /// <summary>Makes the button that builds, with the tests and all projects in its list.</summary>
    private SplitButton CreateRunButton()
    {
        var menu = new Menu();
        menu.Add(new MenuItem(_context.Commands.Test));
        menu.Add(new MenuSeparator());
        menu.Add(new ForEach<string, string>(() => _session.Run?.Targets.Take(MostTargets) ?? [], static way => way, way => new MenuItem(new Command(VisibleText.Of(way.Value), () => _session.Run?.Target = way.Value) { CheckedWhen = () => _session.Run?.Target == way.Value })));
        return new SplitButton(_context.Commands.Build, menu) { MenuName = "What to build" };
    }

    /// <summary>Makes the button with the open folder, which has the others in a list.</summary>
    private Button CreateLead()
    {
        var button = new Button(new HStack(
            Drawing.ForFolder(_context, static () => true, static () => ThemeColor.Accent).IsVisible(() => HasFolder),
            new TextBlock(() => VisibleText.Of(_session.Folder?.Name ?? "Editor")) { Kind = TextKind.Subheading, MaxLines = 1, Trimming = TextTrimming.End },
            new Icon(Icons.ChevronDown) { Color = ThemeColor.InkFaint }) { Spacing = 7 }) { Name = "Open folder", Kind = ButtonKind.Quiet, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(-6, 0, 0, 0) }.MaxWidth(() => LeadWidth * _context.TextScale);
        return button.Click(() =>
        {
            var menu = new Menu();
            foreach (var recent in _session.Recent.Where(recent => recent.Path != _session.Folder?.Path))
            {
                menu.Add(new MenuItem(new Command(VisibleText.Of(recent.Name), () => OpenFolder(recent.Path)) { Icon = Icons.Folder }));
            }

            if (_session.Recent.Count > (HasFolder ? 1 : 0))
            {
                menu.Add(new MenuSeparator());
            }

            menu.Add(new MenuItem(_context.Commands.OpenFolder));
            menu.Add(new MenuItem(new Command("Close the folder", CloseFolder) { CanExecute = () => HasFolder }));
            menu.Open(button);
        });
    }

    private Visual CreateStatus()
    {
        var view = new Computed<FileView?>(() => Active);
        var branch = new HStack(new Icon(Icons.Branch) { Color = ThemeColor.InkFaint }, new TextBlock(() => VisibleText.Of(_session.Folder?.Branch ?? "")) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft }) { Spacing = 5, Margin = new InsetsF64(6, 0) };
        var place = new StatusItem(new Command("Go to a line", () => view.Value?.Do(static editor => editor.ShowLineBar())) { CanExecute = () => view.Value is { HasText: true } }).Text(() => view.Value is { HasText: true, Editor: var editor } ? $"{editor.Line}:{editor.Column}" : "");
        var indent = CreateChoice("Indent", () => view.Value?.Text.Indent.Text, [.. ((Indent[])[new(2, false), new(3, false), new(4, false), new(8, false), new(4, true)]).Select(choice => (choice.Text, (Func<OpenText, bool>)(text => text.Indent == choice || (choice.HasTabs && text.Indent.HasTabs)), (Action<OpenText>)(text => text.Indent = choice)))]);
        var encoding = CreateChoice("Encoding, for the next save", () => view.Value?.Text.Document.Format is { } format ? GetName(format) : null, [.. ((TextFormat[])[new(TextEncoding.Utf8, false, default), new(TextEncoding.Utf8, true, default), new(TextEncoding.Utf16, true, default), new(TextEncoding.Latin1, false, default)]).Select(choice => (GetName(choice), (Func<OpenText, bool>)(text => text.Document.Format with { LineBreak = default } == choice), (Action<OpenText>)(text => text.Document.Format = choice with { LineBreak = text.Document.Format.LineBreak })))]);
        var lines = CreateChoice("Ends of the lines", () => view.Value?.Text.Document.Format.LineBreak switch { LineBreak.CarriageReturnLineFeed => "CRLF", LineBreak.CarriageReturn => "CR", LineBreak.LineFeed => "LF", _ => null }, [
            ("LF, as on macOS and Linux", static text => text.Document.Format.LineBreak == LineBreak.LineFeed, static text => text.SetLineBreak(LineBreak.LineFeed)),
            ("CRLF, as on Windows", static text => text.Document.Format.LineBreak == LineBreak.CarriageReturnLineFeed, static text => text.SetLineBreak(LineBreak.CarriageReturnLineFeed))]);
        var count = new Computed<(int Errors, int Warnings)>(() => (_problems.ErrorCount, _problems.WarningCount));
        var problems = new StatusItem(_context.Commands.ShowProblems).Text(() => count.Value is (0, 0) ? "No problems" : EditorContext.GetCount(count.Value.Errors + count.Value.Warnings, "problem", "problems")).Lamp(() => count.Value.Errors > 0 ? LampState.Fault : count.Value.Warnings > 0 ? LampState.Caution : LampState.Ok);
        var run = new StatusItem(_context.Commands.ShowOutput).Text(() => _session.Run is { } run ? OutputPane.GetState(run) : "").Lamp(() => _session.Run?.State switch { RunState.Running => LampState.Busy, RunState.Failed => LampState.Fault, RunState.Succeeded => LampState.Ok, _ => LampState.Off });
        var kind = new StatusItem("").Text(() => view.Value?.Text.Kind.Name ?? "");
        return new StatusBar(branch.IsVisible(() => _session.Folder?.Branch is not null), problems.IsVisible(() => count.Value is not (0, 0) || IsSeen(ProblemsKey) || view.Value?.Text.Kind.Checker is not null), run.IsVisible(() => _session.Run is { State: not RunState.None }))
            .End(place.IsVisible(() => view.Value is not null), indent.IsVisible(() => view.Value is not null), encoding.IsVisible(() => view.Value is not null), lines.IsVisible(() => view.Value is not null), kind.IsVisible(() => view.Value is not null));

        // What the bar says is also where somebody changes it.
        StatusItem CreateChoice(string name, Func<string?> get, (string Name, Func<OpenText, bool> IsChosen, Action<OpenText> Choose)[] choices)
        {
            StatusItem item = null!;
            return item = new StatusItem(new Command(name, () =>
            {
                var menu = new Menu();
                foreach (var (text, isChosen, choose) in choices)
                {
                    menu.Add(new MenuItem(new Command(text, () =>
                    {
                        if (view.Value?.Text is { Document.IsReadOnly: false } open)
                        {
                            choose(open);
                        }
                    }) { CheckedWhen = () => view.Value?.Text is { } open && isChosen(open) }));
                }

                menu.Open(item);
            }) { CanExecute = () => view.Value?.Text.Document.IsReadOnly == false }).Text(() => get() ?? "");
        }

        static string GetName(TextFormat format) => (format.Encoding switch
        {
            TextEncoding.Utf8 => "UTF-8",
            TextEncoding.Utf16 => "UTF-16",
            TextEncoding.Utf16BigEndian => "UTF-16 BE",
            _ => "Latin-1",
        }) + (format.HasByteOrderMark ? " with mark" : "");
    }

    private EditorCommands CreateCommands()
    {
        var commands = new EditorCommands
        {
            NewText = new Command("New text", () => Open(_session.Create(), stays: true, takesFocus: true)) { Icon = Icons.FilePlus, Gesture = KeyGesture.Primary(Key.N) },
            OpenFile = new Command("Open a file", OpenFileAsync) { Icon = Icons.File, Gesture = KeyGesture.Primary(Key.O), CanExecute = () => _session.Disk.IsOfComputer },
            OpenFolder = new Command("Open a folder", OpenFolderAsync) { Icon = Icons.FolderOpen, Gesture = KeyGesture.Primary(Key.O, KeyModifiers.Shift), CanExecute = () => _session.Disk.IsOfComputer },
            GoToFile = new Command("Go to a file", GoToFile) { Icon = Icons.Compass, Gesture = KeyGesture.Primary(Key.P), CanExecute = () => HasFolder },
            FindInFiles = new Command("Find in files", () => FindInFiles(replaces: false)) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F, KeyModifiers.Shift), CanExecute = () => HasFolder, CheckedWhen = () => IsSeen(SearchKey) },
            Split = new Command("Open beside", () => _documents.OpenBeside()) { Icon = Icons.Columns, Gesture = KeyGesture.Primary(Key.Backslash), CanExecute = () => Active is not null },
            RunCommand = new Command("Run a command", () => _palette.Open(_window)) { Icon = Icons.Bolt, Gesture = KeyGesture.Primary(Key.K) },
            ShowProblems = CreateToggle("Show the problems", ProblemsKey, Icons.Warning, KeyGesture.Primary(Key.M, KeyModifiers.Shift)),
            ShowTree = CreateToggle("Show the files", FilesKey, Icons.Sidebar, KeyGesture.Primary(Key.B)),
            ShowOutput = CreateToggle("Show the output", OutputKey, Icons.Terminal, KeyGesture.Primary(Key.J)),
            Build = new Command("Build", () => RunAsync(RunKind.Build)) { Icon = Icons.Tool, Gesture = KeyGesture.Primary(Key.B, KeyModifiers.Shift), CanExecute = () => _session.Run?.Target is not null },
            Test = new Command("Test", () => RunAsync(RunKind.Test)) { Icon = Icons.Checklist, Gesture = KeyGesture.Primary(Key.T, KeyModifiers.Alt), CanExecute = () => _session.Run?.Target is not null },
            Stop = new Command("Stop", () => _session.Run?.Stop()) { Icon = Icons.Stop, CanExecute = () => IsRunning },
        };
        var replace = new Command("Replace in files", () => FindInFiles(replaces: true)) { Icon = Icons.Swap, Gesture = KeyGesture.Primary(Key.H, KeyModifiers.Shift), CanExecute = () => HasFolder };
        var save = new Command("Save", SaveAsync) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S), CanExecute = () => Active is not null };
        var saveAs = new Command("Save under another name", async () =>
        {
            if (Active is { } view)
            {
                await SaveAsAsync(view.Text);
            }
        }) { Gesture = KeyGesture.Primary(Key.S, KeyModifiers.Shift), CanExecute = () => Active is { Text.Document.IsReadOnly: false } && (_session.Disk.IsOfComputer || HasFolder) };
        var saveAll = new Command("Save all", async () =>
        {
            // The new ones come last, because each asks for a name.
            foreach (var text in _session.Texts.Where(static text => text.Document.IsModified).OrderBy(static text => text.Path is null).ToArray())
            {
                // The user can have closed it meanwhile, and its changes with it.
                if (_session.Texts.Contains(text) && text.Document.IsModified && !await SaveAsync(text) && text.Path is null)
                {
                    break;
                }
            }
        }) { Gesture = KeyGesture.Primary(Key.S, KeyModifiers.Alt), CanExecute = () => _session.Texts.Any(static text => text.Document.IsModified) };
        var again = new Command("Open the closed tab again", _documents.OpenClosed) { Icon = Icons.History, Gesture = KeyGesture.Primary(Key.T, KeyModifiers.Shift), CanExecute = () => _documents.HasClosed };
        var isMac = _application.KeyboardStyle == KeyboardStyle.Mac;
        var back = new Command("Back to the place before", () => GoTo(_trail.GoBack())) { Icon = Icons.Left, Gesture = isMac ? new KeyGesture(Key.Minus, KeyModifiers.Control) : new KeyGesture(Key.Left, KeyModifiers.Alt), CanExecute = () => _trailVersion.Value >= 0 && _trail.BackCount > 0 };
        var forward = new Command("Forward again", () => GoTo(_trail.GoForward())) { Icon = Icons.Right, Gesture = isMac ? new KeyGesture(Key.Minus, KeyModifiers.Control | KeyModifiers.Shift) : new KeyGesture(Key.Right, KeyModifiers.Alt), CanExecute = () => _trailVersion.Value >= 0 && _trail.ForwardCount > 0 };
        var write = new Command("Layout for writing", () => { _dock.ShowLayout(WriteLayout); }) { Icon = Icons.Edit, CheckedWhen = () => _dock.LayoutName == WriteLayout };
        var run = new Command("Layout for a build", () => { _dock.ShowLayout(RunLayout); }) { Icon = Icons.Panel, CheckedWhen = () => _dock.LayoutName == RunLayout };
        var reset = new Command("Bring all tools back to their places", _dock.ResetLayout) { Icon = Icons.Restore };
        Command[] all = [commands.GoToFile, commands.FindInFiles, replace, save, saveAs, saveAll, commands.NewText, commands.OpenFile, commands.OpenFolder, again, commands.Split, commands.Build, commands.Test, commands.Stop, back, forward];
        Command[] panes = [commands.ShowTree, CreateToggle("Show the changes", ChangesKey, Icons.Branch, default), CreateToggle("Show the outline", OutlineKey, Icons.Tree, default), commands.ShowProblems, commands.ShowOutput, write, run, reset];
        foreach (var command in all.Concat(panes))
        {
            _window.Commands.Add(command);
        }

        // The editor has these keys too. Here they work while a tool has the keyboard, such as the list of the problems.
        _window.Commands.Add(CreateStep("Go to the next problem", KeyModifiers.None, static editor => editor.GoToNextNote()));
        _window.Commands.Add(CreateStep("Go to the previous problem", KeyModifiers.Shift, static editor => editor.GoToPreviousNote()));
        _window.Commands.Add(commands.RunCommand);
        _window.Commands.Add(new Command("Run a command", () => _palette.Open(_window)) { Gesture = KeyGesture.Primary(Key.P, KeyModifiers.Shift) });
        _palette.Add("Files", () => [.. all, _find.UndoReplacement, _tree.NewFile, _tree.NewFolder]);
        _palette.Add("Panes", () => panes);
        _palette.Add("Text", () => Active is { HasText: true } view ? view.Editor.Commands.Where(command => command != commands.RunCommand) : []);
        return commands;
    }

    private Command CreateStep(string text, KeyModifiers modifiers, Action<CodeEditor> go) => new(text, () =>
    {
        Active!.Do(editor =>
        {
            go(editor);
            editor.Focus();
        });
    }) { Gesture = new KeyGesture(Key.F8, modifiers), CanExecute = () => Active is { HasText: true } };

    /// <summary>Makes the command that shows a tool, and folds it when it is there already.</summary>
    private Command CreateToggle(string text, DockKey key, IconData icon, KeyGesture gesture) => new(text, () =>
    {
        if (IsSeen(key))
        {
            _dock.Layout = _dock.Layout.Fold(key, true);
        }
        else
        {
            _dock.Show(key);
        }
    }) { Icon = icon, Gesture = gesture, CanExecute = () => _dock.Panes.Any(pane => pane.Key == key) || _dock.Layout.Find(key) is { IsClosed: true }, CheckedWhen = () => IsSeen(key) };

    private void GoToFile() => _files.Open(Active?.Text.Path is { } path ? _session.Folder?.GetWay(path) : null);

    private void OpenAt(string way, int? line)
    {
        if (_session.Folder is { } folder)
        {
            var view = Open(folder.GetPath(way));
            if (line is { } number)
            {
                GoTo(view, number, 1);
            }
        }
    }

    private void FindInFiles(bool replaces)
    {
        var text = Active?.Editor.GetSelectedText() ?? "";
        _dock.Show(SearchKey);
        _find.Ask(text.Contains('\n') ? "" : text, replaces);
    }

    private async Task SaveAsync()
    {
        if (Active is { } view)
        {
            _documents.Keep();
            await SaveAsync(view.Text);
        }
    }

    /// <summary>Saves a text. A new one gets its name first.</summary>
    private async Task<bool> SaveAsync(OpenText text) => text.Path is not null ? await text.SaveAsync() : await SaveAsAsync(text);

    private async Task<bool> SaveAsAsync(OpenText text)
    {
        var name = text.Path is null ? $"{text.Name}.txt" : text.Name;
        if (_session.Disk.IsOfComputer)
        {
            // The dialog of the system asks before it takes the name of another file.
            return await FileDialog.SaveAsync(_window, name) is { Path: { } path } && await text.SaveAsync(path, replacesChanges: true);
        }

        return _session.Folder is { } folder
            && !_session.HasEnded && await NameDialog.AskAsync(_context, $"Save {VisibleText.Of(text.Name)}", "Save", $"A name in {VisibleText.Of(folder.Name)}, such as notes/ideas.txt", name, NameDialog.CheckWay) is { } way
            && await text.SaveAsync(folder.GetPath(way), replacesChanges: false);
    }

    private async Task OpenFileAsync()
    {
        if (await FileDialog.OpenAsync(_window) is { Path: { } path })
        {
            Open(path);
        }
    }

    private async Task OpenFolderAsync()
    {
        if (await FileDialog.OpenFolderAsync(_window) is { Path: { } path })
        {
            OpenFolder(path);
        }
    }

    // Like a handler of an event: nobody waits for the end, and an exception goes to the application.
    private async void Start(bool hasFolder)
    {
        var memory = new EditorMemory();
        IReadOnlyList<KeptText> kept = [];
        if (_store is { } store)
        {
            string? error;
            (memory, kept, error) = await DiskThread.Run(() =>
            {
                var memory = store.Read();
                try
                {
                    return (memory, store.Unsaved.Open(), null);
                }
                catch (Exception exception) when (DiskThread.IsFromDisk(exception))
                {
                    return (memory, (IReadOnlyList<KeptText>)[], (string?)exception.Message);
                }
            });
            if (_session.HasEnded)
            {
                store.Dispose();
                return;
            }

            if (error is null)
            {
                _session.Keep(store.Unsaved);
            }
            else
            {
                _context.Say($"Changes that are not saved cannot be kept for a crash. {error}");
            }
        }

        _session.Recall(memory);
        if (!hasFolder && memory.Folder is { } last && !HasFolder && await IsFolderAsync(last) && !_session.HasEnded)
        {
            OpenFolder(last);
        }

        // Without a folder, or with the one of the last time, all is as it was.
        await RecallTabsAsync(!hasFolder || _session.Folder?.Path == memory.Folder ? memory : memory with { Tabs = [.. memory.Tabs.Where(static tab => tab.Kept is not null)] }, kept);
        if (_session.HasEnded)
        {
            return;
        }

        _isReady.Value = true;
        if (_store is not null)
        {
            _window.Watch(() => (_dock.Layout, GetMemory(hasPlaces: false)), _ => SaveLater());
        }
    }

    private async Task<bool> IsFolderAsync(string path)
    {
        try
        {
            return await DiskThread.Run(() => _session.Disk.Look(path)) is { IsFolder: true };
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return false;
        }
    }

    private async Task RecallTabsAsync(EditorMemory memory, IReadOnlyList<KeptText> kept)
    {
        // A disk that does not answer holds its own texts, and not the others.
        var texts = kept.Select(text => (text.Id, Text: _session.RestoreAsync(text))).ToArray();
        await Task.WhenAny(Task.WhenAll(texts.Select(static text => text.Text)), Task.Delay(s_patience, _application.TimeProvider));
        if (_session.HasEnded)
        {
            return;
        }

        var (shown, keys) = (new HashSet<string>(StringComparer.Ordinal), _documents.Keys.ToList());
        foreach (var known in memory.Tabs)
        {
            var keptText = texts.FirstOrDefault(text => text.Id == known.Kept);
            var text = keptText.Text is { IsCompleted: true } restored ? await restored : null;
            if (text is null && (keptText.Text is not null || known.Path is null))
            {
                continue;
            }

            if ((_session.FindDocument(known.Id) ?? _session.RecallDocument(known.Id, known.Path, text)) is { } document)
            {
                _ = keptText.Id is { } id && shown.Add(id);
                document.Places[known.View] = (known.Line, known.Column);
                keys.Add(EditorDocuments.GetKey(document, known.View));
            }
        }

        // The layout can have texts that are gone, and somebody can have opened some while the disk has worked.
        _dock.LoadLayouts(memory.Layouts?.GetRawText());
        var layout = _dock.Layout.Items.Where(item => !_tools.ContainsKey(item.Key) && !keys.Contains(item.Key)).Aggregate(_dock.Layout, static (layout, item) => layout.Remove(item.Key));
        _dock.Layout = keys.Aggregate(layout, static (layout, key) => layout.Add(new DockItem(key), DockPlace.Documents));
        _folded.AddRange(memory.Folded);
        foreach (var text in texts.Where(text => !shown.Contains(text.Id)))
        {
            ShowWhenThere(text.Text);
        }

        if (_dock.ActiveDocument is { } active)
        {
            _dock.Show(active.Key);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void ShowWhenThere(Task<OpenText?> restored)
    {
        if (await restored is { } text && !_session.HasEnded)
        {
            _documents.Open(text, stays: true, takesFocus: false);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private static async void GoTo(FileView view, int line, int column) => await EditorDocuments.GoToAsync(view, line, column);

    /// <summary>Gets what the next start has to know.</summary>
    /// <param name="hasPlaces">Whether it reads the places of the carets, which change with each key.</param>
    private EditorMemory GetMemory(bool hasPlaces) => new()
    {
        Options = _session.Options,
        Folder = _session.Folder?.Path,
        Folders = [.. _session.Recent.Select(KnownFolder.Create)],
        Tabs = [.. _documents.GetKnown(hasPlaces)],
        Layouts = hasPlaces ? JsonElement.Parse(_dock.SaveLayouts()) : null,
        Folded = [.. _folded],
    };

    /// <summary>Writes what the app knows a moment after the last change, so that a seam does not write with each step.</summary>
    private async void SaveLater()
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
            await WriteMemory();
        }
    }

    /// <summary>Writes what the app knows, when it is something new. One write comes after the other, so the newest is the one that stays.</summary>
    private Task WriteMemory()
    {
        if (!_isReady.Peek() || _store is not { } store)
        {
            return _write;
        }

        string text;
        using (Run.Untracked())
        {
            text = GetMemory(hasPlaces: true).Write();
        }

        if (text != _saved)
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

    /// <summary>Keeps what is not saved, writes what the next start has to know, and ends all that reads the disk.</summary>
    private void End()
    {
        // The texts first: the memory names those that are kept.
        _session.KeepAll();
        WriteMemory().Wait(s_lastSave);
        _find.Dispose();
        _problems.Dispose();
        _documents.Dispose();
        _session.Dispose();
        _store?.Dispose();
    }
}
