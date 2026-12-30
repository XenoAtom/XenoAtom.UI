// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>What all charts have in common: one axis for values, a legend that switches a series, and limits. See <see cref="LineChart"/> and <see cref="BarChart{T}"/>.</summary>
/// <remarks>There is only one axis for values. Two measures with different scales are two charts.</remarks>
public abstract partial class Chart : Control
{
    private readonly ChartKeys _keys;
    private readonly If _table;

    private protected Chart()
    {
        _keys = new ChartKeys(this);
        _table = new If(() => ShowsTable, () => Table = new ChartTable(this));
    }

    /// <summary>Gets the axis for the values.</summary>
    public NumberAxis ValueAxis { get; } = new();

    /// <summary>Gets the lines at values that matter.</summary>
    public BindableList<ChartLimit> Limits { get; } = [];

    /// <summary>Gets or sets where the names of the series stand.</summary>
    [Bindable]
    public partial ChartLegend Legend { get; set; }

    /// <summary>
    /// Gets or sets whether the values stand in a table, in the place of the picture. The user changes it with the key T. A person who does not see the picture gets all values there, and one who does
    /// reads them exactly.
    /// </summary>
    [Bindable]
    public partial bool ShowsTable { get; set; }

    /// <summary>Gets or sets what stands above the chart at the start, such as a title, or <see langword="null"/>.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Header
    {
        get;
        set
        {
            if (!ReferenceEquals(field, value))
            {
                if (field is not null)
                {
                    RemoveChild(field);
                }

                field = null;
                if (value is not null)
                {
                    AddChild(value);
                }

                field = value;
            }
        }
    }

    /// <summary>Gets the visual with the names of the series. A renderer gives it its place.</summary>
    public Visual KeysPart => _keys;

    /// <summary>Gets the visual that has the <see cref="ChartTable"/> while <see cref="ShowsTable"/> is set. A renderer gives it its place.</summary>
    public Visual TablePart => _table;

    /// <summary>Gets the table, when it is there or has been.</summary>
    internal ChartTable? Table { get; private set; }

    /// <summary>Gets where the table is.</summary>
    internal RectF64 PlaceOfTable => new(_table.Position, _table.Size);

    /// <summary>Gets the visual with the names of the series.</summary>
    internal ChartKeys Keys => _keys;

    /// <summary>Gets a number that is another one when the chart has other places, texts or points. What draws a part of it reads this.</summary>
    [Bindable]
    internal partial int FrameVersion { get; set; }

    /// <summary>Gets whether the names stand at the ends of the lines, and not in rows.</summary>
    [Bindable]
    internal partial bool HasEnds { get; private protected set; }

    /// <summary>Gets the texts of the axes, which are used again for the next ones.</summary>
    internal ChartTexts Texts { get; } = new();

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <summary>Gets the time zone of the app.</summary>
    internal TimeZoneInfo TimeZone => (Window?.Application?.TimeProvider ?? TimeProvider.System).LocalTimeZone;

    /// <summary>Gets where the middle of each name is when they stand at the ends of the lines, or nothing for rows.</summary>
    internal abstract ReadOnlySpan<double> GetEnds();

    /// <summary>Gets the left side of the names at the ends.</summary>
    internal virtual double EndsLeft => 0;

    /// <summary>Gets the number of series, also of those that are hidden.</summary>
    internal abstract int SeriesCount { get; }

    /// <summary>Gets or sets the row that is shown, or <see langword="null"/>. A row is a number: the place of a point, or the number of an item.</summary>
    internal abstract double? CurrentRow { get; set; }

    /// <summary>Gets the row at which a table begins.</summary>
    internal abstract double FirstSeenRow { get; }

    /// <summary>Gets the first and the last row.</summary>
    internal abstract (double From, double To) RowRange { get; }

    /// <summary>Gets a series.</summary>
    internal abstract ChartSeries GetSeries(int index);

    /// <summary>Gets the next row after a place, or the one before it with a negative step. It is <see cref="double.NaN"/> when there is none.</summary>
    internal abstract double GetRow(double from, int step);

    /// <summary>Gets which row it is of all, or <see langword="null"/> when nobody knows without counting them.</summary>
    internal abstract SemanticPosition? GetRowPosition(double row);

    /// <summary>Gets the name of a row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="distance">How far the next one is away, or 0. A moment needs its seconds only when they are different.</param>
    /// <param name="buffer">Room for a text that has to be written.</param>
    internal abstract ReadOnlySpan<char> GetRowName(double row, double distance, Span<char> buffer);

    /// <summary>Gets the value of a series in a row.</summary>
    /// <returns>Whether it has one there. It is <see cref="double.NaN"/> in a gap.</returns>
    internal abstract bool TryGetValue(int series, double row, out double value);

    /// <summary>Gets what a pixel upwards is.</summary>
    internal abstract double GetValueResolution();

    /// <summary>Writes a value with its unit, or a dash for none.</summary>
    /// <param name="value">The value.</param>
    /// <param name="text">Gets the text.</param>
    /// <param name="space">What stands between them. In a picture no line ends there.</param>
    /// <param name="hasUnit">Whether the unit stands behind the value, and not only once in the chart.</param>
    internal int WriteValue(double value, Span<char> text, char space = '\u00a0', bool hasUnit = true)
    {
        if (double.IsNaN(value))
        {
            text[0] = '\u2014';
            return 1;
        }

        var length = ValueAxis.WriteValue(value, GetValueResolution(), TimeZone, text);
        if (hasUnit && ValueAxis.Unit is { Length: > 0 } unit && length + unit.Length < text.Length)
        {
            text[length++] = space;
            unit.CopyTo(text[length..]);
            length += unit.Length;
        }

        return length;
    }

    /// <summary>Gets a row as a sentence, for a screen reader.</summary>
    /// <param name="row">The row.</param>
    /// <param name="series">The only series, or -1 for all that are shown.</param>
    internal string GetRowText(double row, int series = -1)
    {
        var text = new StringBuilder();
        Span<char> buffer = stackalloc char[ChartAxis.MaxLength];
        text.Append(GetRowName(row, 0, buffer));
        for (var i = 0; i < SeriesCount; i++)
        {
            if ((series < 0 || i == series) && GetSeries(i).IsShown && TryGetValue(i, row, out var value))
            {
                text.Append(CultureInfo.CurrentCulture.TextInfo.ListSeparator).Append(' ').Append(GetSeries(i).Name).Append(' ').Append(buffer[..WriteValue(value, buffer, ' ')]);
            }
        }

        return text.ToString();
    }

    /// <summary>Does what a key does in the table, and the one that shows it.</summary>
    /// <returns>Whether nobody else shall look at the key.</returns>
    private protected bool UseTableKey(ref KeyEvent e)
    {
        if (e.Key == Key.T && e.Modifiers == KeyModifiers.None && !e.IsRepeat)
        {
            (ShowsTable, e.IsHandled) = (!ShowsTable, true);
            return true;
        }

        if (!ShowsTable || Table is not { } table)
        {
            return false;
        }

        e.IsHandled = true;
        switch (e.Key)
        {
            case Key.Up:
                table.GoBy(-1);
                break;
            case Key.Down:
                table.GoBy(1);
                break;
            case Key.PageUp:
                table.GoBy(-Math.Max(1, table.Count - 1));
                break;
            case Key.PageDown:
                table.GoBy(Math.Max(1, table.Count - 1));
                break;
            case Key.Home when GetRow(double.NegativeInfinity, 1) is var first && !double.IsNaN(first):
                CurrentRow = first;
                break;
            case Key.End when GetRow(double.PositiveInfinity, -1) is var last && !double.IsNaN(last):
                CurrentRow = last;
                break;
            case Key.Escape when CurrentRow is not null:
                CurrentRow = null;
                break;
            default:
                e.IsHandled = false;
                break;
        }

        return true;
    }

    /// <summary>Describes the table when it is there.</summary>
    /// <returns>Whether it is there.</returns>
    private protected bool DescribeTable(ref Semantics semantics)
    {
        if (!ShowsTable || Table is not { } table)
        {
            return false;
        }

        semantics.Role = Role.Grid;
        semantics.ItemCount = GetRowPosition(RowRange.From)?.Count;
        semantics.ActiveItem = table.FindCurrent();
        semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease;
        return true;
    }

    /// <summary>Adds the button for a series.</summary>
    internal void AddKey(ChartSeries series) => _keys.Add(new ChartKey(series));

    /// <summary>Removes the button for a series.</summary>
    internal void RemoveKey(ChartSeries series) => _keys.Remove(series);
}

/// <summary>Texts of a chart, one line each. Their memory is used again for the next ones, so a chart that changes all the time allocates nothing.</summary>
internal sealed class ChartTexts
{
    private readonly List<TextLines> _lines = [];
    private int _count;
    private int _version;

    /// <summary>Gets a text by its number.</summary>
    public TextLines this[int index] => _lines[index];

    /// <summary>Gets the number of texts.</summary>
    public int Count
    {
        get => _count;
        set => _count = Math.Min(value, _count);
    }

    /// <summary>Adds a text.</summary>
    /// <returns>Its number.</returns>
    public int Add(Visual visual, ReadOnlySpan<char> text, TextKind kind, double maxWidth = double.PositiveInfinity)
    {
        if (_count == _lines.Count)
        {
            _lines.Add(new TextLines(isReusable: true));
        }

        var lines = _lines[_count];
        var style = visual.Scope!.Sizes.GetText(kind);
        var look = new TextLook(style) { Rules = new TextRules { Wrapping = TextWrapping.NoWrap, MaxLines = 1, Trimming = TextTrimming.End } };
        if (lines.Version == 0 || !lines.AreFor(text, look, maxWidth))
        {
            lines.Fill(visual.Window!.Application!.Texts, text, look, maxWidth, ++_version);
        }

        return _count++;
    }

    /// <summary>Draws a text with its upper left corner at a place.</summary>
    public void Draw(Rendering.DrawContext context, int index, double left, double top, ThemeColor color)
    {
        var lines = _lines[index];
        lines.Draw(context, new PointF64(left - (lines.Lines is [var line, ..] ? line.Left : 0), top), color);
    }
}
