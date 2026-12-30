// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows how far something is.</summary>
/// <remarks>
/// <code>
/// new ProgressBar { Name = "Copying files" }.Value(() => copy.Progress)
/// </code>
/// A value that comes in steps glides evenly to the next one, and without a value a piece runs through the bar. Give it a name, or a text beside it that says what goes on and what came of it: the bar does not tell when it is done.
/// </remarks>
public sealed partial class ProgressBar : Control
{
    /// <summary>Initializes a new instance of the <see cref="ProgressBar"/> class for something of which nobody knows how long it takes.</summary>
    public ProgressBar() => HorizontalAlignment = HorizontalAlignment.Stretch;

    /// <summary>
    /// Gets or sets how much is done, from 0 to 1, or <see langword="null"/> when nobody knows. This is the default. A number that is too small or too large counts as the
    /// nearest one, and <see cref="double.NaN"/> as unknown.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double? Value { get; set; }

    /// <summary>Gets or sets whether the work has stopped because of an error. The bar stays where it was.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsFailed { get; set; }

    /// <summary>Gets <see cref="Value"/> in its range, or <see langword="null"/> when nobody knows how much is done.</summary>
    public double? Done => Value is { } value && !double.IsNaN(value) ? Math.Clamp(value, 0, 1) : null;

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetProgressBar(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.ProgressBar;
        if (Done is { } done)
        {
            semantics.Range = new SemanticRange(done, 0, 1, 0);

            // Not 100 before it is done, but 29 for .29, which is a little less in a double.
            semantics.Value = (Math.Min(Math.Floor((done * 100) + 1e-6), done < 1 ? 99 : 100) / 100).ToString("P0", CultureInfo.CurrentCulture);
        }
        else if (!IsFailed)
        {
            semantics.States |= SemanticStates.Busy;
        }

        if (IsFailed)
        {
            semantics.States |= SemanticStates.Invalid;
        }
    }
}
