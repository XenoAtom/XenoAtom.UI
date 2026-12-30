// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Numerics;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A number that somebody writes, or changes by steps.</summary>
/// <typeparam name="T">The type of the number, such as <see cref="int"/>, <see cref="double"/> or <see cref="decimal"/>.</typeparam>
/// <remarks>
/// <code>
/// new NumberBox&lt;int&gt;(memory) { Name = "Memory", Unit = "MiB", Minimum = 64, Maximum = 65536, Step = 64 }
/// </code>
/// <para>
/// It takes a formula too: <c>1024/3</c>. A text that is no number, or one outside of the range, does not change the value, and <see cref="TextField.Error"/> says what
/// works. Numbers are read and written in the culture of the app.
/// </para>
/// </remarks>
public sealed partial class NumberBox<T> : ValueField<T>, IStepped where T : struct, INumber<T>, IMinMaxValue<T>
{
    private const int LargeStep = 10;

    // How far the hand goes for one step.
    private const double DragDistance = 4;

    private readonly TextBlock _unit;
    private readonly StepButtons _arrows;

    // The Format of the text that is there.
    private string? _shownFormat;

    // Whether the keyboard has just come, by the press that comes next. Then the hand can drag the number. Later it selects the text.
    private bool _isNew;

    // While the hand holds the number: where it was last, and the value before, with whether the text stood for it.
    private bool _isHeld;
    private double _hand;
    private T _before;
    private bool _wasValid;

    // The rest of a step, of the hand or of a wheel that goes finer than its steps.
    private double _rest;

    // The key that changes the value while it is down.
    private HeldKey _key;

    // Steps without an end between them are one for Undo: how many it had before them, and the text after the last one.
    private int? _stepsBefore;
    private int _stepsVersion;

    /// <summary>Initializes a new instance of the <see cref="NumberBox{T}"/> class.</summary>
    public NumberBox()
    {
        // A space of 3 between the number and its unit, and not the one between two parts.
        InsertChild(1, _unit = new TextBlock { Kind = TextKind.Code, Margin = new InsetsF64(-4, 0, 0, 0) });
        _unit.Text(() => Unit).Color(() => IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff).IsVisible(() => !string.IsNullOrEmpty(Unit));
        InsertChild(2, _arrows = new StepButtons(this));
        _arrows.IsVisible(() => HasSteps);

        // Without the keyboard the hand drags the number.
        this.Cursor(() => IsFocused || !HasSteps ? CursorShape.Text : CursorShape.ResizeHorizontal);
    }

    /// <summary>Initializes a new instance of the <see cref="NumberBox{T}"/> class.</summary>
    /// <param name="value">The value, such as a <see cref="State{T}"/>. The user writes it.</param>
    public NumberBox(Source<T> value) : this() => this.Value(value);

    /// <summary>Gets or sets the value. The app can set one outside of the range: then <see cref="TextField.Error"/> says so.</summary>
    [Bindable]
    public partial T Value { get; set; }

    /// <summary>Gets or sets the smallest value. By default the smallest one of the type.</summary>
    [Bindable]
    public partial T Minimum { get; set; } = T.MinValue;

    /// <summary>Gets or sets the largest value. By default the largest one of the type.</summary>
    [Bindable]
    public partial T Maximum { get; set; } = T.MaxValue;

    /// <summary>Gets or sets by how much an arrow changes the value. By default 1. With 0 there are no steps, and somebody can only write. Other numbers can be written too.</summary>
    [Bindable]
    public partial T Step { get; set; } = T.One;

    /// <summary>Gets or sets the unit after the number, such as "MiB". Somebody can write it too.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial string? Unit { get; set; }

    /// <summary>
    /// Gets or sets a format of .NET for the number, such as "0.00" or "N0". By default the shortest text that says the whole number. The text has to be a number that
    /// can be read again, so a format has no words and no percent.
    /// </summary>
    [Bindable]
    public partial string? Format { get; set; }

    /// <summary>
    /// Gets or sets what <see cref="TextField.Error"/> says while the text is no number of the range, or <see langword="null"/> for <see cref="UIStrings.InvalidNumber"/> and
    /// <see cref="UIStrings.GetNumberRange"/>.
    /// </summary>
    [Bindable]
    public partial string? InvalidText { get; set; }

    /// <inheritdoc/>
    internal override bool IsNumeric => true;

    /// <inheritdoc/>
    /// <remarks>The wheel changes the number while the field has the keyboard. Otherwise it scrolls what is around.</remarks>
    protected internal override bool IsScrollTarget => IsFocused && CanStepAtAll;

    /// <inheritdoc/>
    private protected override Visual LastTextPart => _unit;

    /// <inheritdoc/>
    private protected override Binding<T> ValueProperty => Bind.Value;

    bool IStepped.IsAtHand => (IsFocused || IsHovered) && IsEffectivelyEnabled;

    /// <summary>Gets whether the field has arrows. A disabled one keeps their room.</summary>
    private bool HasSteps => CanEdit && Step > T.Zero;

    private bool CanStepAtAll => HasSteps && IsEffectivelyEnabled;

    /// <summary>Sets what a value must be, beside being in the range.</summary>
    /// <param name="check">Gets the error of a value, or <see langword="null"/>. It says what is wrong and what works. The value stays as it is written.</param>
    /// <returns>This field.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public NumberBox<T> Validate(Func<T, string?> check)
    {
        SetCheck(check);
        return this;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.NumberBox;
        semantics.Range = new SemanticRange(double.CreateSaturating(Value), double.CreateSaturating(Minimum), double.CreateSaturating(Maximum), double.CreateSaturating(Step));
        if (Unit is { Length: > 0 } unit)
        {
            semantics.Value += $" {unit}";
        }

        if (CanStepAtAll)
        {
            semantics.Actions |= SemanticActions.Increase | SemanticActions.Decrease;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action is not (SemanticActions.Increase or SemanticActions.Decrease))
        {
            return base.OnAction(request);
        }

        if (!CanStepAtAll)
        {
            return false;
        }

        // It is a change of its own. One of a person that has not ended is over with it.
        EndSteps();
        StepBy(request.Action == SemanticActions.Increase ? 1 : -1);
        EndSteps();
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        _isNew = false;
        if (_isHeld)
        {
            // The hand has the number. Only Escape means it.
            if (e.Key == Key.Escape)
            {
                GoBack();
            }

            e.IsHandled = true;
            return;
        }

        int? steps = e.Modifiers != KeyModifiers.None ? null : e.Key switch
        {
            Key.Up => 1,
            Key.Down => -1,
            Key.PageUp => LargeStep,
            Key.PageDown => -LargeStep,
            _ => null,
        };
        if (steps is not { } way || !CanStepAtAll)
        {
            base.OnKeyDown(ref e);
            return;
        }

        (e.IsHandled, _key) = (true, new HeldKey(e));
        StepBy(way);
    }

    /// <inheritdoc/>
    protected internal override void OnKeyUp(ref KeyEvent e)
    {
        if (_key.IsOf(e))
        {
            // A key that is held changes the value again and again, and this is one change. Another key does not end it.
            e.IsHandled = true;
            EndSteps();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyCanceled()
    {
        if (_key.IsDown)
        {
            EndSteps();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
        _isNew = false;
        base.OnTextInput(e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        var isNew = _isNew;
        _isNew = false;
        if (!isNew || e.Button != PointerButton.Left || !CanStepAtAll)
        {
            base.OnPointerPressed(ref e);
            return;
        }

        CancelComposition();
        (_isHeld, _hand, _rest, _before, _wasValid) = (true, e.Position.X, 0, Value, IsValid);
        e.IsHandled = true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (!_isHeld)
        {
            base.OnPointerMoved(ref e);
            return;
        }

        e.IsHandled = true;
        if (e.IsDragging)
        {
            var way = IsRightToLeft ? _hand - e.Position.X : e.Position.X - _hand;
            _hand = e.Position.X;
            StepByPart(way / DragDistance * ((e.Modifiers & KeyModifiers.Shift) != 0 ? LargeStep : 1));
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (!_isHeld || e.Button != PointerButton.Left)
        {
            base.OnPointerReleased(ref e);
            return;
        }

        e.IsHandled = true;
        _isHeld = false;
        if (e.IsDragging)
        {
            EndSteps();
        }
        else
        {
            // Who presses on a number wants to write another one.
            SelectAll();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        if (_isHeld)
        {
            GoBack();
        }

        base.OnPointerCanceled();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerScrolled(ref PointerEvent e)
    {
        // Two fingers on a touch pad mean what is around.
        var scroll = e.Scroll;
        if (scroll.Y == 0 || !IsScrollTarget || !(scroll.Source == ScrollSource.Wheel || (scroll.Source == ScrollSource.Unknown && Math.Floor(scroll.Y) == scroll.Y)))
        {
            return;
        }

        e.IsHandled = true;
        StepByPart(-scroll.Y);
    }

    /// <inheritdoc/>
    protected internal override void OnFocusLost()
    {
        (_isNew, _key, _rest, _stepsBefore) = (false, default, 0, null);
        base.OnFocusLost();
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        (_isNew, _isHeld, _key, _rest, _stepsBefore) = (false, false, default, 0, null);
        base.OnDetached();
    }

    internal override void OnFocusGot()
    {
        base.OnFocusGot();
        _isNew = Window?.IsPressing == true;
    }

    internal override void OnReachedByTab()
    {
        _isNew = false;
        base.OnReachedByTab();
    }

    /// <inheritdoc/>
    internal override void ReadText()
    {
        if (Format != _shownFormat)
        {
            _shownFormat = Format;
            ForgetText();
        }

        base.ReadText();
    }

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => TextInputKind.Number;

    /// <inheritdoc/>
    private protected override bool TryRead(string text, out T value) => NumberReader.TryRead(text, Unit, CultureInfo.CurrentCulture, out value) && IsInRange(value);

    /// <inheritdoc/>
    private protected override string Write(T value) => value.ToString(Format, CultureInfo.CurrentCulture);

    /// <inheritdoc/>
    private protected override string GetInvalidText()
    {
        if (InvalidText is { } text)
        {
            return text;
        }

        // The end of a type says something only when somebody can come there, such as 0 of a number without a sign.
        var (minimum, maximum) = (Minimum, Maximum);
        return UIStrings.Of(this).GetNumberRange(minimum > T.MinValue || T.IsZero(minimum) ? Write(minimum) : null, maximum < T.MaxValue ? Write(maximum) : null);
    }

    /// <inheritdoc/>
    private protected override string? GetError(T value) => IsInRange(value) ? base.GetError(value) : GetInvalidText();

    bool IStepped.CanStep(int way) => way > 0 ? Value < Maximum : Value > Minimum;

    void IStepped.Step(int steps)
    {
        _isNew = false;
        if (CanStepAtAll)
        {
            StepBy(steps);
        }
    }

    void IStepped.EndSteps() => EndSteps();

    private void EndSteps()
    {
        (_key, _rest, _stepsBefore) = (default, 0, null);
        Commit(isEnter: false);
    }

    /// <inheritdoc/>
    private protected override void FinishText()
    {
        // What was finished is a step of its own for Undo, also while a key is still down.
        _stepsBefore = null;
        base.FinishText();
    }

    /// <summary>Goes a part of a step. The value changes when it is a whole one.</summary>
    private void StepByPart(double part)
    {
        _rest += Math.Clamp(part, -1000, 1000);
        var steps = (int)Math.Truncate(_rest);
        _rest -= steps;
        if (steps != 0)
        {
            StepBy(steps);
        }
    }

    private void StepBy(int steps)
    {
        BeginEdit();
        var value = NumberMath.StepBy(Value, steps, Minimum, Maximum, Step);
        if (!value.Equals(Value) || !IsValid)
        {
            Change(value);
        }
    }

    /// <summary>Writes a value as somebody would do. The text is written after it, because the source can make another one of it.</summary>
    private void Change(T value)
    {
        CancelComposition();
        Take(value);
        if (_stepsBefore is null || Document.Version != _stepsVersion)
        {
            _stepsBefore = Document.UndoCount;
        }

        TakeStepsBack();
        ReplaceText(Write(Value));
        KeepExact(Value);
        _stepsVersion = Document.Version;
    }

    /// <summary>Takes the texts of the steps back that have not ended.</summary>
    private void TakeStepsBack()
    {
        while (Document.UndoCount > _stepsBefore && Editor.Undo())
        {
        }
    }

    /// <summary>Ends a drag, and the value is the one before it.</summary>
    private void GoBack()
    {
        _isHeld = false;
        if (CanEdit && _stepsBefore is not null && Document.Version == _stepsVersion)
        {
            CancelComposition();
            Take(_before);
            TakeStepsBack();
            Document.ForgetUndone();
            IsValid = _wasValid;
            ShowText();
        }
        else if (CanEdit && !Value.Equals(_before))
        {
            // The app has written another value meanwhile.
            Change(_before);
        }

        _stepsBefore = null;
        ForgetEdit();
    }

    /// <inheritdoc/>
    private protected override bool CanTake(T value) => IsInRange(value);

    private bool IsInRange(T value) => value >= Minimum && value <= Maximum;
}
