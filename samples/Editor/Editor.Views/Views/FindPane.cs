// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Files.Views;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Editor.Views;

/// <summary>Finds a text in all files of the open folder. The question stands above, and below it each file with its lines, while it still reads.</summary>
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
    private readonly Run[] _followers;
    private readonly Computed<int> _letters;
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
        var head = new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Right(Button.IconOnly(close).Kind(ButtonKind.Quiet))
            .Center(new TextBlock("Find in files") { Kind = TextKind.Heading, VerticalAlignment = VerticalAlignment.Center });
        var options = new HStack(
            CreateOption("Aa", "Capital and small letters are not the same", TextSearchOptions.MatchesCase),
            CreateOption("Word", "Only whole words", TextSearchOptions.WholeWords),
            CreateOption(".*", "The text is a pattern of .NET", TextSearchOptions.Pattern)) { Spacing = 4 };
        var form = new VStack(head, Question, files, new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }.Left(options).Right(CreateState())) { Spacing = 8, Margin = new InsetsF64(12, 8, 10, 10), HorizontalAlignment = HorizontalAlignment.Stretch };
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

    /// <summary>Puts a text into the question, and the keyboard with it.</summary>
    /// <param name="text">The text, or an empty one to keep what is there.</param>
    public void Ask(string text)
    {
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

    // Like a handler of an event: nobody waits for the end.
    private async void AskLater()
    {
        var asked = ++_asked;
        _search.Peek()?.Cancel();
        if (_text.Peek().Length == 0)
        {
            _search.Value = null;
            return;
        }

        await Task.Delay(s_delay, _context.Session.Time);
        if (asked == _asked && _context.Session is { HasEnded: false, Folder: { } folder } session)
        {
            var open = session.Texts.Where(static text => text.Path is not null && !text.Document.IsReadOnly).ToDictionary(static text => text.Path!, static text => text.Document.CurrentSnapshot, StringComparer.Ordinal);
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
        var cancel = new Command("Stop", () => _search.Peek()?.Cancel()) { Icon = Icons.Stop };
        return new HStack(
            new TextBlock(() => GetState()) { Kind = TextKind.Caption, Color = ThemeColor.InkSoft, VerticalAlignment = VerticalAlignment.Center },
            new If(() => Search is { IsRunning: true }, () => Button.IconOnly(cancel).Kind(ButtonKind.Quiet))) { Spacing = 6 };
    }

    private string GetState()
    {
        if (Search is not { } search)
        {
            return "";
        }

        if (search.Error is { } error)
        {
            return error;
        }

        var found = $"{EditorContext.GetCount(search.MatchCount, "match", "matches")} in {EditorContext.GetCount(search.Files.Count, "file", "files")}";
        return search.HasMore ? $"The first {found}" : search.MatchCount == 0 ? (search.IsRunning ? "Searching…" : "Nothing found") : found;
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
            ItemText = static item => item is FoundFile file ? file.Name : ((FoundLine)item).Text,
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
                new TextBlock(() => get()?.Name) { Kind = TextKind.LabelStrong, MaxLines = 1, Trimming = TextTrimming.Middle },
                new TextBlock(() => get()?.Folder) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.Middle }.IsVisible(() => get()?.Folder.Length > 0)) { Margin = new InsetsF64(8, 3, 0, 3), VerticalAlignment = VerticalAlignment.Center })
            .Tooltip(() => get()?.Way);
    }

    private DockLayout CreateLine(State<FoundItem> item)
    {
        var get = () => item.Value as FoundLine;
        var shown = new Computed<(string Text, int Start)>(() => get()?.GetShown(_letters.Value) ?? ("", 0));
        return new DockLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(new TextBlock(() => $"{get()?.Index + 1}") { Kind = TextKind.Code, Color = ThemeColor.InkFaint, TextAlign = TextAlign.End, VerticalAlignment = VerticalAlignment.Center }.MinWidth(() => 30 * _context.TextScale))
            .Center(new TextBlock(() => shown.Value.Text) { Kind = TextKind.Code, Color = ThemeColor.InkSoft, MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(10, 0, 0, 0) }.Spans(() => GetSpans(get(), shown.Value.Text.Length, shown.Value.Start)))
            .Tooltip(() => get()?.Text);
    }

    /// <summary>The match is strong and has a color, so it is seen without the color too.</summary>
    private static TextSpan[] GetSpans(FoundLine? line, int length, int start)
        => line is null ? [] : [.. line.Matches.Where(match => match.Start >= start && match.Start < start + length).Select(match => new TextSpan(match.Start - start, Math.Min(match.Length, start + length - match.Start)) { Color = ThemeColor.Accent, Weight = 700 })];
}
