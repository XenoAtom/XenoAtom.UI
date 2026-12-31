// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Editor.Model;
using Editor.Views;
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
    // In units with texts of 100 %. A smaller window loses the panel at the right first, then the second side, and then the tree.
    private const double RoomForFind = 1000;
    private const double RoomForTwo = 820;
    private const double RoomForTree = 640;
    private const double LeadWidth = 190;
    private const double Seam = 3;

    private readonly Application _application = Application.Current;
    private readonly EditorSession _session;
    private readonly EditorContext _context;
    private readonly Window _window;
    private readonly EditorSide[] _sides;
    private readonly State<int> _active = new(0);
    private readonly State<bool> _hasTwo = new(false);
    private readonly State<bool> _showsTree = new(true);
    private readonly State<bool> _showsFind = new(false);
    private readonly State<double> _share = new(.5);
    private readonly State<CodeEditor?> _next = new(null);
    private readonly Computed<double> _room;
    private readonly SidePlate _tree;
    private readonly FindPane _find;
    private readonly CommandPalette _palette = new();
    private readonly CommandPalette _files = new();
    private readonly List<string> _closed = [];

    private EditorWindow(IDisk disk, string? folder)
    {
        _session = new EditorSession(disk, _application.TimeProvider);
        _window = new Window("Editor") { Width = 1500, Height = 900, MinSize = new SizeF64(420, 320), PlacementKey = "main", Background = ThemeColor.Chassis };
        _window.Title(() => _session.Folder is { } open ? $"{Active.Active?.View.Text.Name ?? "Editor"} - {open.Name}" : "Editor");
        _context = new EditorContext(_session, _window);
        _room = new Computed<double>(() => _window.Size.Width / _context.TextScale);
        var close = new Command("Close the panel", () => _showsFind.Value = false) { Icon = Icons.Close };
        _context.Commands = CreateCommands();
        _sides = [CreateSide("Open files", 0), CreateSide("Open files of the second side", 1)];
        _tree = new SidePlate(_context, () => Active.Active?.View.Text, (path, stays) => Open(path, stays, takesFocus: stays));
        _find = new FindPane(_context, OpenLine, close);
        _session.Told += text => _context.Say(text);

        var second = new Computed<bool>(() => HasTwo);
        var split = new Splitter(
            _sides[0].Visual.IsVisible(() => second.Value || ActiveIndex == 0),
            _sides[1].Visual.IsVisible(() => second.Value || ActiveIndex == 1)) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }.Share(_share);
        var tree = new ContentSlot(_tree.Visual);
        var find = new ContentSlot(_find.Visual);
        var work = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Columns(Track.Auto, Track.Share(1), Track.Auto).Rows(Track.Share(1))
            .Cell(0, 0, new If(() => HasTree, () => new Plate(tree.Take()) { IsQuiet = true, Padding = default, Margin = new InsetsF64(0, 0, Seam, 0) }.Width(() => TreeRoom)))
            .Cell(0, 1, split)
            .Cell(0, 2, new If(() => HasFind, () => new Plate(find.Take()) { Padding = default, Margin = new InsetsF64(Seam, 0, 0, 0) }.Width(() => FindRoom)));
        var body = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Margin = new InsetsF64(Seam, 0, Seam, 0) }
            .Bottom(CreateStatus().IsVisible(() => !IsStart))
            .Center(new If(() => IsStart, () => new Plate(new StartView(_context, OpenFolder, OpenLast)) { Padding = default }, () => work) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
        _window.TitleBar = CreateTitle();
        _window.Content = new WindowContent(body, End);
        _window.StateChanged += (_, _) =>
        {
            if (_window.IsActive)
            {
                _session.CheckTexts();
            }
        };

        // Where the keyboard is, is where a file opens.
        _ = new Follower<Visual?>(() => _window.FocusedVisual, FollowFocus).Start();
        _ = new Follower<(CodeEditor? Editor, bool IsThere)>(() => (_next.Value, _next.Value is { Size.Height: > 0 }), next =>
        {
            if (next.IsThere && next.Editor!.Focus())
            {
                _next.Value = null;
            }
        }).Start();
        if (folder is not null)
        {
            OpenFolder(folder);
        }
    }

    internal EditorSession Session => _session;

    internal EditorContext Context => _context;

    internal SidePlate Tree => _tree;

    internal FindPane Find => _find;

    internal IReadOnlyList<EditorSide> Sides => _sides;

    /// <summary>Gets the side in which the keys work.</summary>
    internal EditorSide Active => _sides[ActiveIndex];

    private int ActiveIndex => _hasTwo.Value ? _active.Value : 0;

    private bool HasTwo => _hasTwo.Value && _room.Value >= RoomForTwo;

    private bool HasFolder => _session.Folder is not null;

    /// <summary>Gets whether nothing is open.</summary>
    private bool IsStart => _session.Folder is null && _sides.All(static side => side.IsEmpty);

    private bool HasTree => _showsTree.Value && HasFolder && _room.Value >= RoomForTree;

    private bool HasFind => _showsFind.Value && HasFolder && _room.Value >= RoomForFind;

    private double TreeRoom => _session.Options.TreeWidth * _context.TextScale;

    private double FindRoom => Math.Clamp(_window.Size.Width * .26, 300 * _context.TextScale, 440 * _context.TextScale);

    /// <summary>Creates the window.</summary>
    /// <param name="disk">The disk.</param>
    /// <param name="folder">The folder that opens, or <see langword="null"/>.</param>
    /// <returns>The window.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="disk"/> is <see langword="null"/>.</exception>
    public static Window Create(IDisk disk, string? folder) => Create(disk, folder, out _);

    internal static Window Create(IDisk disk, string? folder, out EditorWindow editor)
    {
        ArgumentNullException.ThrowIfNull(disk);
        editor = new EditorWindow(disk, folder);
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
                _showsTree.Value = true;
                _ = _tree.RevealAsync(way);
            });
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
            .Left(new ZStack(CreateLead()).Width(() => Math.Max(0, (HasTree ? TreeRoom + (2 * Seam) : LeadWidth * _context.TextScale) - start.Value)))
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
        var place = new StatusItem("").Text(() => view.Value?.Editor is { } editor ? $"{editor.Line}:{editor.Column}" : "");
        var indent = new StatusItem("").Text(() => view.Value?.Text.Indent.Text ?? "");
        var encoding = new StatusItem("").Text(() => view.Value?.Text.Document.Format is { } format ? GetName(format) : "");
        var lines = new StatusItem("").Text(() => view.Value?.Text.Document.Format.LineBreak switch { LineBreak.CarriageReturnLineFeed => "CRLF", LineBreak.CarriageReturn => "CR", LineBreak.LineFeed => "LF", _ => "" });
        var kind = new StatusItem("").Text(() => view.Value?.Text.Kind.Name ?? "");
        return new StatusBar(branch.IsVisible(() => _session.Folder?.Branch is not null))
            .End(place.IsVisible(() => view.Value is not null), indent.IsVisible(() => view.Value is not null), encoding.IsVisible(() => view.Value is not null), lines.IsVisible(() => view.Value is not null), kind.IsVisible(() => view.Value is not null));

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
            FindInFiles = new Command("Find in files", FindInFiles) { Icon = Icons.Search, Gesture = KeyGesture.Primary(Key.F, KeyModifiers.Shift), CanExecute = () => HasFolder, CheckedWhen = () => HasFind },
            Split = new Command("Two sides", ToggleTwo) { Icon = Icons.Columns, Gesture = KeyGesture.Primary(Key.Backslash), CheckedWhen = () => _hasTwo.Value },
            RunCommand = new Command("Run a command", () => _palette.Open(_window)) { Icon = Icons.Bolt, Gesture = KeyGesture.Primary(Key.K) },
            ShowTree = new Command("Show the files", () => _showsTree.Value = !_showsTree.Peek()) { Icon = Icons.Sidebar, Gesture = KeyGesture.Primary(Key.B), CanExecute = () => HasFolder, CheckedWhen = () => HasTree },
        };
        var save = new Command("Save", SaveAsync) { Icon = Icons.Save, Gesture = KeyGesture.Primary(Key.S), CanExecute = () => Active.Active is not null };
        var saveAll = new Command("Save all", async () =>
        {
            foreach (var text in _session.Texts.Where(static text => text is { Path: not null, Document.IsModified: true }).ToArray())
            {
                await text.SaveAsync();
            }
        }) { Gesture = KeyGesture.Primary(Key.S, KeyModifiers.Alt), CanExecute = () => _session.Texts.Any(static text => text.Document.IsModified) };
        var again = new Command("Open the closed tab again", () =>
        {
            Open(_closed[^1]);
            _closed.RemoveAt(_closed.Count - 1);
        }) { Icon = Icons.History, Gesture = KeyGesture.Primary(Key.T, KeyModifiers.Shift), CanExecute = () => _session.Texts.Count >= 0 && _closed.Count > 0 };
        Command[] all = [commands.GoToFile, commands.FindInFiles, save, saveAll, commands.NewText, commands.OpenFile, commands.OpenFolder, again, commands.Split, commands.ShowTree];
        foreach (var command in all)
        {
            _window.Commands.Add(command);
        }

        _window.Commands.Add(commands.RunCommand);
        _window.Commands.Add(new Command("Run a command", () => _palette.Open(_window)) { Gesture = KeyGesture.Primary(Key.P, KeyModifiers.Shift) });
        _palette.Add("Files", () => all);
        _palette.Add("Text", () => Active.Active?.View.Editor.Commands ?? (IEnumerable<Command>)[]);
        _files.Add("", () => _session.Folder is { } folder ? folder.Files.Files.Select(file => new Command(file.Way, () => Open(folder.GetPath(file.Way)))) : []);
        return commands;
    }

    private void GoToFile()
    {
        _ = _session.Folder?.Files.ReadWhenOldAsync();
        _files.Open(_window);
    }

    private void FindInFiles()
    {
        var text = Active.Active?.View.Editor.GetSelectedText() ?? "";
        _showsFind.Value = true;
        _application.Dispatcher.Post(() => _find.Ask(text.Contains('\n') ? "" : text));
    }

    private async Task SaveAsync()
    {
        if (Active.Active is not { } tab)
        {
            return;
        }

        tab.IsPassing = false;
        if (tab.View.Text.Path is not null)
        {
            await tab.View.Text.SaveAsync();
        }
        else if (await FileDialog.SaveAsync(_window, $"{tab.View.Text.Name}.txt") is { Path: { } path })
        {
            await tab.View.Text.SaveAsync(path, replacesChanges: true);
        }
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

    private void End()
    {
        _find.Dispose();
        _session.Dispose();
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
