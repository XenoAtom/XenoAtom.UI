// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A line in a <see cref="LogView"/>. The view makes it, and <see cref="Skin.GetLogRow"/> draws it.</summary>
/// <remarks>
/// It has no visuals in it: a log shows other lines with each frame, and the glyphs are all that it needs for them. A renderer gives the parts their places with
/// <see cref="PlaceText"/>, and draws them with <see cref="DrawMarks"/> and <see cref="DrawText"/>.
/// </remarks>
public sealed partial class LogRow : ItemRow
{
    private const string TimeFormat = "HH:mm:ss.fff";

    // A mark that is only a line below the letters.
    private const double MarkHeight = 2;

    private readonly LogView _view;
    private readonly State<LogLine> _line;
    private readonly Computed<LogLineSelection> _selection;
    private readonly LogText _text = new();
    private LogText? _time;
    private LogText? _source;

    internal LogRow(LogView view, State<LogLine> line) : base(view)
    {
        (_view, _line) = (view, line);

        // So a selection that grows draws only the lines again whose part of it is another one.
        _selection = new Computed<LogLineSelection>(() => _view.Selected.GetPart(_line.Value.Number));
        Cursor = CursorShape.Text;
    }

    /// <summary>Gets the line.</summary>
    public LogLine Line => _line.Value;

    /// <summary>Gets whether the view shows the time of this line.</summary>
    public bool ShowsTime => _view.ShowsTime && Line.DroppedCount == 0;

    /// <summary>Gets whether the view shows a column with the sources. A line can have none.</summary>
    public bool ShowsSource => _view.HasSourceColumn && Line.DroppedCount == 0;

    /// <summary>Gets how wide the time of a line is, with the text size of now.</summary>
    public double TimeWidth => _view.GetTimeWidth(Style);

    /// <summary>Gets how wide the column with the sources is, with the text size of now.</summary>
    public double SourceWidth => _view.SourceWidth * Scope!.Sizes.TextScale;

    /// <summary>Gets where the parts are.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    private partial LogRowPlaces Places { get; set; }

    private ThemeText Style => Scope!.Sizes.GetText(TextKind.Code);

    /// <summary>For the measure of a renderer: gets the size of the text of the line.</summary>
    /// <param name="maxWidth">The width that it can have. It can be infinite.</param>
    /// <returns>The size. The width of a line that does not wrap is only estimated, because nothing depends on it.</returns>
    public SizeF64 MeasureText(double maxWidth)
    {
        var (line, style) = (Line, Style);
        if (_view.Wrapping != TextWrapping.NoWrap && line.DroppedCount == 0)
        {
            Fill(_text, LogRowPart.Text, maxWidth);
            return _text.Size;
        }

        return new SizeF64(Math.Min(maxWidth, LogText.EstimateWidth(line.Text.Length, style)), style.LineHeight);
    }

    /// <summary>For the arrange of a renderer: gives a part of the line its place.</summary>
    /// <param name="part">The part.</param>
    /// <param name="place">The place in the line. As in each layout, it is moved to the other side from right to left. An empty one hides the part.</param>
    public void PlaceText(LogRowPart part, RectF64 place)
    {
        if (IsRightToLeft && place.Width > 0)
        {
            var width = Size.Width;
            place = new RectF64(width - place.Right, place.Top, width - place.Left, place.Bottom);
        }

        var places = Bind.Places.Peek();
        Places = part switch
        {
            LogRowPart.Time => places with { Time = place },
            LogRowPart.Source => places with { Source = place },
            _ => places with { Text = place },
        };
    }

    /// <summary>For a renderer: draws what is behind the letters. These are the colors of a program, what a search has found, and what is selected.</summary>
    /// <param name="context">What it draws with.</param>
    public void DrawMarks(DrawContext context)
    {
        var (line, places) = (Line, Places);
        if (places.Text.Width <= 0)
        {
            return;
        }

        Fill(_text, LogRowPart.Text, places.Text.Width);
        var position = _text.GetPosition(places.Text);
        var text = line.Text;
        DrawFound(context, text, position, ThemeColor.CautionSoft, double.PositiveInfinity);
        DrawSelection(context, places, position);
        if (!IsEffectivelyEnabled)
        {
            return;
        }

        // The colors of a program belong together, or nobody could read the letters. So what is marked has only a line there.
        var runs = line.Runs;
        var hasGround = false;
        for (var i = 0; i < runs.Length; i++)
        {
            if (LogColors.GetGround(runs[i].Style, context.Theme) is { } ground)
            {
                hasGround = true;
                _text.FillRange(context, runs[i].Start, i + 1 < runs.Length ? runs[i + 1].Start : text.Length, position, ground);
            }
        }

        if (hasGround)
        {
            DrawFound(context, text, position, ThemeColor.Caution, MarkHeight);
            if (_selection.Value is { IsEmpty: false } selected)
            {
                _text.FillRange(context, selected.Start, selected.End, position, IsListFocused ? ThemeColor.Accent : ThemeColor.LineStrong, MarkHeight);
            }
        }
    }

    /// <summary>For a renderer: draws the letters of a part.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="part">The part.</param>
    /// <param name="ink">The color of what has no color of its own.</param>
    public void DrawText(DrawContext context, LogRowPart part, ThemeColor ink)
    {
        var place = Places.Get(part);
        if (place.Width <= 0)
        {
            return;
        }

        var text = part switch
        {
            LogRowPart.Time => _time ??= new LogText(),
            LogRowPart.Source => _source ??= new LogText(),
            _ => _text,
        };
        Fill(text, part, place.Width);
        text.Draw(context, text.GetPosition(place), ink);
    }

    /// <summary>Finds the place in the text at a point in this visual.</summary>
    internal LogPlace FindPlace(PointF64 point)
    {
        var (line, place) = (_line.Peek(), Bind.Places.Peek().Text);
        var isBefore = Bind.IsRightToLeft.Peek() ? point.X > place.Right : point.X < place.Left;
        if (isBefore || place.Width <= 0)
        {
            return new LogPlace(line.Number, LogPlace.Head);
        }

        var position = PrepareText(place);
        return new LogPlace(line.Number, _text.FindColumn(new PointF64(point.X - position.X, point.Y - position.Y)));
    }

    /// <summary>Finds the word at a point in this visual.</summary>
    internal TextRange FindWord(PointF64 point)
    {
        var place = Bind.Places.Peek().Text;
        if (place.Width <= 0)
        {
            return default;
        }

        var position = PrepareText(place);
        return _text.FindWord(new PointF64(point.X - position.X, point.Y - position.Y));
    }

    /// <summary>Writes the time of a line as the view shows it.</summary>
    internal static ReadOnlySpan<char> FormatTime(DateTimeOffset time, Span<char> memory)
        => time.TryFormat(memory, out var length, TimeFormat, CultureInfo.CurrentCulture) ? memory[..length] : default;

    /// <summary>Writes a number into words that have a place for it.</summary>
    internal static UIText FormatWords(string words, long number)
    {
        const string Place = "{0}";
        var index = words.IndexOf(Place, StringComparison.Ordinal);
        if (index < 0)
        {
            return $"{words}";
        }

        // Not with "?:", which makes a string first.
        return $"{words.AsSpan(0, index)}{number:N0}{words.AsSpan(index + Place.Length)}";
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetLogRow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        var line = Line;
        if (line.DroppedCount is > 0 and var dropped)
        {
            var words = FormatWords(UIStrings.Of(this).GetDroppedLines(dropped), dropped);
            semantics.Name = words.ToString();
            words.Dispose();
            return;
        }

        var name = new StringBuilder();
        if (UIStrings.Of(this).GetSeverity(line.Severity) is { } severity)
        {
            name.Append(severity).Append(": ");
        }

        name.Append(line.Text);
        if (ShowsSource && !line.Source.IsEmpty)
        {
            name.Append(", ").Append(line.Source);
        }

        if (ShowsTime)
        {
            name.Append(", ").Append(FormatTime(line.Time, stackalloc char[64]));
        }

        semantics.Name = name.ToString();
    }

    private PointF64 PrepareText(RectF64 place)
    {
        using var untracked = Run.Untracked();
        Fill(_text, LogRowPart.Text, place.Width);
        return _text.GetPosition(place);
    }

    /// <summary>Makes the glyphs of a part, when they are not there already.</summary>
    private void Fill(LogText text, LogRowPart part, double maxWidth)
    {
        var line = Line;
        var wraps = part == LogRowPart.Text && _view.Wrapping != TextWrapping.NoWrap && line.DroppedCount == 0;

        // A size ends on a pixel, and there a text can lose the last bits of its width.
        var key = new LogTextKey(line, Style, maxWidth + (RoundingTolerance / Window!.Scale), wraps, IsRightToLeft ? TextSide.Right : TextSide.Left, Scope!.Theme, IsEffectivelyEnabled, UIStrings.Of(this));
        if (text.IsFor(key))
        {
            return;
        }

        var texts = Window!.Application!.Texts;
        switch (part)
        {
            case LogRowPart.Time:
                text.Fill(key, texts, FormatTime(line.Time, stackalloc char[64]), default);
                break;
            case LogRowPart.Source:
                text.Fill(key, texts, line.Source, default);
                break;
            case LogRowPart.Text when line.DroppedCount is > 0 and var dropped:
                var words = FormatWords(key.Words.GetDroppedLines(dropped), dropped);
                text.Fill(key, texts, words.Characters, default);
                words.Dispose();
                break;
            default:
                text.Fill(key, texts, line.Text, line.Runs);
                break;
        }
    }

    /// <summary>Marks what the search has found.</summary>
    private void DrawFound(DrawContext context, ReadOnlySpan<char> text, PointF64 position, ThemeColor color, double height)
    {
        if (_view.SearchText is not { Length: > 0 } search)
        {
            return;
        }

        var comparison = _view.SearchComparison;
        for (var (from, start, end) = (0, -1, -1); ;)
        {
            var next = text[from..].IndexOf(search, comparison);
            next = next < 0 ? -1 : from + next;
            if (next == end && next >= 0)
            {
                // One mark for all that stand side by side, such as each letter of a long line.
                end = from = next + search.Length;
                continue;
            }

            if (start >= 0 && !_text.FillRange(context, start, end, position, color, height))
            {
                return;
            }

            if (next < 0)
            {
                return;
            }

            (start, end) = (next, next + search.Length);
            from = end;
        }
    }

    private void DrawSelection(DrawContext context, in LogRowPlaces places, PointF64 position)
    {
        var selected = _selection.Value;
        if (selected.IsEmpty)
        {
            return;
        }

        var (color, bounds) = (IsListFocused ? ThemeColor.AccentSoft : ThemeColor.Choice, context.Bounds);
        if (selected.HasHead && selected.End >= _text.Length)
        {
            context.Fill(bounds, color);
            return;
        }

        if (selected.HasHead)
        {
            context.Fill(IsRightToLeft ? new RectF64(places.Text.Right, 0, bounds.Right, bounds.Bottom) : new RectF64(0, 0, places.Text.Left, bounds.Bottom), color);
        }

        _text.FillRange(context, selected.Start, selected.End, position, color);
    }

    /// <summary>Where the parts of a line are.</summary>
    internal readonly record struct LogRowPlaces(RectF64 Time, RectF64 Source, RectF64 Text)
    {
        public RectF64 Get(LogRowPart part) => part switch
        {
            LogRowPart.Time => Time,
            LogRowPart.Source => Source,
            _ => Text,
        };
    }
}
