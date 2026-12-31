// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows a level against a limit as a bar, such as the memory in use or how full a disk is. A <see cref="Gauge"/> is a round one.</summary>
/// <remarks>
/// <code>
/// new Meter { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29 }.Value(() => memory.Value)
/// </code>
/// The colors of <see cref="LevelControl.CautionFrom"/> and <see cref="LevelControl.FaultFrom"/> begin at fixed places, so the place alone says it too. A value that comes in steps glides evenly to the next one.
/// Write the number beside it: the meter shows only about how much it is. For work that ends, use a <see cref="ProgressBar"/>.
/// </remarks>
public sealed partial class Meter : LevelControl
{
    /// <summary>Initializes a new instance of the <see cref="Meter"/> class.</summary>
    public Meter() => HorizontalAlignment = HorizontalAlignment.Stretch;

    /// <summary>Gets or sets whether it goes up, as in the strip of a mixing desk, and not to the side.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsVertical { get; set; }

    /// <summary>
    /// Gets or sets several values that lie one after the other, such as what is on a disk. <see cref="MeterLooks.Parts"/> shows them with their names, and a screen reader says them with each
    /// look. As long as <see cref="LevelControl.Value"/> is 0 or none, the level is their sum. Otherwise the value counts, such as for a disk with something on it that is in no part. By default <see langword="null"/>.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial IReadOnlyList<MeterPart>? Parts { get; set; }

    /// <summary>
    /// Gets or sets how it looks: one of <see cref="MeterLooks"/>, a <see cref="MeterLook"/> of the application, or a renderer that draws freely. This one counts first, then the nearest
    /// <c>Use</c>, then the skin. By default <see langword="null"/>: what is around it decides.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial ControlRenderer<Meter>? Look { get; set; }

    /// <inheritdoc/>
    internal override double ShownValue
    {
        get
        {
            if (Parts is not { } parts || (!double.IsNaN(Value) && Value != 0))
            {
                return Value;
            }

            var sum = Minimum;
            for (var i = 0; i < parts.Count; i++)
            {
                sum += parts[i].IsShown ? parts[i].Value : 0;
            }

            return sum;
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        if (Parts is not { Count: > 0 } parts)
        {
            return;
        }

        var text = new StringBuilder(semantics.Value);
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].IsShown)
            {
                text.Append(", ").Append(parts[i].Name).Append(' ').Append(WritePart(parts[i].Value));
            }
        }

        semantics.Value = text.ToString();
    }

    private string WritePart(double value)
        => string.IsNullOrEmpty(Unit)
            ? new ScaledRange(0, Maximum - Minimum, ValueScale.Linear).GetFraction(value).ToString("P0", CultureInfo.CurrentCulture)
            : UIStrings.Of(this).GetMeasure(value.ToString(Format, CultureInfo.CurrentCulture), maximum: null, Unit);

    /// <inheritdoc/>
    internal override ControlRenderer? OwnLook => Look;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetMeter(this);
    }
}
