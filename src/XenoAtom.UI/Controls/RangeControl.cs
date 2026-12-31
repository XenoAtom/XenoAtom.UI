// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;

namespace XenoAtom.UI.Controls;

/// <summary>What a <see cref="Slider"/> and a <see cref="Dial"/> have in common: a number in a range that a person changes with the hand, the keys or a screen reader. An app cannot derive from it.</summary>
/// <remarks><see cref="Value"/> changes while the hand moves, and <see cref="Committed"/> comes once at the end.</remarks>
public abstract partial class RangeControl : Control
{
    /// <summary>How much further the hand goes with Shift, and how many fine steps are in one of an arrow.</summary>
    private protected const int FinePart = 10;

    private const int LargeStep = 10;

    // A change that has not ended: the value before it, whether the hand or a key has changed it, and whether a program has a part in it.
    private bool _isChanging;
    private double _before;
    private bool _isMoved;
    private bool _isOfProgram;

    // The key that changes the value while it is down.
    private HeldKey _key;

    // Whether somebody has changed it. Only then the value outlives a hot reload: else it is the one of the new code.
    private bool _isUsed;

    private protected RangeControl()
    {
    }

    /// <summary>
    /// Called when somebody has finished a change: the pointer or the key is up, or a screen reader has set a value. It is not called for a value of the app, and not after
    /// Escape.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Committed;

    /// <summary>Gets or sets the value. One outside of the range stays as it is, and is shown at the end.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Value { get; set; }

    /// <summary>Gets or sets the smallest value, at the left or at the bottom. By default 0.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Minimum { get; set; }

    /// <summary>Gets or sets the largest value. By default 1.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Maximum { get; set; } = 1;

    /// <summary>Gets or sets where a value is between both ends, such as <see cref="ValueScale.Logarithmic"/> for a frequency. By default <see cref="ValueScale.Linear"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ValueScale Scale { get; set; } = ValueScale.Linear;

    /// <summary>Gets or sets the distance between two values, from <see cref="Minimum"/> on. By default 0: the hand reaches each value, and an arrow goes a hundredth of the way.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Step { get; set; }

    /// <summary>Gets or sets the value to which a double click goes back. It has a mark. By default <see cref="double.NaN"/>: there is none.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double DefaultValue { get; set; } = double.NaN;

    /// <summary>Gets or sets the distance between two marks, from <see cref="Minimum"/> on. By default 0: there are none.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial double MarkDistance { get; set; }

    /// <summary>
    /// Gets or sets marks at chosen values. They take the place of those of <see cref="MarkDistance"/>. A <see cref="Dial"/> writes their names around it, and a <see cref="Slider"/> has only
    /// the marks. By default <see langword="null"/>.
    /// </summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial ValueMarks? Marks { get; set; }

    /// <summary>Gets whether somebody holds it with the pointer.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial bool IsPressed { get; private set; }

    /// <summary>Gets or sets what a screen reader says for a value, such as "3 dB". By default the name of its mark in <see cref="Marks"/>, or else the number.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial Func<double, string>? Format { get; set; }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <inheritdoc/>
    /// <remarks><see cref="IsPressed"/> has the bit 2.</remarks>
    protected override int FadingStates => base.FadingStates | (IsPressed ? 2 : 0);

    /// <summary>Gets the range with its scale.</summary>
    internal virtual ScaledRange Range => new(Minimum, Maximum, Scale);

    /// <summary>Gets how far an arrow goes, when it goes equally far everywhere.</summary>
    private protected virtual double KeyStep => Step > 0 ? Step : Math.Max(0, (Maximum / 100) - (Minimum / 100));

    /// <summary>Gets whether the smallest value is at the right, so that the arrow to the left goes up.</summary>
    private protected virtual bool IsMirrored => false;

    /// <summary>Gets the largest value that a person can choose.</summary>
    private protected virtual double Largest => Math.Max(Minimum, Maximum);

    /// <summary>Gets whether the value is one that a person can change.</summary>
    private protected virtual bool CanChange => Bind.Value.CanBeWritten();

    /// <summary>Gets whether the value is another one than before the change that ends.</summary>
    private protected virtual bool HasChanged => !Value.Equals(_before);

    private bool HasEqualSteps => Step > 0 || Range.IsLinear;

    private bool CanWrite => IsEffectivelyEnabled && CanChange;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        var value = Value;
        semantics.Role = Role.Slider;
        semantics.Range = new SemanticRange(value, Minimum, Maximum, HasEqualSteps ? KeyStep : Math.Max(0, GetNext(1, isFine: false) - RangeMath.Clamp(value, Minimum, Maximum)));
        semantics.Value = GetWords(value);
        if (IsPressed)
        {
            semantics.States |= SemanticStates.Pressed;
        }

        if (CanChange)
        {
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease | SemanticActions.SetValue;
        }
        else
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
                value = GetNext(request.Action == SemanticActions.Increase ? 1 : -1, isFine: false);
                break;
            case SemanticActions.SetValue:
                if (!double.TryParse(request.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !double.IsFinite(value))
                {
                    return false;
                }

                value = GetNearest(value);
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
            Change(ToRange(DefaultValue));
            Commit();
            return;
        }

        IsPressed = true;
        Begin();
        Hold(e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (IsPressed)
        {
            e.IsHandled = true;
            Drag(e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && IsPressed)
        {
            e.IsHandled = true;
            LetGo(e);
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
        if (e.Modifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return;
        }

        if (IsPressed)
        {
            // The hand has it. Only Escape means it.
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
            Key.Right => IsMirrored ? -1 : 1,
            Key.Left => IsMirrored ? 1 : -1,
            Key.PageUp => LargeStep,
            Key.PageDown => -LargeStep,
            Key.Home or Key.End => 0,
            _ => null,
        };
        if (steps is { } way && CanWrite)
        {
            (e.IsHandled, _key) = (true, new HeldKey(e));

            Change(way == 0 ? e.Key == Key.Home ? Minimum : Largest : GetNext(way, e.Modifiers == KeyModifiers.Shift));
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyUp(ref KeyEvent e)
    {
        // A key that is held changes the value again and again, and this is one change. Another key does not end it.
        if (!IsPressed && _isChanging && _key.IsOf(e))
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
    protected override void OnDetached() => (_isChanging, IsPressed) = (false, false);

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is RangeControl { _isUsed: true } control)
        {
            _isUsed = true;
            Write(control.Value);
        }
    }

    /// <summary>The hand takes it at a place.</summary>
    private protected abstract void Hold(in PointerEvent e);

    /// <summary>The hand that holds it is somewhere else.</summary>
    private protected abstract void Drag(in PointerEvent e);

    /// <summary>The hand lets it go at a place.</summary>
    private protected virtual void LetGo(in PointerEvent e) => Drag(e);

    /// <summary>Brings a value into the range.</summary>
    private protected virtual double ToRange(double value) => RangeMath.Clamp(value, Minimum, Maximum);

    /// <summary>Gets the value some steps further.</summary>
    /// <param name="steps">The number of steps, less than 0 for back.</param>
    /// <param name="isFine">Whether a step is a fine one. With a <see cref="Step"/> there is nothing between two of them.</param>
    private double GetNext(int steps, bool isFine)
    {
        var part = isFine && !(Step > 0) ? FinePart : 1;
        return HasEqualSteps ? GetNext(steps, KeyStep / part) : Range.GetNext(Value, steps / (100d * part));
    }

    /// <summary>Gets the value some steps further, when all steps are equal.</summary>
    private protected virtual double GetNext(int steps, double step) => RangeMath.StepBy(Value, steps, Minimum, Maximum, step);

    /// <summary>Gets the value at a place, from 0 to 1, that a person can choose.</summary>
    private protected virtual double GetAt(double fraction)
        => Range is { IsLinear: false } range ? Step > 0 ? GetNearest(range.GetValue(fraction)) : range.GetValue(fraction) : RangeMath.GetValue(fraction, Minimum, Maximum, Step);

    /// <summary>Gets the words for a value, or <see langword="null"/> for its number.</summary>
    internal string? GetWords(double value) => Format is { } format ? format(value) : Marks?.GetName(value);

    /// <summary>Gets the nearest value to a number that a person can choose.</summary>
    private protected virtual double GetNearest(double value) => Step > 0 ? RangeMath.GetValue(RangeMath.GetFraction(value, Minimum, Maximum), Minimum, Maximum, Step) : ToRange(value);

    private void Begin()
    {
        if (!_isChanging)
        {
            (_isChanging, _before, _isMoved, _isOfProgram) = (true, Value, false, false);
        }
    }

    /// <summary>Writes a value that a person wants. The change ends later.</summary>
    private protected void Change(double value)
    {
        Begin();
        if (!value.Equals(Value))
        {
            _isMoved = _isUsed = true;
            _isOfProgram |= SystemWindow?.PersonActedAt is null;
            Write(value);
        }
    }

    /// <summary>Ends a change. The app hears of it when there is another value than before, and somebody has changed it.</summary>
    private void Commit()
    {
        if (End() && HasChanged)
        {
            using var act = ProgramAct.BeginIf(_isOfProgram);
            Raise(CommittedEvent);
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
        if (End())
        {
            TakeBack();
        }
    }

    /// <summary>Writes the value from before the change.</summary>
    private protected virtual void TakeBack() => Write(_before);

    /// <summary>Ends a change.</summary>
    /// <returns>Whether there was one, and somebody has changed it.</returns>
    private bool End()
    {
        var isMoved = _isChanging && _isMoved;
        (_isChanging, IsPressed) = (false, false);
        return isMoved;
    }

    private void Write(double value)
    {
        if (CanChange)
        {
            Value = value;
        }
    }
}
