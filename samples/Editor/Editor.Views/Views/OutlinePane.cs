// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace Editor.Views;

/// <summary>The parts of the active text that have names, with the one in which the caret is.</summary>
internal sealed class OutlinePane
{
    private const double RowHeight = 26;
    private const double Step = 14;
    private const int LongestText = 4 * 1024 * 1024;

    // A word that is not written to its end would only flash.
    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(300);

    private readonly EditorContext _context;
    private readonly BindableList<Row> _rows = [];
    private readonly State<TextDocument?> _of = new(null);
    private int _asked;
    private int _shown;
    private int _following;

    /// <summary>Initializes a new instance of the <see cref="OutlinePane"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="getActive">Gets the tab in which the keys work.</param>
    /// <param name="open">Goes to a line of it, and says whether the keyboard goes there too.</param>
    public OutlinePane(EditorContext context, Func<IOutlined?> getActive, Action<int, bool> open)
    {
        _context = context;
        List = new ListView<Row, int>(_rows, static row => row.Index)
        {
            ItemContent = (item, _) => CreateRow(item),
            Name = "Outline",
            ItemText = static row => VisibleText.Of(row.Item.Name),
            SelectionMode = SelectionMode.One,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EmptyContent = () => new TextBlock(() => getActive() is not { } file ? "No file is open" : !Outline.Knows(file.Kind, file.Name) ? $"{file.Kind.Name} has no outline" : file.Document is null ? "This file is gone" : "Nothing in this file has a name") { Color = ThemeColor.InkSoft, Wrapping = TextWrapping.Wrap, Margin = new InsetsF64(12, 8) },
        }.RowHeight(() => RowHeight * context.TextScale);
        List.OnSelectionChanged(_ =>
        {
            if (_following == 0 && List.TryGetCurrent(out var row) && List.Selection.Contains(row.Index))
            {
                open(row.Item.Line, false);
            }
        });
        List.OnActivated(e => open(e.Value.Item.Line, true));

        // Nobody reads a text for a pane that nobody sees: a visual watches only while it is there.
        List.Watch(() => getActive() is { Document: { } text } file ? (Text: text, text.Version, text.IsLoading, file.Kind, file.Name) : default, state => ReadLater(state.Text, state.Kind, state.Name));
        List.Watch(() => getActive() is { } file && file.Document == _of.Value ? FindRow(file.Line) : -1, Follow);
    }

    /// <summary>Gets the list.</summary>
    public ListView<Row, int> List { get; }

    /// <summary>Gets whether the list does not have the parts of the newest text yet.</summary>
    public bool IsBehind => _shown != _asked;

    // Like a handler of an event: nobody waits for the end.
    private async void ReadLater(TextDocument? text, FileKind kind, string name)
    {
        var asked = ++_asked;
        if (text is null || !Outline.Knows(kind, name))
        {
            Show([], text);
            return;
        }

        if (text.IsLoading)
        {
            return;
        }

        if (text == _of.Peek())
        {
            await Task.Delay(s_pause, _context.Session.Time);
        }

        if (asked != _asked)
        {
            return;
        }

        var snapshot = text.CurrentSnapshot;
        var items = snapshot.Length > LongestText ? [] : await DiskThread.Run(() => Outline.Read(kind, name, snapshot.ToString()));
        if (asked == _asked && !_context.Session.HasEnded)
        {
            Show(items, text);
        }
    }

    private void Show(IReadOnlyList<OutlineItem> items, TextDocument? text)
    {
        _following++;
        for (var i = 0; i < items.Count; i++)
        {
            var row = new Row(i, items[i]);
            if (i == _rows.Count)
            {
                _rows.Add(row);
            }
            else if (_rows[i] != row)
            {
                _rows[i] = row;
            }
        }

        while (_rows.Count > items.Count)
        {
            _rows.RemoveAt(_rows.Count - 1);
        }

        _of.Value = text;
        _shown = _asked;
        _following--;
    }

    /// <summary>Finds the part in which a line is: the last one that begins before it.</summary>
    private int FindRow(int line)
    {
        var (low, high) = (0, _rows.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            (low, high) = _rows[middle].Item.Line <= line ? (middle + 1, high) : (low, middle);
        }

        return low - 1;
    }

    // Like a handler of an event: nobody waits for the end.
    private void Follow(int index)
    {
        _following++;
        if (index < 0)
        {
            List.Selection.Clear();
        }
        else if (!List.Selection.Contains(index))
        {
            List.Selection.Set(index);
            List.GoTo(index);
        }

        _following--;
    }

    private HStack CreateRow(State<Row> row) => new HStack(
        new Icon(Icons.Code) { VerticalAlignment = VerticalAlignment.Center }.Data(() => GetSign(row.Value.Item.Kind)).Color(() => GetHue(row.Value.Item.Kind)),
        new TextBlock(() => VisibleText.Of(row.Value.Item.Name)) { MaxLines = 1, Trimming = TextTrimming.End, VerticalAlignment = VerticalAlignment.Center }) { Spacing = 8 }
        .Margin(() => new InsetsF64(row.Value.Item.Depth * Step * _context.TextScale, 0, 0, 0));

    private static IconData GetSign(OutlineKind kind) => kind switch
    {
        OutlineKind.Space => Icons.Layers,
        OutlineKind.Type => Icons.Box,
        OutlineKind.Method => Icons.Bolt,
        OutlineKind.Heading => Icons.Bookmark,
        _ => Icons.Tag,
    };

    private static ThemeColor GetHue(OutlineKind kind) => kind switch
    {
        OutlineKind.Space => ThemeColor.InkFaint,
        OutlineKind.Type => ThemeColor.Chart5,
        OutlineKind.Method => ThemeColor.Chart2,
        OutlineKind.Heading => ThemeColor.Chart1,
        _ => ThemeColor.Chart4,
    };

    /// <param name="Index">Its place in the list.</param>
    /// <param name="Item">The part.</param>
    internal sealed record Row(int Index, OutlineItem Item);
}
