// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetMeter(this);
    }
}
