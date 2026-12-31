// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A number that somebody sets by turning a knob, such as a gain or an angle. It needs less room than a <see cref="Slider"/>.</summary>
/// <remarks>
/// <code>
/// new Dial(gain) { Name = "Gain", Minimum = -60, Maximum = 12, Step = .5, DefaultValue = 0 }.OnCommitted(_ =&gt; Save());
/// new Dial(balance) { Name = "Balance", Minimum = -100, Maximum = 100, FillFrom = 0, DefaultValue = 0 };
/// new Dial(angle) { Name = "Angle", Maximum = 360, IsEndless = true };
/// </code>
/// <para>
/// The hand goes up or to the right for more, and may press anywhere on it. With Shift it goes ten times as far for the same change. One without an end follows the pointer around its
/// center instead, because there the direction is the value.
/// </para>
/// <para>A turn to the right is more, also from right to left. Write the number beside it, or let it show the number with <see cref="ShowsValue"/>.</para>
/// </remarks>
public sealed partial class Dial : RangeControl
{
    /// <summary>How far the hand goes for the whole range, in units. It is the same for a small and for a large dial.</summary>
    internal const double WholeWay = 200;

    // Where the hand was last, in this dial, and the place in the range that it has reached. The steps are only in the value that is written, so a slow hand reaches the next one too.
    private PointF64 _hand;
    private SizeF64 _grip;
    private double _place;

    // The place at which the hand began to count, its way since then, and how long the way for the whole range is. Many small ways are added before the division: parts of the range would
    // lose a little with each one, and the hand would end just before the largest value.
    private double _start;
    private double _way;
    private double _wholeWay;

    // How far the dot of the live value has turned, in whole turns. Only the drawing asks for it.
    private double _liveTurn;

    // A finger that has only pressed can be about to scroll.
    private bool _isWaiting;

    /// <summary>Initializes a new instance of the <see cref="Dial"/> class.</summary>
    public Dial()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Dial"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. The hand writes it.</param>
    public Dial(Source<double> value) => this.Value(value);

    /// <summary>Gets or sets how it looks. By default it is a knob in a track.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial DialKind Kind { get; set; }

    /// <summary>Gets or sets the color of the part up to the value and of the mark, such as one color for each group of a synthesizer. By default <see cref="ThemeColor.Accent"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; } = ThemeColor.Accent;

    /// <summary>Gets or sets several colors for the part up to the value, as zones or as a blend. They take the place of <see cref="Color"/>. By default <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ColorScale? Colors { get; set; }

    /// <summary>
    /// Gets or sets whether the number is on its face, as <see cref="RangeControl.Format"/> writes it. It is as large as there is room, and there is none where nobody could read it.
    /// By default there is none.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool ShowsValue { get; set; }

    /// <summary>
    /// Gets or sets whether it can be turned on and on, such as for an angle. The range is one whole turn then, clockwise from the top, and <see cref="RangeControl.Maximum"/> is the same
    /// place as <see cref="RangeControl.Minimum"/>: a person never gets it. Its <see cref="RangeControl.Scale"/> is always linear.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsEndless { get; set; }

    /// <summary>Gets or sets the value from which on the arc is filled, such as 0 in the middle of a balance. By default <see cref="double.NaN"/>: the smallest value.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double FillFrom { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets how far something else can move the value, such as an oscillator that moves a filter: a part of the whole way, from -1 to 1. A thin arc outside of the track shows it, and
    /// goes along when somebody turns the dial. By default <see cref="double.NaN"/>: there is no room for it. With 0 there is the room, so that the knob keeps its size.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Modulation { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets the value that is used right now, when something else moves it. A dot goes there evenly, outside of the track. By default <see cref="double.NaN"/>: there is none.
    /// </summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double LiveValue { get; set; } = double.NaN;

    /// <summary>Gets or sets what is on the face of the knob, such as an icon. It takes the place of the number. By default <see langword="null"/>. The pointer finds the dial there, unless the content takes it, as a button does.</summary>
    /// <exception cref="InvalidOperationException">The visual is in another one already.</exception>
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <summary>Gets where the value is in the range, from 0 to 1. One without an end goes around.</summary>
    public double Fraction => GetFraction(Value);

    /// <summary>Gets how far the dot of <see cref="LiveValue"/> has turned, in whole turns. Without an end it goes the shorter way to a new value, so this can be more than 1 or less than 0.</summary>
    internal double GetLiveTurn()
    {
        var turn = GetFraction(LiveValue);
        return _liveTurn = IsEndless ? _liveTurn + Math.IEEERemainder(turn - _liveTurn, 1) : turn;
    }

    /// <inheritdoc/>
    /// <remarks>A finger turns it up and down, and scrolls to the side. One without an end is turned in each direction.</remarks>
    protected internal override DragDirections TouchDrag => IsEndless ? DragDirections.Vertical | DragDirections.Horizontal : DragDirections.Vertical;

    /// <inheritdoc/>
    internal override ScaledRange Range => IsEndless ? new(Minimum, Maximum, ValueScale.Linear) : base.Range;

    /// <inheritdoc/>
    private protected override double Largest => IsEndless ? RangeMath.StepAround(Minimum, -1, Minimum, Maximum, KeyStep) : base.Largest;

    /// <summary>Gets where a value is in the range.</summary>
    /// <param name="value">The value.</param>
    /// <returns>0 for the smallest one, and 1 for the largest one.</returns>
    public double GetFraction(double value) => Range.GetFraction(IsEndless ? RangeMath.Wrap(value, Minimum, Maximum) : value);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDial(this);
    }

    /// <inheritdoc/>
    private protected override double GetNext(int steps, double step)
        => IsEndless ? RangeMath.StepAround(Value, steps, Minimum, Maximum, step) : base.GetNext(steps, step);

    /// <inheritdoc/>
    private protected override double GetAt(double fraction)
        => IsEndless ? GetNearest(RangeMath.GetValue(fraction, Minimum, Maximum, step: 0)) : base.GetAt(fraction);

    /// <inheritdoc/>
    private protected override double GetNearest(double value)
    {
        var nearest = base.GetNearest(ToRange(value));

        // The end is the start, so from the last step on this can be the nearest one.
        return IsEndless && !(nearest < Maximum && Math.Abs(nearest - ToRange(value)) <= Maximum - ToRange(value)) ? Minimum : nearest;
    }

    /// <inheritdoc/>
    private protected override void CheckRange()
    {
        // Without an end, each number is a place on the way around.
        if (!IsEndless)
        {
            base.CheckRange();
        }
    }

    /// <inheritdoc/>
    private protected override double ToRange(double value) => IsEndless ? RangeMath.Wrap(value, Minimum, Maximum) : base.ToRange(value);

    /// <inheritdoc/>
    private protected override void Hold(in PointerEvent e)
    {
        // On its way to its place, the dial is seen away from there. The grip is this distance, so nothing turns under a hand that rests.
        var (seen, held) = (e.GetPosition(this), e.GetHeldPosition(this));
        _grip = new SizeF64(held.X - seen.X, held.Y - seen.Y);
        (_hand, _place, _wholeWay, _isWaiting) = (GetHand(e), Fraction, 0, false);
        if (!IsEndless)
        {
            return;
        }

        // Who takes the mark does not move it. A press elsewhere brings it there.
        var place = DialShape.GetPlace(this, Bounds);
        var distance = double.Hypot(_hand.X - place.Center.X, _hand.Y - place.Center.Y);
        var angle = GetTurn(place.Center, place.GetPoint(place.GetAngle(Fraction), Math.Max(1, distance)), _hand);
        if (distance >= DialShape.Dead && Math.Abs(angle) * distance > DialShape.Grip)
        {
            _isWaiting = e.Kind == PointerKind.Touch;
            if (!_isWaiting)
            {
                PointTo(_hand);
            }
        }
    }

    /// <inheritdoc/>
    private protected override void Drag(in PointerEvent e)
    {
        var hand = GetHand(e);
        if (hand == _hand)
        {
            return;
        }

        var (last, longer) = (_hand, (e.Modifiers & KeyModifiers.Shift) != 0 ? FinePart : 1);
        _hand = hand;
        if (_isWaiting)
        {
            LetGo(e);
            return;
        }

        if (IsEndless)
        {
            var center = DialShape.GetPlace(this, Bounds).Center;
            Turn(GetTurn(center, last, hand), Math.Tau * longer);
        }
        else
        {
            Turn(hand.X - last.X - (hand.Y - last.Y), WholeWay * longer);
        }
    }

    /// <inheritdoc/>
    private protected override void LetGo(in PointerEvent e)
    {
        if (_isWaiting)
        {
            // It was no way to scroll, so the finger means the place.
            _isWaiting = false;
            PointTo(GetHand(e));
            return;
        }

        Drag(e);
    }

    /// <summary>Gets the place of the hand in the dial, as it was seen at the press.</summary>
    private PointF64 GetHand(in PointerEvent e)
    {
        var held = e.GetHeldPosition(this);
        return new PointF64(held.X - _grip.Width, held.Y - _grip.Height);
    }

    /// <summary>Gets how far something has turned around a center, from half a turn back to half a turn on. Near the center there is no direction.</summary>
    private static double GetTurn(PointF64 center, PointF64 from, PointF64 to)
    {
        var (a, b) = (new PointF64(from.X - center.X, from.Y - center.Y), new PointF64(to.X - center.X, to.Y - center.Y));
        return double.Hypot(a.X, a.Y) < DialShape.Dead || double.Hypot(b.X, b.Y) < DialShape.Dead ? 0 : Math.Atan2((a.X * b.Y) - (a.Y * b.X), (a.X * b.X) + (a.Y * b.Y));
    }

    /// <summary>Brings the mark of one without an end below the hand.</summary>
    private void PointTo(PointF64 hand)
    {
        var place = DialShape.GetPlace(this, Bounds);
        (_place, _wholeWay) = (0, 0);
        Turn(Math.Atan2(hand.Y - place.Center.Y, hand.X - place.Center.X) - place.Start, Math.Tau);
    }

    /// <summary>Goes on by a way of the hand.</summary>
    /// <param name="way">The way.</param>
    /// <param name="wholeWay">How long the way for the whole range is.</param>
    private void Turn(double way, double wholeWay)
    {
        if (wholeWay != _wholeWay)
        {
            (_start, _way, _wholeWay) = (_place, 0, wholeWay);
        }

        _way += way;
        _place = _start + (_way / _wholeWay);
        if (IsEndless)
        {
            _place = RangeMath.Wrap(_place, 0, 1);
        }
        else if (_place is < 0 or > 1)
        {
            // At an end the way back begins at once.
            _place = RangeMath.Clamp(_place, 0, 1);
            (_start, _way) = (_place, 0);
        }

        Change(GetAt(_place));
    }
}
