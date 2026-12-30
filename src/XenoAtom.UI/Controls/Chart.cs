// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>What all charts have in common: one axis for values, a legend that switches a series, and limits. See <see cref="LineChart"/>.</summary>
/// <remarks>There is only one axis for values. Two measures with different scales are two charts.</remarks>
public abstract partial class Chart : Control
{
    private readonly ChartKeys _keys;

    private protected Chart()
    {
        _keys = new ChartKeys(this);
    }

    /// <summary>Gets the axis for the values.</summary>
    public NumberAxis ValueAxis { get; } = new();

    /// <summary>Gets the lines at values that matter.</summary>
    public BindableList<ChartLimit> Limits { get; } = [];

    /// <summary>Gets or sets where the names of the series stand.</summary>
    [Bindable]
    public partial ChartLegend Legend { get; set; }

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

    /// <summary>Gets the visual with the names of the series.</summary>
    internal ChartKeys Keys => _keys;

    /// <summary>Gets a number that is another one when the chart has other places, texts or points. What draws a part of it reads this.</summary>
    [Bindable]
    internal partial int FrameVersion { get; set; }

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
