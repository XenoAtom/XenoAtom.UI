// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A number that somebody sets by its place, such as a volume.</summary>
/// <remarks>
/// <code>
/// new Slider(gain) { Minimum = -60, Maximum = 12, Step = .5, DefaultValue = 0 }.OnValueCommitted(_ =&gt; Save());
/// </code>
/// <see cref="Value"/> changes while the cap moves, and <see cref="ValueCommitted"/> comes once at the end.
/// </remarks>
public sealed partial class Slider : Control
{
    private const int LargeStep = 10;

    // The value before a change that has not ended, or NaN.
    private double _before = double.NaN;

    // Where the hand holds the cap, from its center.
    private double _grip;

    // Where the hand was last, or NaN. Who only presses on the cap does not move it, also not to the nearest step.
    private double _hand;

    // Whether somebody has moved it. Only then the value outlives a hot reload: else it is the one of the new code.
    private bool _isUsed;

    /// <summary>Initializes a new instance of the <see cref="Slider"/> class.</summary>
    public Slider()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Slider"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. The hand writes it.</param>
    public Slider(Source<double> value) => this.Value(value);

    /// <summary>
    /// Called when somebody has finished a change: the pointer or the key is up, or a screen reader has set a value. It is not called for a value of the app, and not after
    /// Escape.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? ValueCommitted;

    /// <summary>Gets or sets the value. One outside of the range stays as it is, and the cap is at the end.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Value { get; set; }

    /// <summary>Gets or sets the smallest value, at the left or at the bottom. By default 0.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Minimum { get; set; }

    /// <summary>Gets or sets the largest value. By default 1.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Maximum { get; set; } = 1;

    /// <summary>Gets or sets the distance between two values, from <see cref="Minimum"/> on. By default 0: the hand reaches each value, and an arrow goes a hundredth of the range.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Step { get; set; }

    /// <summary>Gets or sets the value to which a double click goes back. It has a mark. By default <see cref="double.NaN"/>: there is none.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double DefaultValue { get; set; } = double.NaN;

    /// <summary>Gets or sets the distance between two marks, from <see cref="Minimum"/> on. By default 0: there are none.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double MarkDistance { get; set; }

    /// <summary>Gets or sets whether the slider goes up, and not to the side.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial bool IsVertical { get; set; }

    /// <summary>Gets whether somebody holds the cap.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsPressed { get; private set; }

    /// <summary>Gets or sets what a screen reader says for a value, such as "3 dB". By default the number.</summary>
    public Func<double, string>? Format { get; set; }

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
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks>A finger moves the cap, and scrolls in the other direction.</remarks>
    protected internal override DragDirections TouchDrag => IsVertical ? DragDirections.Vertical : DragDirections.Horizontal;

    /// <inheritdoc/>
    /// <remarks><see cref="IsPressed"/> has the bit 2.</remarks>
    protected override int FadingStates => base.FadingStates | (IsPressed ? 2 : 0);

    private double KeyStep => Step > 0 ? Step : (Maximum - Minimum) / 100;

    private bool CanWrite => IsEffectivelyEnabled && ((Binding)Bind.Value).CanBeWritten();

    /// <summary>Gets the place of a value on the way of the cap, from the left or from the top.</summary>
    /// <param name="value">The value. One outside of the range is at its end.</param>
    /// <returns>The place of the center of the cap.</returns>
    public double GetPlace(double value)
    {
        var (start, way) = GetWay();
        var fraction = RangeMath.GetFraction(value, Minimum, Maximum);
        return start + (way * (IsVertical || IsRightToLeft ? 1 - fraction : fraction));
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetSlider(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        var value = Value;
        semantics.Role = Role.Slider;
        semantics.Range = new SemanticRange(value, Minimum, Maximum, KeyStep);
        semantics.Value = Format?.Invoke(value);
        semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease | SemanticActions.SetValue;
        if (IsPressed)
        {
            semantics.States |= SemanticStates.Pressed;
        }

        if (!((Binding)Bind.Value).CanBeWritten())
        {
            semantics.States |= SemanticStates.ReadOnly;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        double value;
        switch (request.Action)
        {
            case SemanticActions.Increase or SemanticActions.Decrease:
                value = RangeMath.StepBy(Value, request.Action == SemanticActions.Increase ? 1 : -1, Minimum, Maximum, KeyStep);
                break;
            case SemanticActions.SetValue:
                if (!double.TryParse(request.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !double.IsFinite(value))
                {
                    return false;
                }

                value = RangeMath.GetValue(RangeMath.GetFraction(value, Minimum, Maximum), Minimum, Maximum, Step);
                break;
            default:
                return base.OnAction(request);
        }

        if (!CanWrite)
        {
            return false;
        }

        // It is a change of its own. One of a person that has not ended is over with it.
        Commit();
        Change(value);
        Commit();
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;
        if (!CanWrite)
        {
            return;
        }

        Commit();
        if (e.ClickCount == 2 && double.IsFinite(DefaultValue))
        {
            Change(DefaultValue);
            Commit();
            return;
        }

        IsPressed = true;
        _before = Value;
        var position = e.GetPosition(this);
        var place = IsVertical ? position.Y : position.X;
        var isOnCap = Cap.Contains(position);
        _grip = isOnCap ? place - GetPlace(Value) : 0;

        _hand = isOnCap ? place : double.NaN;

        // A finger can be about to scroll, and says so with its first way.
        if (!isOnCap && e.Kind != PointerKind.Touch)
        {
            MoveTo(position);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (IsPressed)
        {
            e.IsHandled = true;
            MoveTo(e.GetPosition(this));
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && IsPressed)
        {
            e.IsHandled = true;
            MoveTo(e.GetPosition(this));
            Commit();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        if (IsPressed)
        {
            GoBack();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        if (IsPressed)
        {
            // The hand has the cap. Only Escape means it.
            if (e.Key == Key.Escape)
            {
                e.IsHandled = true;
                GoBack();
            }

            return;
        }

        int? steps = e.Key switch
        {
            Key.Up => 1,
            Key.Down => -1,
            Key.Right => IsRightToLeft && !IsVertical ? -1 : 1,
            Key.Left => IsRightToLeft && !IsVertical ? 1 : -1,
            Key.PageUp => LargeStep,
            Key.PageDown => -LargeStep,
            Key.Home or Key.End => 0,
            _ => null,
        };
        if (steps is { } way && CanWrite)
        {
            e.IsHandled = true;
            Change(way == 0 ? e.Key == Key.Home ? Minimum : Math.Max(Minimum, Maximum) : RangeMath.StepBy(Value, way, Minimum, Maximum, KeyStep));
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyUp(ref KeyEvent e)
    {
        // A key that is held changes the value again and again, and this is one change.
        if (!IsPressed && !double.IsNaN(_before))
        {
            e.IsHandled = true;
            Commit();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyCanceled() => CommitKeys();

    /// <inheritdoc/>
    protected internal override void OnFocusLost() => CommitKeys();

    /// <inheritdoc/>
    protected override void OnDetached() => (_before, IsPressed) = (double.NaN, false);

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is Slider { _isUsed: true } slider)
        {
            _isUsed = true;
            Write(slider.Value);
        }
    }

    /// <summary>Gets the size of the cap: along its way, and across.</summary>
    internal static (double Length, double Breadth) GetCap(ThemeSizes sizes) => (sizes.SmallIcon - 2, sizes.Icon + 2);

    /// <summary>Gets where the center of the cap can be: it begins inside, so that the cap is never cut off.</summary>
    private (double Start, double Way) GetWay()
    {
        var length = GetCap(Scope!.Sizes).Length;
        return (length / 2, Math.Max(0, (IsVertical ? Size.Height : Size.Width) - length));
    }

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
        Change(RangeMath.GetValue(IsVertical || IsRightToLeft ? 1 - fraction : fraction, Minimum, Maximum, Step));
    }

    private void Change(double value)
    {
        if (double.IsNaN(_before))
        {
            _before = Value;
        }

        if (value != Value)
        {
            _isUsed = true;
            Write(value);
        }
    }

    /// <summary>Ends a change. The app hears of it when there is another value than before.</summary>
    private void Commit()
    {
        var before = _before;
        (_before, IsPressed) = (double.NaN, false);
        if (!double.IsNaN(before) && Value != before)
        {
            Raise(ValueCommittedEvent);
        }
    }

    private void CommitKeys()
    {
        if (!IsPressed)
        {
            Commit();
        }
    }

    /// <summary>Ends a change, and the value is the one before it.</summary>
    private void GoBack()
    {
        var before = _before;
        (_before, IsPressed) = (double.NaN, false);
        if (!double.IsNaN(before))
        {
            Write(before);
        }
    }

    private void Write(double value)
    {
        if (((Binding)Bind.Value).CanBeWritten())
        {
            Value = value;
        }
    }
}
