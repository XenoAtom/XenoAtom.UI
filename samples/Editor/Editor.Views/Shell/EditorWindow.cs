// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Editor.Model;
using Editor.Views;
using Files.Model;
using Files.Views;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Editor.Shell;

/// <summary>The window of the app: the tabs of each side in the title, the files at the left, the code in the middle, and what was found at the right.</summary>
public sealed class EditorWindow
{
    // In units with texts of 100 %. A smaller window loses the panel at the right first, then the second side, and then the tree. What somebody asks for then takes the place of the code.
    private const double RoomForFind = 1000;
    private const double RoomForTwo = 820;
    private const double RoomForTree = 640;
    private const double LeadWidth = 190;
    private const double LeastTree = 180;
    private const double LeastCode = 320;
    private const double LeastFind = 280;
    private const double Seam = 3;

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan s_saveDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_lastSave = TimeSpan.FromSeconds(2);

    private readonly Application _application = Application.Current;
    private readonly EditorSession _session;
    private readonly EditorContext _context;
    private readonly Window _window;
    private readonly EditorSide[] _sides;
    private readonly State<int> _active = new(0);
    private readonly State<bool> _hasTwo = new(false);
    private readonly State<bool> _showsTree = new(true);
    private readonly State<bool> _showsFind = new(false);
    private readonly State<Part> _front = new(Part.Code);
    private readonly State<double> _share = new(.5);
    private readonly State<double> _treeShare = new(.18);
    private readonly State<double> _codeShare = new(.67);
    private readonly State<CodeEditor?> _next = new(null);
    private readonly Computed<double> _room;
    private readonly SidePlate _tree;
    private readonly FindPane _find;
    private readonly Splitter _work;
    private readonly Splitter _right;
    private readonly EditorStore? _store;
    private readonly State<bool> _isReady = new(false);
    private readonly CommandPalette _palette = new();
    private readonly FilePalette _files;
    private readonly ProblemPane _problems;
    private readonly PlaceTrail _trail;
    private readonly State<bool> _showsProblems = new(false);
    private readonly State<int> _trailVersion = new(0);
    private int _going;
    private readonly List<string> _closed = [];

    private string? _saved;
    private Task _write = Task.CompletedTask;
    private bool _isSaving;

    private EditorWindow(IDisk disk, EditorStore? store, string? folder)
    {
        _store = store;
        _session = new EditorSession(disk, _application.TimeProvider);
        _window = new Window("Editor") { Width = 1500, Height = 900, MinSize = new SizeF64(420, 320), PlacementKey = "main", Background = ThemeColor.Chassis };
        _window.Title(() => _session.Folder is { } open ? $"{Active.Active?.View.Text.Name ?? "Editor"} - {open.Name}" : "Editor");
        _context = new EditorContext(_session, _window);
        _room = new Computed<double>(() => _window.Size.Width / _context.TextScale);
        var close = new Command("Close the panel", () => ShowFind(false)) { Icon = Icons.Close };
        _context.Commands = CreateCommands();
        _sides = [CreateSide("Open files", 0), CreateSide("Open files of the second side", 1)];
        _tree = new SidePlate(_context, () => Active.Active?.View.Text, (path, stays) => Open(path, stays, takesFocus: stays));
        _find = new FindPane(_context, OpenLine, close);
        _files = new FilePalette(_context, OpenAt);
        _problems = new ProblemPane(_context, OpenProblem, new Command("Close the problems", () => _showsProblems.Value = false) { Icon = Icons.Close });
        _trail = new PlaceTrail(_application.TimeProvider);
        _session.Told += (text, action, run) => _context.Say(text, action is null ? null : new Command(action, run!));
        _session.Removed += Remove;

        var second = new Computed<bool>(() => HasTwo);
        var split = new Splitter(
            _sides[0].Visual.IsVisible(() => second.Value || ActiveIndex == 0),
            _sides[1].Visual.IsVisible(() => second.Value || ActiveIndex == 1)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.Share(_share);
        var code = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Bottom(new Plate(_problems.Visual) { Padding = default, Margin = new InsetsF64(0, Seam, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch }.IsVisible(() => _showsProblems.Value))
            .Center(split);
        _right = new Splitter(
            code.IsVisible(() => HasCode).MinWidth(() => LeastCode * _context.TextScale),
            new Plate(_find.Visual) { Padding = default }.IsVisible(() => HasFind).MinWidth(() => LeastFind * _context.TextScale)) { Name = "Code and what was found" }.Share(_codeShare);
        _work = new Splitter(
            new Plate(_tree.Visual) { IsQuiet = true, Padding = default }.IsVisible(() => HasTree).MinWidth(() => LeastTree * _context.TextScale),
            _right.IsVisible(() => HasCode || HasFind)) { Name = "Files and code" }.Share(_treeShare);
        var body = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Margin = new InsetsF64(Seam, 0, Seam, 0) }
            .Bottom(CreateStatus().IsVisible(() => !IsStart))
            .Center(new If(() => IsStart, () => new Plate(new If(() => _isReady.Value, () => new StartView(_context, OpenFolder, OpenLast)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }) { Padding = default }, () => _work) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
        body.Drop((DropEvent e, FileList? _) => e.Effect = e.IsFromOutside && _session.Disk.IsOfComputer ? DropEffect.Copy : DropEffect.None, (DropEvent _, FileList files) => OpenAll(files));
        _window.TitleBar = CreateTitle();
        _window.Content = new WindowContent(new ZStack(body, _files.Anchor) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }, End);
        _window.StateChanged += (_, _) =>
        {
            if (_window.IsActive)
            {
                _session.CheckTexts();
            }
        };

        _window.Closing += async e => e.IsCanceled = !await CanCloseAsync();

        // Where the keyboard is, is where a file opens.
        _ = new Follower<Visual?>(() => _window.FocusedVisual, FollowFocus).Start();
        _ = new Follower<(CodeEditor? Editor, bool IsThere)>(() => (_next.Value, _next.Value is { Size.Height: > 0 }), next =>
        {
            if (next.IsThere && next.Editor!.Focus())
            {
                _next.Value = null;
            }
        }).Start();
        _ = new Follower<TextPlace?>(GetPlace, place =>
        {
            if (place is not null && _going == 0)
            {
                _trail.Visit(place);
                _trailVersion.Value++;
            }
        }).Start();
        if (folder is not null)
        {
            OpenFolder(folder);
        }

        Start(hasFolder: folder is not null);
    }

    internal EditorSession Session => _session;

    internal EditorContext Context => _context;

    internal SidePlate Tree => _tree;

    internal FindPane Find => _find;

    internal FilePalette Files => _files;

    internal ProblemPane Problems => _problems;

    internal IReadOnlyList<EditorSide> Sides => _sides;

    /// <summary>Gets whether all of the last time is there again.</summary>
    internal bool IsReady => _isReady.Value;

    /// <summary>Gets the side in which the keys work.</summary>
    internal EditorSide Active => _sides[ActiveIndex];

    private int ActiveIndex => _hasTwo.Value ? _active.Value : 0;

    private bool HasTwo => _hasTwo.Value && _room.Value >= RoomForTwo;

    private bool HasFolder => _session.Folder is not null;

    /// <summary>Gets whether nothing is open.</summary>
    private bool IsStart => _session.Folder is null && _sides.All(static side => side.IsEmpty);

    private bool HasTree => HasFolder && (_room.Value >= RoomForTree ? _showsTree.Value : _front.Value == Part.Tree);

    private bool HasFind => HasFolder && _showsFind.Value && (_room.Value >= RoomForFind || _front.Value == Part.Find);

    private bool HasCode => !HasFolder || (_front.Value == Part.Tree ? _room.Value >= RoomForTree : _front.Value != Part.Find || !_showsFind.Value || _room.Value >= RoomForFind);

    /// <summary>Gets where the code begins, from the edge of the window on.</summary>
    private double CodeStart => _work.Size.Width - _right.Size.Width + Seam;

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

    /// <summary>Opens a file at the side in which the keys work.</summary>
    /// <param name="path">Its path.</param>
    /// <param name="stays">Whether its tab stays when the next file is opened.</param>
    /// <param name="takesFocus">Whether the keyboard goes to its text.</param>
    internal FileTab Open(string path, bool stays = true, bool takesFocus = true)
    {
        var text = _session.Open(path);
        var tab = Active.Open(text, stays);
        _session.Touch(text);
        _front.Value = Part.Code;
        if (takesFocus)
        {
            Focus(tab.View.Editor);
        }

        return tab;
    }

    /// <summary>Shows the open text at the second side too, or takes that side away.</summary>
    internal void ToggleTwo()
    {
        if (_hasTwo.Peek())
        {
            foreach (var tab in _sides[1].Files.ToArray())
            {
                // Each text of this side has a tab at the other one from now on.
                _sides[0].Open(tab.View.Text, stays: true);
                _sides[1].Remove(tab);
            }

            _hasTwo.Value = false;
            _active.Value = 0;
        }
        else
        {
            _hasTwo.Value = true;
            _active.Value = 1;
            if (_sides[0].Active is { } tab)
            {
                var beside = _sides[1].Open(tab.View.Text, stays: true);
                beside.View.Editor.GoTo(tab.View.Editor.Line, tab.View.Editor.Column);
                Focus(beside.View.Editor);
            }
        }
    }

    /// <summary>Opens a folder in the place of the one that is open.</summary>
    internal void OpenFolder(string path)
    {
        foreach (var side in _sides)
        {
            foreach (var tab in side.Files.Where(static tab => !tab.View.Text.IsChanged).ToArray())
            {
                side.Remove(tab);
            }
        }

        _tree.Expanded.Clear();
        _session.OpenFolder(path);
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

    private EditorSide CreateSide(string name, int index)
    {
        var side = new EditorSide(
            _context,
            name,
            () => new EmptySide(_context, (path, stays) => Open(path, stays)),
            () => index == 0 && HasTree,
            side => _hasTwo.Value ? side == Active : null,
            way =>
            {
                ShowTree(true);
                _ = _tree.RevealAsync(way);
            });
        side.Closing += CanCloseAsync;
        side.Closed += OnClosed;
        return side;
    }

    private void OnClosed(EditorSide side, FileTab tab)
    {
        var text = tab.View.Text;
        if (text.Path is { } path)
        {
            _closed.Add(path);
        }

        if (!_sides.Any(other => other.Files.Any(open => open.View.Text == text)))
        {
            _session.Texts.Remove(text);
            _trail.Close(text);
        }
    }

    /// <summary>Gets where somebody is, or <see langword="null"/> while a file is still read.</summary>
    /// <summary>Gets where the user is. While somebody writes what to find in a file, the caret runs through matches that nobody has asked for.</summary>
    private TextPlace? GetPlace() => Active.Active?.View is { Text: { Document.IsLoading: false } text } view && (view.Editor.IsFocused || view.Editor.SearchStatus == TextSearchStatus.None)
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
            var tab = Active.Open(text, stays: false);
            _front.Value = Part.Code;
            Focus(tab.View.Editor);
            await GoToAsync(tab.View, place.Line, place.Column);
        }

        _trailVersion.Value++;
        _application.Dispatcher.Post(() => _going--);
    }

    private void OpenProblem(FoundProblem found, bool takesFocus)
    {
        var tab = Active.Files.FirstOrDefault(file => file.View.Text == found.Text) is not null || !_sides.Any(side => side.Files.Any(file => file.View.Text == found.Text))
            ? Active.Open(found.Text, stays: true)
            : _sides.First(side => side.Files.Any(file => file.View.Text == found.Text)).Open(found.Text, stays: true);
        GoTo(tab.View, found.Line, found.Column);
        if (takesFocus)
        {
            Focus(tab.View.Editor);
        }
    }

    /// <summary>Asks what becomes of the changes when the last tab of a text closes.</summary>
    private async Task<bool> CanCloseAsync(EditorSide side, FileTab tab)
    {
        var text = tab.View.Text;
        if (_sides.Any(other => other != side && other.Files.Any(open => open.View.Text == text)))
        {
            return true;
        }

        await text.WaitAsync();
        return !text.IsChanged || await AskAsync([text]);
    }

    /// <summary>A window that closes asks only about what would be lost.</summary>
    private async Task<bool> CanCloseAsync()
    {
        // A disk that does not answer must not hold the window for ever. The file has its old text or the new one then, and never a part.
        await Task.WhenAny(Task.WhenAll(_session.Texts.Select(static text => text.WaitAsync())), Task.Delay(s_patience, _session.Time));
        return (await _session.KeepAllAsync()).ToArray() is not { Length: > 0 } lost || await AskAsync(lost);
    }

    private async Task<bool> AskAsync(OpenText[] texts)
    {
        // Something else can have closed the window while a text was written, and then nobody is left to answer.
        if (_session.HasEnded)
        {
            return false;
        }

        var (question, details) = texts is [var one]
            ? (one.Outside == OutsideChange.Gone ? $"Write {one.Name} again?" : $"Save the changes in {one.Name}?", one.Outside == OutsideChange.Gone ? "The file is not on the disk any more. This is the only copy of its text." : "Nobody can bring them back later.")
            : ($"Save the changes in {texts.Length} files?", string.Join(", ", texts.Take(6).Select(static text => text.Name)) + (texts.Length > 6 ? " and others" : ""));
        var answer = await Dialog.AskAsync(_window.Content!, question, details, DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
        if (answer != DialogButton.Save)
        {
            return answer == DialogButton.Discard;
        }

        foreach (var text in texts)
        {
            if (!await SaveAsync(text))
            {
                return false;
            }
        }

        // The user can go on to write while the disk works. That was not saved, and nobody has asked about it.
        return !texts.Any(static text => text.IsChanged);
    }

    private void Remove(OpenText text)
    {
        foreach (var side in _sides)
        {
            foreach (var tab in side.Files.Where(tab => tab.View.Text == text).ToArray())
            {
                side.Remove(tab);
            }
        }
    }

    private void OpenLine(FoundLine line, bool stays)
    {
        var tab = Open(line.File.Path, stays, takesFocus: stays);
        Select(tab.View, line);
    }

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
            view.Editor.Select(start, Math.Min(place.End, start + match.Length));
        }
    }

    private void FollowFocus(Visual? focused)
    {
        for (var visual = focused; visual is not null; visual = visual.Parent)
        {
            for (var i = 0; i < _sides.Length; i++)
            {
                if (visual == _sides[i].Visual || visual == _sides[i].Tabs)
                {
                    _active.Value = i;
                    return;
                }
            }
        }

        // The keys work in the text whenever they work nowhere else.
        if (focused is null && Active.Active is { } tab)
        {
            Focus(tab.View.Editor);
        }
    }

    /// <summary>Gives the keyboard to a text. The one of a new tab is not in the window yet, so it gets the keyboard with the next layout.</summary>
    private void Focus(CodeEditor editor) => _next.Value = editor;

    private TitleBar CreateTitle()
    {
        var bar = new TitleBar { Title = "", HorizontalAlignment = HorizontalAlignment.Stretch };
        var start = new Computed<double>(() => bar.SystemButtons.Width is > 0 and var system ? system + 4 : 12);
        var tools = new ToolBar(_context.Commands.GoToFile, _context.Commands.FindInFiles, _context.Commands.RunCommand);
        var tabs = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.Columns(Track.Auto, Track.Share(1)).Rows(Track.Share(1))
            .Cell(0, 0, _sides[0].Tabs.IsVisible(() => HasTwo || ActiveIndex == 0).Width(() => HasTwo ? _sides[0].Visual.Size.Width + (Seam * 2) : double.NaN))
            .Cell(0, 1, _sides[1].Tabs.IsVisible(() => HasTwo || ActiveIndex == 1));
        bar.Content = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Left(new ZStack(CreateLead())
                .Width(() => HasTree && HasCode ? Math.Max(0, CodeStart - start.Value) : double.NaN)
                .MaxWidth(() => HasTree && HasCode ? double.PositiveInfinity : LeadWidth * _context.TextScale))
            .Right(tools.VerticalAlignment(VerticalAlignment.Center).IsVisible(() => HasFolder))
            .Center(tabs);
        return bar;
    }

    /// <summary>Makes the button with the open folder, which has the others in a list.</summary>
    private Button CreateLead()
    {
        var button = new Button(new HStack(
            Drawing.ForFolder(_context, static () => true, static () => ThemeColor.Accent).IsVisible(() => HasFolder),
            new TextBlock(() => _session.Folder?.Name ?? "Editor") { Kind = TextKind.Subheading, MaxLines = 1, Trimming = TextTrimming.End },
            new Icon(Icons.ChevronDown) { Color = ThemeColor.InkFaint }) { Spacing = 7 }) { Name = "Open folder", Kind = ButtonKind.Quiet, HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(-6, 0, 0, 0) };
        return button.Click(() =>
        {
            var menu = new Menu();
            foreach (var recent in _session.Recent.Where(recent => recent.Path != _session.Folder?.Path))
            {
                menu.Add(new MenuItem(new Command(recent.Name, () => OpenFolder(recent.Path)) { Icon = Icons.Folder }));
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

    internal void CloseFolder()
    {
        foreach (var side in _sides)
        {
            foreach (var tab in side.Files.Where(static tab => !tab.View.Text.IsChanged).ToArray())
            {
                side.Remove(tab);
            }
        }

        _session.CloseFolder();
    }

    private Visual CreateStatus()
    {
        var view = new Computed<FileView?>(() => Active.Active?.View);
        var branch = new HStack(new Icon(Icons.Branch) { Color = ThemeColor.InkFaint }, new TextBlock(() => _session.Folder?.Branch) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft }) { Spacing = 5, Margin = new InsetsF64(6, 0) };
        var place = new StatusItem(new Command("Go to a line", () => view.Value?.Editor.ShowLineBar()) { CanExecute = () => view.Value is { HasText: true } }).Text(() => view.Value is { HasText: true, Editor: var editor } ? $"{editor.Line}:{editor.Column}" : "");
        var indent = CreateChoice("Indent", () => view.Value?.Text.Indent.Text, [.. ((Indent[])[new(2, false), new(3, false), new(4, false), new(8, false), new(4, true)]).Select(choice => (choice.Text, (Func<OpenText, bool>)(text => text.Indent == choice || (choice.HasTabs && text.Indent.HasTabs)), (Action<OpenText>)(text => text.Indent = choice)))]);
        var encoding = CreateChoice("Encoding, for the next save", () => view.Value?.Text.Document.Format is { } format ? GetName(format) : null, [.. ((TextFormat[])[new(TextEncoding.Utf8, false, default), new(TextEncoding.Utf8, true, default), new(TextEncoding.Utf16, true, default), new(TextEncoding.Latin1, false, default)]).Select(choice => (GetName(choice), (Func<OpenText, bool>)(text => text.Document.Format with { LineBreak = default } == choice), (Action<OpenText>)(text => text.Document.Format = choice with { LineBreak = text.Document.Format.LineBreak })))]);
        var lines = CreateChoice("Ends of the lines", () => view.Value?.Text.Document.Format.LineBreak switch { LineBreak.CarriageReturnLineFeed => "CRLF", LineBreak.CarriageReturn => "CR", LineBreak.LineFeed => "LF", _ => null }, [
            ("LF, as on macOS and Linux", static text => text.Document.Format.LineBreak == LineBreak.LineFeed, static text => text.SetLineBreak(LineBreak.LineFeed)),
            ("CRLF, as on Windows", static text => text.Document.Format.LineBreak == LineBreak.CarriageReturnLineFeed, static text => text.SetLineBreak(LineBreak.CarriageReturnLineFeed))]);
        var count = new Computed<(int Errors, int Warnings)>(() =>
        {
            var warnings = _session.Texts.Sum(static text => text.Problems.Items.Count(static item => item.Problem.IsWarning));
            return (_session.Texts.Sum(static text => text.Problems.Items.Count) - warnings, warnings);
        });
        var problems = new StatusItem(_context.Commands.ShowProblems).Text(() => count.Value is (0, 0) ? "No problems" : EditorContext.GetCount(count.Value.Errors + count.Value.Warnings, "problem", "problems")).Lamp(() => count.Value.Errors > 0 ? LampState.Fault : count.Value.Warnings > 0 ? LampState.Caution : LampState.Ok);
        var kind = new StatusItem("").Text(() => view.Value?.Text.Kind.Name ?? "");
        return new StatusBar(branch.IsVisible(() => _session.Folder?.Branch is not null), problems.IsVisible(() => count.Value is not (0, 0) || _showsProblems.Value || view.Value?.Text.Kind.Checker is not null))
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
            NewText = new Command("New text", () => Focus(Active.Open(_session.Create(), stays: true).View.Editor)) { Icon = Icons.FilePlus, Gesture = KeyGesture.Primary(Key.N) },
            OpenFile = new Command("Open a file", OpenFileAsync) { Icon = Icons.File, Gesture = KeyGesture.Primary(Key.O), CanExecute = () => _session.Disk.IsOfComputer },
            OpenFolder = new Command("Open a folder", OpenFolderAsync) { Icon = Icons.FolderOpen, Gesture = KeyGesture.Primary(Key.O, KeyModifiers.Shift), CanExecute = () => _session.Disk.IsOfComputer },
            GoToFile = new Command("Go to a file", GoToFile) { Icon = Icons.Compass, Gesture = KeyGesture.Primary(Key.P), CanExecute = () => HasFolder },
            FindInFiles = new Command("Find in files", () => FindInFiles(replaces: false)) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F, KeyModifiers.Shift), CanExecute = () => HasFolder, CheckedWhen = () => HasFind },
            Split = new Command("Two sides", ToggleTwo) { Icon = Icons.Columns, Gesture = KeyGesture.Primary(Key.Backslash), CheckedWhen = () => _hasTwo.Value },
            RunCommand = new Command("Run a command", () => _palette.Open(_window)) { Icon = Icons.Bolt, Gesture = KeyGesture.Primary(Key.K) },
            ShowProblems = new Command("Show the problems", () => _showsProblems.Value = !_showsProblems.Value) { Icon = Icons.Warning, Gesture = KeyGesture.Primary(Key.M, KeyModifiers.Shift), CheckedWhen = () => _showsProblems.Value },
            ShowTree = new Command("Show the files", () => ShowTree(!HasTree)) { Icon = Icons.Sidebar, Gesture = KeyGesture.Primary(Key.B), CanExecute = () => HasFolder, CheckedWhen = () => HasTree },
        };
        var replace = new Command("Replace in files", () => FindInFiles(replaces: true)) { Icon = Icons.Swap, Gesture = KeyGesture.Primary(Key.H, KeyModifiers.Shift), CanExecute = () => HasFolder };
        var save = new Command("Save", SaveAsync) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S), CanExecute = () => Active.Active is not null };
        var saveAs = new Command("Save under another name", async () =>
        {
            if (Active.Active is { } tab)
            {
                await SaveAsAsync(tab.View.Text);
            }
        }) { Gesture = KeyGesture.Primary(Key.S, KeyModifiers.Shift), CanExecute = () => Active.Active is { View.Text.Document.IsReadOnly: false } && (_session.Disk.IsOfComputer || HasFolder) };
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
        var again = new Command("Open the closed tab again", () =>
        {
            Open(_closed[^1]);
            _closed.RemoveAt(_closed.Count - 1);
        }) { Icon = Icons.History, Gesture = KeyGesture.Primary(Key.T, KeyModifiers.Shift), CanExecute = () => _session.Texts.Count >= 0 && _closed.Count > 0 };
        var isMac = _application.KeyboardStyle == KeyboardStyle.Mac;
        var back = new Command("Back to the place before", () => GoTo(_trail.GoBack())) { Icon = Icons.Left, Gesture = isMac ? new KeyGesture(Key.Minus, KeyModifiers.Control) : new KeyGesture(Key.Left, KeyModifiers.Alt), CanExecute = () => _trailVersion.Value >= 0 && _trail.BackCount > 0 };
        var forward = new Command("Forward again", () => GoTo(_trail.GoForward())) { Icon = Icons.Right, Gesture = isMac ? new KeyGesture(Key.Minus, KeyModifiers.Control | KeyModifiers.Shift) : new KeyGesture(Key.Right, KeyModifiers.Alt), CanExecute = () => _trailVersion.Value >= 0 && _trail.ForwardCount > 0 };
        Command[] all = [commands.GoToFile, commands.FindInFiles, replace, save, saveAs, saveAll, commands.NewText, commands.OpenFile, commands.OpenFolder, again, commands.Split, commands.ShowTree, commands.ShowProblems, back, forward];
        foreach (var command in all)
        {
            _window.Commands.Add(command);
        }

        _window.Commands.Add(commands.RunCommand);
        _window.Commands.Add(new Command("Run a command", () => _palette.Open(_window)) { Gesture = KeyGesture.Primary(Key.P, KeyModifiers.Shift) });
        _palette.Add("Files", () => [.. all, _find.UndoReplacement, _tree.NewFile, _tree.NewFolder]);
        _palette.Add("Text", () => Active.Active?.View is { HasText: true } view ? view.Editor.Commands.Where(command => command != commands.RunCommand) : []);
        return commands;
    }

    private void ShowTree(bool isShown)
    {
        if (_room.Peek() >= RoomForTree)
        {
            _showsTree.Value = isShown;
        }
        else
        {
            _front.Value = isShown ? Part.Tree : Part.Code;
        }
    }

    private void ShowFind(bool isShown) => (_showsFind.Value, _front.Value) = (isShown, isShown ? Part.Find : Part.Code);

    private void GoToFile() => _files.Open(Active.Active?.View.Text.Path is { } path ? _session.Folder?.GetWay(path) : null);

    private void OpenAt(string way, int? line)
    {
        if (_session.Folder is { } folder)
        {
            var tab = Open(folder.GetPath(way));
            if (line is { } number)
            {
                GoTo(tab.View, number, 1);
            }
        }
    }

    private void FindInFiles(bool replaces)
    {
        var text = Active.Active?.View.Editor.GetSelectedText() ?? "";
        ShowFind(true);
        _application.Dispatcher.Post(() => _find.Ask(text.Contains('\n') ? "" : text, replaces));
    }

    private async Task SaveAsync()
    {
        if (Active.Active is not { } tab)
        {
            return;
        }

        tab.IsPassing = false;
        await SaveAsync(tab.View.Text);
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
            && !_session.HasEnded && await NameDialog.AskAsync(_context, $"Save {text.Name}", "Save", $"A name in {folder.Name}, such as notes/ideas.txt", name, NameDialog.CheckWay) is { } way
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
        (_showsTree.Value, _treeShare.Value, _codeShare.Value, _share.Value) = (memory.ShowsTree, memory.TreeShare, memory.CodeShare, memory.SideShare);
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
            _ = new Follower<EditorMemory>(() => GetMemory(hasPlaces: false), _ => SaveLater()).Start();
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

        var shown = new HashSet<string>(StringComparer.Ordinal);
        var selected = new FileTab?[2];
        _hasTwo.Value |= memory.Tabs.Any(static tab => tab.Side == 1);
        foreach (var known in memory.Tabs)
        {
            var keptText = texts.FirstOrDefault(text => text.Id == known.Kept);
            var text = keptText.Text is { IsCompleted: true } restored ? await restored : keptText.Text is null && known.Path is { } path ? _session.Open(path) : null;
            if (text is null)
            {
                continue;
            }

            _ = keptText.Id is { } id && shown.Add(id);
            var side = known.Side == 1 ? 1 : 0;
            var tab = _sides[side].Open(text, !known.IsPassing);
            GoTo(tab.View, known.Line, known.Column);
            selected[side] = known.IsSelected ? tab : selected[side];
        }

        foreach (var text in texts.Where(text => !shown.Contains(text.Id)))
        {
            ShowWhenThere(text.Text);
        }

        for (var side = 0; side < _sides.Length; side++)
        {
            if (selected[side] is { } tab)
            {
                _sides[side].Tabs.SelectedTab = tab.Tab;
            }
        }

        _active.Value = _hasTwo.Value ? memory.ActiveSide : 0;
        if (Active.Active is { } active)
        {
            Focus(active.View.Editor);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private async void ShowWhenThere(Task<OpenText?> restored)
    {
        if (await restored is { } text && !_session.HasEnded)
        {
            _sides[0].Open(text, stays: true);
        }
    }

    // Like a handler of an event: nobody waits for the end.
    private static async void GoTo(FileView view, int line, int column) => await GoToAsync(view, line, column);

    private static async Task GoToAsync(FileView view, int line, int column)
    {
        try
        {
            await view.Text.Document.Loading;
            view.Editor.GoTo(Math.Clamp(line, 1, view.Text.Document.LineCount), Math.Max(1, column));
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception) || exception is InvalidDataException or OperationCanceledException)
        {
            // The view says why it cannot be read.
        }
    }

    /// <summary>Gets what the next start has to know.</summary>
    /// <param name="hasPlaces">Whether it reads the places of the carets, which change with each key.</param>
    private EditorMemory GetMemory(bool hasPlaces) => new()
    {
        Options = _session.Options,
        Folder = _session.Folder?.Path,
        Folders = [.. _session.Recent.Select(KnownFolder.Create)],
        Tabs = [.. _sides.SelectMany((side, index) => side.Files.Where(static file => file.View.Text.Path is not null || file.View.Text.IsChanged).Select(file => new KnownTab(
            file.View.Text.Path,
            hasPlaces ? _session.GetKeptId(file.View.Text) : null,
            index,
            hasPlaces ? file.View.Editor.Line : 1,
            hasPlaces ? file.View.Editor.Column : 1) { IsSelected = file == side.Active, IsPassing = file.IsPassing }))],
        ActiveSide = ActiveIndex,
        ShowsTree = _showsTree.Value,
        TreeShare = _treeShare.Value,
        CodeShare = _codeShare.Value,
        SideShare = _share.Value,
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

    private void End()
    {
        // The texts first: the memory names those that are kept.
        _session.KeepAll();
        WriteMemory().Wait(s_lastSave);
        _find.Dispose();
        _problems.Dispose();
        _session.Dispose();
        _store?.Dispose();
    }

    /// <summary>What a small window shows.</summary>
    private enum Part
    {
        Code,
        Tree,
        Find,
    }

    /// <summary>All in the window. When it goes, nobody reads the disk any more.</summary>
    private sealed class WindowContent(Visual content, Action left) : Component
    {
        protected override Visual Build() => content;

        protected override void OnDetached()
        {
            left();
            base.OnDetached();
        }
    }
}
