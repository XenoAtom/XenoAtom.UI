// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A number that somebody sets by its place, such as a volume.</summary>
/// <remarks>
/// <code>
/// new Slider(gain) { Minimum = -60, Maximum = 12, Step = .5, DefaultValue = 0 }.OnCommitted(_ =&gt; Save());
/// </code>
/// <see cref="RangeControl.Value"/> changes while the cap moves, and <see cref="RangeControl.Committed"/> comes once at the end. A <see cref="Dial"/> is a round one.
/// </remarks>
public partial class Slider : RangeControl
{
    // Where the hand holds the cap, from its center.
    private double _grip;

    // Where the hand was last, or NaN. Who only presses on the cap does not move it, also not to the nearest step.
    private double _hand;

    /// <summary>Initializes a new instance of the <see cref="Slider"/> class.</summary>
    public Slider()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Slider"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. The hand writes it.</param>
    public Slider(Source<double> value) => this.Value(value);

    /// <summary>Gets or sets whether the slider goes up, and not to the side.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsVertical { get; set; }

    /// <summary>Gets or sets the color of the part up to the value and of the line on the cap, such as one color for each group of a mixer. By default <see cref="ThemeColor.Accent"/>. A <see cref="ColorFader"/> has the colors that it chooses.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; } = ThemeColor.Accent;

    /// <summary>Gets the place of the cap. Its size comes from the theme.</summary>
    public RectF64 Cap
    {
        get
        {
            var (length, breadth) = GetCap(Scope!.Sizes);
            var center = GetPlace(Value);
            return IsVertical
                ? RectF64.FromSize((Size.Width - breadth) / 2, center - (length / 2), breadth, length)
                : RectF64.FromSize(center - (length / 2), (Size.Height - breadth) / 2, length, breadth);
        }
    }

    /// <inheritdoc/>
    /// <remarks>A finger moves the cap, and scrolls in the other direction.</remarks>
    protected internal override DragDirections TouchDrag => IsVertical ? DragDirections.Vertical : DragDirections.Horizontal;

    /// <inheritdoc/>
    private protected override bool IsMirrored => IsRightToLeft && !IsVertical;

    /// <summary>Gets the place of a value on the way of the cap, from the left or from the top.</summary>
    /// <param name="value">The value. One outside of the range is at its end.</param>
    /// <returns>The place of the center of the cap.</returns>
    public double GetPlace(double value)
    {
        var (start, way) = GetWay();
        var fraction = Range.GetFraction(value);
        return start + (way * (IsVertical || IsRightToLeft ? 1 - fraction : fraction));
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSlider(this);
    }

    /// <summary>Gets the size of the cap: along its way, and across.</summary>
    internal static (double Length, double Breadth) GetCap(ThemeSizes sizes) => (sizes.SmallIcon - 2, sizes.Icon + 2);

    /// <summary>Gets where the center of the cap can be: it begins inside, so that the cap is never cut off.</summary>
    private (double Start, double Way) GetWay()
    {
        var length = GetCap(Scope!.Sizes).Length;
        return (length / 2, Math.Max(0, (IsVertical ? Size.Height : Size.Width) - length));
    }

    /// <inheritdoc/>
    private protected override void Hold(in PointerEvent e)
    {
        var (position, held) = (e.GetPosition(this), e.GetHeldPosition(this));
        var place = IsVertical ? held.Y : held.X;
        var isOnCap = Cap.Contains(position);

        // On its way to its place, the slider is seen away from there. The grip has this distance too.
        _grip = place - (isOnCap ? GetPlace(Value) : IsVertical ? position.Y : position.X);
        _hand = isOnCap ? place : double.NaN;

        // A finger can be about to scroll, and says so with its first way.
        if (!isOnCap && e.Kind != PointerKind.Touch)
        {
            MoveTo(held);
        }
    }

    /// <inheritdoc/>
    private protected override void Drag(in PointerEvent e) => MoveTo(e.GetHeldPosition(this));

    private void MoveTo(PointF64 position)
    {
        var place = IsVertical ? position.Y : position.X;
        var (start, way) = GetWay();
        if (place == _hand || way <= 0)
        {
            return;
        }

        _hand = place;
        var fraction = (place - _grip - start) / way;
        Change(GetAt(IsVertical || IsRightToLeft ? 1 - fraction : fraction));
    }
}
