// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows a level against a limit on an arc, with the number in the middle, such as the load of a processor. A <see cref="Meter"/> is a straight one.</summary>
/// <remarks>
/// <code>
/// new Gauge { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, Width = 160 }.Value(() => memory.Value)
/// </code>
/// <para>It is as large as its <c>Width</c> or its <c>Height</c>. In a row of a list it is only the arc: the number is in the middle where somebody can read it.</para>
/// <para>
/// It goes clockwise, also from right to left, as each instrument does. A value that comes in steps glides evenly to the next one. The limits have a place on the arc, so nobody has to
/// know their colors.
/// </para>
/// <para>
/// For several values, give a gauge another one as its <see cref="Content"/>: they are rings in each other then, and a screen reader finds each of them. With
/// <see cref="GaugeArc.FromTop"/> and <see cref="ShowsName"/> each ring has its name beside it.
/// </para>
/// </remarks>
public sealed partial class Gauge : LevelControl
{
    /// <summary>Gets or sets how it shows the value. By default marks that are lit.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial GaugeKind Kind { get; set; }

    /// <summary>Gets or sets how much of a circle it has. By default three quarters.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial GaugeArc Arc { get; set; }

    /// <summary>Gets or sets the distance between two marks of the scale, from <see cref="LevelControl.Minimum"/> on. Where there is room, they have numbers. By default 0: there are none.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial double MarkDistance { get; set; }

    /// <summary>Gets or sets marks at chosen values, with their names or numbers. They take the place of those of <see cref="MarkDistance"/>. By default <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial ValueMarks? Marks { get; set; }

    /// <summary>Gets whether it has a scale.</summary>
    internal bool HasScale => MarkDistance > 0 || Marks is not null;

    /// <summary>
    /// Gets or sets whether its <c>Name</c> is written too: beside the start of the arc with <see cref="GaugeArc.FromTop"/>, and otherwise below or above the number. By default only a screen
    /// reader says it.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool ShowsName { get; set; }

    /// <summary>Gets or sets what is in the middle. By default <see langword="null"/>: the number with its unit. Another gauge gets the whole round place in this one.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <inheritdoc/>
    private protected override string? GetName(double value) => Marks?.GetName(value);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetGauge(this);
    }
}
