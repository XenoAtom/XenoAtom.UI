// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A small curve without axes, as high as a line of text. It answers one question: is it quiet, busy or rising?</summary>
/// <remarks>
/// <code>
/// Visual CreateRow(State&lt;Service&gt; row) => new HStack(
///     new TextBlock(() => row.Value.Name),
///     new Sparkline { Minimum = 0, Maximum = 100, Unit = "%" }.History(() => row.Value.Load).IsLive(() => row.Value.IsBusy));
/// </code>
/// It is made for the rows of a list, many at a time. It is drawn again only when there is a new value, and does not move between them. Write the number beside it. A curve that
/// moves evenly is a <see cref="Scope"/>.
/// </remarks>
public sealed partial class Sparkline : Control
{
    /// <summary>Gets or sets the values, or <see langword="null"/> for an empty place.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial LiveHistory? History { get; set; }

    /// <summary>Gets or sets the value at the bottom. By default <see cref="double.NaN"/>: the smallest one of the curve.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Minimum { get; set; } = double.NaN;

    /// <summary>Gets or sets the value at the top. By default <see cref="double.NaN"/>: the largest one of the curve. Set both to compare the rows of a list with each other.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Maximum { get; set; } = double.NaN;

    /// <summary>Gets or sets whether what the curve shows is at work. Then it has the color of a signal. Otherwise it is quiet.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsLive { get; set; }

    /// <summary>Gets or sets the unit that a screen reader says, such as "MiB". By default <see langword="null"/>: it says only the number, or the percent of a range that is known.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial string? Unit { get; set; }

    /// <summary>Gets or sets how a screen reader gets the number, as a format of .NET. By default it has one decimal at most.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    [StringSyntax(StringSyntaxAttribute.NumericFormat)]
    public partial string? Format { get; set; } = MeasureText.Format;

    /// <summary>Gets whether it stands in a row of a list that is chosen, whose color is another one.</summary>
    public bool IsInSelectedRow
    {
        get
        {
            for (var around = Parent; around is not null; around = around.Parent)
            {
                if (around is ItemRow row)
                {
                    return row.IsSelected;
                }
            }

            return false;
        }
    }

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSparkline(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Chart;
        if (History is not { } history)
        {
            return;
        }

        var (minimum, maximum) = (Minimum, Maximum);
        var tolerance = MeasureText.GetTolerance(minimum, maximum);
        if (double.IsNaN(tolerance))
        {
            using var points = new PooledBuffer<HistoryPoint>(history.Capacity);
            var (least, most) = SparklineShape.GetRange(this, points.Span[..history.CopyTo(points.Span)]);
            tolerance = (most - least) / 10;
        }

        semantics.Value = MeasureText.Get(this, history.Value, minimum, maximum, Unit, Format, history.GetTrend(tolerance));
    }
}
