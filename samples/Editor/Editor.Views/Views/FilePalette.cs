// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Editor.Views;

/// <summary>Goes to a file by some letters of its name. Without letters it has the last files, so the first one is where somebody was before.</summary>
internal sealed class FilePalette
{
    private const int MostFiles = 60;
    private const double Width = 620;
    private const double RowHeight = 44;
    private const int MostRows = 9;

    private readonly EditorContext _context;
    private readonly Action<string, int?> _open;
    private readonly State<string> _text = new("");
    private readonly BindableList<string> _found = [];
    private readonly TextBox _field;
    private readonly ListView<string, string> _list;
    private readonly Popup _popup;
    private IDisposable? _follower;
    private string? _current;
    private string? _shown;

    /// <summary>Initializes a new instance of the <see cref="FilePalette"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="open">Opens a file by its way, at a line when somebody has written one.</param>
    public FilePalette(EditorContext context, Action<string, int?> open)
    {
        (_context, _open) = (context, open);
        _field = new TextBox { Name = "Go to a file", Placeholder = "Letters of a name, such as edwin, or edwin:120 for a line", HorizontalAlignment = HorizontalAlignment.Stretch }.Text(_text);
        _field.PreviewKeyDown += OnKey;
        _list = new ListView<string, string>(_found, static way => way)
        {
            ItemContent = (item, _) => CreateRow(item),
            Name = "Files",
            ItemText = VisibleText.Of,
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => context.Session.Folder?.Files is { IsThere: false } ? "The names are still read…" : _text.Value.Length == 0 ? "Write some letters" : "No file has such a name") { Color = ThemeColor.InkSoft, Margin = new InsetsF64(10) },
        }.RowHeight(() => RowHeight * context.TextScale).MaxHeight(() => RowHeight * context.TextScale * (MostRows + .5));
        _list.OnActivated(e => Choose(e.Value));
        _popup = new Popup(new VStack(_field, _list) { Spacing = 8 }.Width(() => Math.Min(Width * context.TextScale, Math.Max(200, context.Window.Size.Width - 60)))) { Padding = new InsetsF64(10) };
        _popup.Closed += (_, _) =>
        {
            _follower?.Dispose();
            _follower = null;
        };
        Anchor = new ZStack().Width(() => Math.Min((Width + 20) * context.TextScale, Math.Max(220, context.Window.Size.Width - 40)));
        (Anchor.Height, Anchor.HorizontalAlignment, Anchor.VerticalAlignment, Anchor.Margin) = (1, HorizontalAlignment.Center, VerticalAlignment.Top, new InsetsF64(0, 48, 0, 0));
    }

    /// <summary>Gets what the list opens at. It is in the window and cannot be seen.</summary>
    public Visual Anchor { get; }

    /// <summary>Gets what was found.</summary>
    public IReadOnlyList<string> Found => _found;

    /// <summary>Opens it.</summary>
    /// <param name="current">The way of the file that is open now, or <see langword="null"/>.</param>
    public void Open(string? current)
    {
        if (_context.Session.Folder is not { } folder || _popup.IsOpen)
        {
            return;
        }

        // Nobody hears of a new file in a folder that the tree has not opened, and all names are read at once.
        _ = folder.Files.ReadAsync();
        (_current, _shown) = (current, null);
        _text.Value = "";
        _follower = Dispatcher.Current.Follow(Find, Show);
        _popup.Open(Anchor);
        _field.Focus();
    }

    private List<string> Find()
    {
        if (_context.Session.Folder is not { } folder)
        {
            return [];
        }

        var last = _context.Session.Recent.FirstOrDefault(recent => recent.Path == folder.Path)?.Files ?? [];
        var (term, _) = FileMatch.Split(_text.Value);
        return string.IsNullOrWhiteSpace(term) ? [.. last.Where(way => way != _current).Take(MostFiles)] : FileMatch.Find(folder.Files.Files, term, last, MostFiles);
    }

    private void Show(List<string> found)
    {
        // Other letters begin at the best file. When only the names were read again, the row that somebody has chosen stays.
        var chosen = _shown == _text.Peek() && _list.CurrentIndex > 0 && _list.CurrentIndex < _found.Count ? _found[_list.CurrentIndex] : null;
        _shown = _text.Peek();
        _found.Clear();
        _found.AddRange(found);
        if (found.Count > 0)
        {
            GoTo(chosen is null ? 0 : Math.Max(0, found.IndexOf(chosen)));
        }
    }

    private void OnKey(Visual sender, ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None || _found.Count == 0)
        {
            return;
        }

        var step = e.Key switch
        {
            Key.Down => 1,
            Key.Up => -1,
            Key.PageDown => MostRows - 1,
            Key.PageUp => 1 - MostRows,
            _ => 0,
        };
        if (step != 0)
        {
            // The arrows go around, and the pages end at the last one.
            var next = _list.CurrentIndex + step;
            GoTo(Math.Abs(step) == 1 ? (next + _found.Count) % _found.Count : Math.Clamp(next, 0, _found.Count - 1));
            e.IsHandled = true;
        }
        else if (e.Key == Key.Enter)
        {
            // Who writes fast means what is written, and not what was found for the letters before.
            var found = Find();
            if (!found.SequenceEqual(_found))
            {
                Show(found);
            }

            if (_found.Count > 0)
            {
                Choose(_found[Math.Clamp(_list.CurrentIndex, 0, _found.Count - 1)]);
            }

            e.IsHandled = true;
        }
    }

    /// <summary>Goes to a row while the field keeps the keyboard. Its color says what Enter takes.</summary>
    private void GoTo(int index)
    {
        _list.GoTo(index);
        _list.Selection.Set(_found[index]);
    }

    private void Choose(string way)
    {
        var (_, line) = FileMatch.Split(_text.Peek());
        _popup.Close();
        _open(way, line);
    }

    private EdgeLayout CreateRow(State<string> item)
    {
        var name = new Computed<string>(() => item.Value[(item.Value.LastIndexOf('/') + 1)..]);
        var folder = new Computed<string>(() => item.Value[..Math.Max(0, item.Value.LastIndexOf('/'))]);
        return new EdgeLayout { HorizontalAlignment = HorizontalAlignment.Stretch }
            .Left(Drawing.ForKind(_context, () => FileKind.Get(item.Value), 22).VerticalAlignment(VerticalAlignment.Center))
            .Right(new KeyCap(new KeyGesture(Key.Enter)) { Name = "", VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(8, 0, 4, 0) }.IsVisible(() => _list.Selection.Contains(item.Value)))
            .Center(new VStack(
                new TextBlock(() => VisibleText.Of(name.Value)) { MaxLines = 1, Trimming = TextTrimming.Middle }.Spans(() => GetSpans(name.Value)),
                new TextBlock(() => folder.Value.Length > 0 ? VisibleText.Of(folder.Value) : "at the top") { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, MaxLines = 1, Trimming = TextTrimming.Middle }) { VerticalAlignment = VerticalAlignment.Center, Margin = new InsetsF64(11, 0, 0, 0) });
    }

    /// <summary>The letters that fit are strong, so nobody has to guess why a file is here.</summary>
    private TextSpan[] GetSpans(string name)
    {
        var (term, _) = FileMatch.Split(_text.Value);
        var places = term.Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(word => FileMatch.GetPlaces(name, word)).Distinct().Order();
        return [.. places.Select(static place => new TextSpan(place, 1) { Color = ThemeColor.Accent, Weight = 700 })];
    }
}
