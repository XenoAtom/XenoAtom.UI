// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.RegularExpressions;
using Editor.Model;
using Files.Views;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Editor.Views;

/// <summary>Finds a text in all files of the open folder, and puts another one in its place. The question stands above, and below it each file with its lines, while it still reads.</summary>
internal sealed class FindPane : IDisposable
{
    // Somebody who writes a word does not want a search for each letter.
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(250);

    // Of the text for code, whose letters all have one width.
    private const double LetterWidth = 7.6;

    private readonly EditorContext _context;
    private readonly Action<FoundLine, bool> _open;
    private readonly State<string> _text = new("");
    private readonly State<string> _files = new("");
    private readonly State<TextSearchOptions> _options = new(TextSearchOptions.None);
    private readonly State<FolderSearch?> _search = new(null);
    private readonly State<string> _replacement = new("");
    private readonly State<bool> _replaces = new(false);
    private readonly State<FolderReplacement?> _done = new(null);
    private readonly State<bool> _isShown = new(false);
    private readonly State<int?> _progress = new(null);
    private readonly Run[] _followers;
    private readonly Computed<int> _letters;
    private readonly TextBox _replacementField;
    private readonly Command _replaceAll;
    private CancellationTokenSource? _stop;
    private int _asked;

    /// <summary>Initializes a new instance of the <see cref="FindPane"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="open">Shows a line in its file, and says whether the file stays open.</param>
    /// <param name="close">Takes the pane away.</param>
    public FindPane(EditorContext context, Action<FoundLine, bool> open, Command close)
    {
        (_context, _open) = (context, open);
        Question = new TextBox { Name = "Find in files", Placeholder = "Find in files", HorizontalAlignment = HorizontalAlignment.Stretch }.Text(_text);
        var files = new TextBox { Name = "In which files", Placeholder = "All files, or such as *.cs, src/, !tests/", HorizontalAlignment = HorizontalAlignment.Stretch }.Text(_files);
        _replacementField = new TextBox { Name = "Replace with", Placeholder = "Replace with", HorizontalAlignment = HorizontalAlignment.Stretch }.Text(_replacement);
        _replaceAll = new Command("Replace all", () => ReplaceAsync(GetLines(null))) { CanExecute = () => CanReplace };
        UndoReplacement = new Command("Undo the last replacement in files", UndoAsync) { Icon = Icons.Undo, CanExecute = () => _done.Value is { FileCount: > 0 } && _progress.Value is null };
        var replaces = new Command("Replace", () => _replaces.Value = !_replaces.Value) { Icon = Icons.Swap, CheckedWhen = () => _replaces.Value };
        var head = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Right(new HStack(Button.IconOnly(replaces).Kind(ButtonKind.Quiet), Button.IconOnly(close).Kind(ButtonKind.Quiet)))
            .Center(new TextBlock("Find in files") { Kind = TextKind.Heading, VerticalAlignment = VerticalAlignment.Center });
        var options = new HStack(
            CreateOption("Aa", "Capital and small letters are not the same", TextSearchOptions.MatchesCase),
            CreateOption("Word", "Only whole words", TextSearchOptions.WholeWords),
            CreateOption(".*", "The text is a pattern of .NET", TextSearchOptions.Pattern)) { Spacing = 4 };
        var replace = new HStack(
            new Button(_replaceAll) { Kind = ButtonKind.Primary },
            new TextBlock(() => _progress.Value is { } files ? $"{EditorContext.GetCount(files, "file", "files")} done" : "Files without changes are saved") { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 10 };
        var form = new VStack(
            head,
            Question,
            _replacementField.IsVisible(() => _replaces.Value),
            files,
            new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }.Left(options).Right(CreateState()),
            replace.IsVisible(() => _replaces.Value),
            new If(() => _isShown.Value && _done.Value is not null, CreateDone) { HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 8, Margin = new InsetsF64(12, 8, 10, 10), HorizontalAlignment = HorizontalAlignment.Stretch };
        Visual = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch }
            .Top(form)
            .Top(new Rule())
            .Center(new ComputedVisual(Build) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });

        // In steps, so that a row does not change with each point while somebody moves the seam. What stands around a line needs about 112 units.
        _letters = new Computed<int>(() => Math.Max(16, (int)((Visual.Size.Width - (112 * context.TextScale)) / (LetterWidth * context.TextScale) / 4) * 4));
        _followers = [new Follower<(string, string, TextSearchOptions, WorkFolder?)>(() => (_text.Value, _files.Value, _options.Value, context.Session.Folder), _ => AskLater()).Start()];
    }

    /// <summary>Gets the visual.</summary>
    public Visual Visual { get; }

    /// <summary>Gets the field with the text.</summary>
    public TextBox Question { get; }

    /// <summary>Gets what was found, or <see langword="null"/> before the first question.</summary>
    public FolderSearch? Search => _search.Value;

    /// <summary>Gets the tree with what was found.</summary>
    public TreeView<FoundItem, string>? Tree { get; private set; }

    /// <summary>Gets the command that takes the last replacement back.</summary>
    public Command UndoReplacement { get; }

    /// <summary>Gets the last replacement, or <see langword="null"/> when there is none that can be taken back.</summary>
    public FolderReplacement? Replacement => _done.Value;

    // The list of the last question stays until the next answer begins to come. Nobody means this one any more.
    private bool CanReplace => _replaces.Value && _progress.Value is null && Search is { IsRunning: false, Files.Count: > 0 } search
        && search.Question == new SearchQuestion(_text.Value, _options.Value, _files.Value) && search.Root == _context.Session.Folder?.Path;

    /// <summary>Puts a text into the question, and the keyboard with it.</summary>
    /// <param name="text">The text, or an empty one to keep what is there.</param>
    /// <param name="replaces">Whether somebody wants to replace it.</param>
    public void Ask(string text, bool replaces)
    {
        _replaces.Value |= replaces;
        if (text.Length > 0)
        {
            _text.Value = text;
        }

        Question.Focus();
        Question.SelectAll();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var follower in _followers)
        {
            follower.Dispose();
        }

        _search.Peek()?.Cancel();
    }

    /// <summary>Puts the new text in the place of what was found in some lines.</summary>
    private async Task ReplaceAsync(FoundLine[] lines)
    {
        if (!CanReplace || Search is not { } search)
        {
            return;
        }

        (_progress.Value, _stop, _isShown.Value) = (0, new CancellationTokenSource(), false);
        var done = await FolderReplacement.RunAsync(_context.Session, search, lines, _replacement.Peek(), files => _progress.Value = files, _stop.Token);
        (_progress.Value, _stop) = (null, null);

        // What stays in the list was not replaced. A replacement of nothing leaves the one before, which can still be taken back.
        search.TakeOut(done.Lines);
        if (done.FileCount > 0 || _done.Peek() is null)
        {
            _done.Value = done;
        }

        _isShown.Value = done == _done.Peek();
        if (!_isShown.Peek() || _context.Session.HasEnded)
        {
            Tell("Nothing is replaced.", done.Left);
        }
    }

    private async Task UndoAsync()
    {
        if (_done.Peek() is not { } done || _progress.Peek() is not null)
        {
            return;
        }

        _progress.Value = 0;
        var left = await done.UndoAsync();
        (_progress.Value, _done.Value) = (null, null);
        var count = done.FileCount - left.Count;
        Tell(count > 0 ? $"{EditorContext.GetCount(count, "file has its", "files have their")} old text again." : "Nothing is taken back.", left);
        AskLater();
    }

    private void Tell(string text, IReadOnlyList<LeftFile> left) => _context.Say(left.Count == 0 ? text : $"{text} {GetLeft(left)}");

    /// <summary>Names the files that stay as they are. Of many the first ones say enough.</summary>
    private static string GetLeft(IReadOnlyList<LeftFile> left)
    {
        const int Named = 3;
        return VisibleText.Of(string.Join(" ", left.Take(Named).Select(static file => $"{file.Way} {file.Reason}{(file.Reason.EndsWith('.') ? "" : ".")}"))) + (left.Count > Named ? $" And {left.Count - Named} more." : "");
    }

    /// <summary>Gets the lines of the list, or those of one item.</summary>
    private FoundLine[] GetLines(FoundItem? item) => item switch
    {
        FoundLine line => [line],
        FoundFile file => [.. file.Lines.OfType<FoundLine>()],
        _ => [.. Search?.Files.OfType<FoundFile>().SelectMany(static file => file.Lines).OfType<FoundLine>() ?? []],
    };

    /// <summary>Says what a replacement has done, with the way back beside it.</summary>
    private Plate CreateDone() => new(new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
        .Left(new Icon(Icons.Ok) { Color = ThemeColor.Ok, VerticalAlignment = VerticalAlignment.Top, Margin = new InsetsF64(0, 2, 8, 0) })
        .Right(new Button(new Command("Undo", UndoAsync) { Icon = Icons.Undo, CanExecute = () => UndoReplacement.CanExecute!() }) { Kind = ButtonKind.Quiet, VerticalAlignment = VerticalAlignment.Top })
        .Center(new VStack(
            new TextBlock(() => _done.Value is { } done ? $"{EditorContext.GetCount(done.MatchCount, "match", "matches")} replaced in {EditorContext.GetCount(done.FileCount, "file", "files")}" : "") { Wrapping = TextWrapping.Wrap },
            new TextBlock(() => GetLeft(_done.Value?.Left ?? [])) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap }.IsVisible(() => _done.Value?.Left.Count > 0)) { Spacing = 3, VerticalAlignment = VerticalAlignment.Center }))
    {
        Padding = new InsetsF64(10, 6, 4, 6),
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    // Like a handler of an event: nobody waits for the end.
    private async void AskLater()
    {
        var asked = ++_asked;
        _isShown.Value = false;
        _search.Peek()?.Cancel();
        if (_text.Peek().Length == 0)
        {
            _search.Value = null;
            return;
        }

        await Task.Delay(s_delay, _context.Session.Time);
        if (asked == _asked && _context.Session is { HasEnded: false, Folder: { } folder } session)
        {
            var open = new Dictionary<string, TextSnapshot>(StringComparer.Ordinal);
            foreach (var text in session.Texts)
            {
                if (text is { Path: { } path, Document.IsReadOnly: false })
                {
                    open[path] = text.Document.CurrentSnapshot;
                }
            }

            _search.Value = FolderSearch.Start(new SearchQuestion(_text.Peek(), _options.Peek(), _files.Peek()), session.Disk, folder.Path, open);
        }
    }

    private ToggleButton CreateOption(string text, string help, TextSearchOptions option)
    {
        var button = new ToggleButton(new TextBlock(text) { Kind = TextKind.Label }) { Name = help };
        button.IsOn(new Computed<bool>(() => (_options.Value & option) != 0));
        return button.Tooltip(help).OnToggled(_ => _options.Value ^= option);
    }

    private HStack CreateState()
    {
        var cancel = new Command("Stop", () =>
        {
            _search.Peek()?.Cancel();
            _stop?.Cancel();
        }) { Icon = Icons.Stop };
        return new HStack(
            new TextBlock(() => GetState()) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center },
            new If(() => Search is { IsRunning: true } || _progress.Value is not null, () => Button.IconOnly(cancel).Kind(ButtonKind.Quiet))) { Spacing = 6 };
    }

    private string GetState()
    {
        if (Search is not { } search)
        {
            return "";
        }

        if (search.Error is { } error)
        {
            return VisibleText.OfLines(error);
        }

        if (search.MatchCount == 0 && _isShown.Value)
        {
            return "";
        }

        var found = $"{EditorContext.GetCount(search.MatchCount, "match", "matches")} in {EditorContext.GetCount(search.Files.Count, "file", "files")}";
        return search.HasMore ? $"The first {found}" : search.MatchCount == 0 ? (search.IsRunning ? "Searching…" : "Nothing found") : search.IsRunning ? $"{found} so far" : found;
    }

    private Visual? Build()
    {
        Tree = null;
        if (Search is not { } search)
        {
            return null;
        }

        var tree = Tree = new TreeView<FoundItem, string>(search.Files, static item => item.Key, static item => item is FoundFile file ? file.Lines : null, CreateRow)
        {
            Name = "What was found",
            ItemText = static item => item is FoundFile file ? VisibleText.Of($"{file.Name}, {(file.Folder.Length > 0 ? $"{file.Folder}, " : "")}{EditorContext.GetCount(file.Count, "match", "matches")}") : VisibleText.OfLines($"{((FoundLine)item).Index + 1}: {((FoundLine)item).Text}"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        tree.Expanded.SetAll();
        tree.OnSelectionChanged(_ =>
        {
            if (tree.TryGetCurrent(out var item) && item is FoundLine line && tree.Selection.Contains(item.Key))
            {
                _open(line, false);
            }
        });
        tree.OnActivated(e =>
        {
            if (e.Value is FoundLine line)
            {
                _open(line, true);
            }
        });
        var takeOut = new Command("Take out of the list", () =>
        {
            if (tree.TryGetCurrent(out var item))
            {
                search.TakeOut(GetLines(item).ToHashSet());
            }
        }) { Icon = Icons.Minus, Gesture = new KeyGesture(Key.Delete), CanExecute = () => tree.TryGetCurrent(out _) && _progress.Value is null };
        var replace = new Command("Replace only here", () => ReplaceAsync(tree.TryGetCurrent(out var item) ? GetLines(item) : [])) { Icon = Icons.Swap, CanExecute = () => CanReplace && tree.TryGetCurrent(out _) };
        var copy = new Command("Copy", () =>
        {
            if (tree.TryGetCurrent(out var item) && _context.Application.Clipboard is { } clipboard)
            {
                _ = clipboard.SetTextAsync(item is FoundFile file ? file.Path : ((FoundLine)item).Text);
            }
        }) { Icon = Icons.Copy };
        tree.Commands.Add(takeOut);
        tree.ContextMenu(() => tree.TryGetCurrent(out _) ? new Menu(new MenuItem(replace), new MenuItem(takeOut), new MenuSeparator(), new MenuItem(copy)) : null);
        return tree;
    }

    // A row goes from a file to a line while somebody scrolls.
    private If CreateRow(State<FoundItem> item) => new(() => item.Value is FoundFile, () => CreateFile(item), () => CreateLine(item)) { HorizontalAlignment = HorizontalAlignment.Stretch };

    private DockLayout CreateFile(State<FoundItem> item)
    {
        var get = () => item.Value as FoundFile;
        return new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(Drawing.ForKind(_context, () => get()?.Kind ?? FileKind.Other).VerticalAlignment(VerticalAlignment.Center))
            .Right(new TextBlock(() => $"{get()?.Count}") { Kind = TextKind.Numeric, Color = ThemeColor.InkFaint, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(8, 0, 6, 0) })
            .Center(new VStack(
                new TextBlock(() => VisibleText.Of(get()?.Name ?? "")) { Kind = TextKind.LabelStrong, MaxLines = 1, Trimming = TextTrimming.Middle },
                new TextBlock(() => VisibleText.Of(get()?.Folder ?? "")) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.Middle }.IsVisible(() => get()?.Folder.Length > 0)) { Margin = new InsetsF64(8, 3, 0, 3), VerticalAlignment = VerticalAlignment.Center })
            .Tooltip(() => get() is { } file ? VisibleText.Of(file.Way) : null);
    }

    private DockLayout CreateLine(State<FoundItem> item)
    {
        var get = () => item.Value as FoundLine;
        var shown = new Computed<(string Text, TextSpan[] Spans)>(() => GetShown(get()));

        // A sign takes the place of one letter, so the matches stay where they are.
        return new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(new TextBlock(() => $"{get()?.Index + 1}") { Kind = TextKind.Code, Color = ThemeColor.InkFaint, TextAlign = TextAlign.End, VerticalAlignment = VerticalAlignment.Center }.MinWidth(() => 30 * _context.TextScale))
            .Center(new TextBlock(() => VisibleText.OfLines(shown.Value.Text)) { Kind = TextKind.Code, Color = ThemeColor.InkSoft, MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(10, 0, 0, 0) }.Spans(() => shown.Value.Spans))
            .Tooltip(() => get() is { } line ? VisibleText.OfLines(line.Text) : null);
    }

    /// <summary>Gets a line with its matches. They are strong, and what goes away has a line through it, so nobody needs the colors.</summary>
    private (string Text, TextSpan[] Spans) GetShown(FoundLine? line)
    {
        if (line is null)
        {
            return ("", []);
        }

        if (_replaces.Value && Search?.Matcher is { } matcher)
        {
            try
            {
                var preview = line.GetPreview(matcher, _replacement.Value, _letters.Value);
                return (preview.Text, [.. preview.Parts.Select(static part => new TextSpan(part.Range.Start, part.Range.Length)
                {
                    Color = part.IsNew ? ThemeColor.Ok : ThemeColor.Fault,
                    Weight = part.IsNew ? 700 : 0,
                    Decorations = part.IsNew ? TextDecorations.None : TextDecorations.Strikethrough,
                })]);
            }
            catch (RegexMatchTimeoutException)
            {
                // The line is shown as it is.
            }
        }

        var (text, start) = line.GetShown(_letters.Value);
        return (text, [.. line.Matches.Where(match => match.Start >= start && match.Start < start + text.Length).Select(match => new TextSpan(match.Start - start, Math.Min(match.Length, start + text.Length - match.Start)) { Color = ThemeColor.Accent, Weight = 700 })]);
    }
}
