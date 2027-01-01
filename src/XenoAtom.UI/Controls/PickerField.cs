// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A field for a value that somebody writes, changes by steps, or chooses from what opens below it: <see cref="DatePicker"/> and <see cref="TimePicker"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// Up and Down change the part of the text with the caret, such as the month. Alt+Down opens what there is to choose from, and Escape closes it. A text that is not whole
/// yet, or that is outside of the limits, does not change the value, and <see cref="TextField.Error"/> says what works.
/// </remarks>
public abstract partial class PickerField<T> : ValueField<T?> where T : struct, IComparable<T>
{
    private readonly bool _isNeverEmpty;
    private readonly FieldButton _button;
    private Popup? _popup;

    // Follows the value while the popup is open.
    private Run? _follow;

    // The last text of an error with what it was made from. A field asks for it with each layout and each picture.
    private (UIStrings Strings, bool IsRange, T First, T Last, string Text)? _error;

    // Somebody has left the field or has pressed Enter, so a short form such as 9 means a whole value.
    private bool _isFinished;

    private protected PickerField(IconData icon, bool isNeverEmpty)
    {
        _isNeverEmpty = isNeverEmpty;
        InsertChild(1, _button = new FieldButton(this, icon, Toggle));
    }

    /// <summary>Gets whether what somebody can choose from is open.</summary>
    [Bindable]
    public partial bool IsOpen { get; private set; }

    /// <inheritdoc/>
    internal override bool IsCode => true;

    /// <inheritdoc/>
    private protected override Visual? EndPart => _button;

    /// <summary>Gets the first value that can be written: the one of the app, or the first one that the text can say.</summary>
    private protected abstract T Smallest { get; }

    /// <summary>Gets the last value that can be written.</summary>
    private protected abstract T Largest { get; }

    /// <summary>Gets whether the app allows no value.</summary>
    private protected abstract bool AllowsNone { get; }

    /// <summary>Gets the parts that a text of this kind can have. The first one changes when the caret is at none.</summary>
    private protected abstract ReadOnlySpan<DatePart> Parts { get; }

    /// <summary>Gets the time of now where the user is.</summary>
    private protected DateTimeOffset Now => (SystemWindow?.Application?.TimeProvider ?? TimeProvider.System).GetLocalNow();

    /// <summary>Gets or sets whether the text is a value that is outside of the limits.</summary>
    [Bindable]
    private partial bool IsOutside { get; set; }

    /// <summary>Opens what somebody can choose from. It does nothing when it is open, while the field cannot be changed, or when the limits leave nothing to choose.</summary>
    /// <exception cref="InvalidOperationException">The field is not in a window, or this is not the UI thread.</exception>
    public void Open()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        if (IsOpen || !CanEdit || !IsEffectivelyEnabled || !HasRange)
        {
            return;
        }

        // What was written counts, and it begins there.
        CancelComposition();
        BeginEdit();
        Commit(isEnter: false);
        if (_popup is null)
        {
            _popup = new Popup(CreateChoices()) { Kind = FloatKind.List, TakesKeyboard = false, Padding = ChoicesPadding, HasReason = () => CanEdit && IsEffectivelyEnabled };
            _popup.Closed += (_, _) =>
            {
                IsOpen = false;
                _follow?.Dispose();
                _follow = null;
            };
        }

        ShowChoices(ValueProperty.Peek());
        _popup.Open(this);
        IsOpen = _popup.IsOpen;
        if (IsOpen)
        {
            _follow = SystemWindow!.Queue.Add(() =>
            {
                var value = ValueProperty.GetValue();
                using var untracked = Run.Untracked();
                ShowChosen(value);
            });
            TakeKeyboard();
        }
    }

    /// <summary>Closes it, and nothing is chosen. It does nothing when it is closed.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close()
    {
        VerifyAccess();
        _popup?.Close();
    }

    /// <summary>Gets the space around what opens.</summary>
    private protected abstract InsetsF64 ChoicesPadding { get; }

    /// <summary>Makes what opens. It is used again each time.</summary>
    private protected abstract Visual CreateChoices();

    /// <summary>Brings what opens to the value.</summary>
    private protected abstract void ShowChoices(T? value);

    /// <summary>Marks the value in what has opened, because the app can have another one now. The keys stay where somebody is.</summary>
    private protected abstract void ShowChosen(T? value);

    /// <summary>Gives the keyboard to what has opened.</summary>
    private protected abstract void TakeKeyboard();

    /// <summary>Reads a text.</summary>
    /// <param name="text">The text, which is not empty.</param>
    /// <param name="isFinished">Whether somebody has written all.</param>
    /// <param name="value">The value, also one that is outside of the limits.</param>
    private protected abstract bool TryReadValue(string text, bool isFinished, out T value);

    /// <summary>Writes a value.</summary>
    private protected abstract string WriteValue(T value);

    /// <summary>Gets what the app wants the error to say, or <see langword="null"/>.</summary>
    private protected abstract string? OwnInvalidText { get; }

    /// <summary>Gets a value that shows how one is written.</summary>
    private protected abstract T Example { get; }

    /// <summary>Makes what the error says about a text that is no value.</summary>
    private protected abstract string MakeInvalidText(UIStrings strings, T example);

    /// <summary>Makes what the error says about a value outside of the limits.</summary>
    private protected abstract string MakeRangeText(UIStrings strings, T first, T last);

    /// <summary>Gets the value with which the steps begin when there is none.</summary>
    private protected abstract T GetStart();

    /// <summary>Changes a part of a value by one. It can go outside of the limits.</summary>
    private protected abstract T StepPart(T value, DatePart part, int way);

    private protected abstract DatePart FindPart(string text, int index);

    private protected abstract Range FindPlace(string text, DatePart part);

    /// <summary>Takes what somebody has chosen, and closes.</summary>
    internal void Choose(T value)
    {
        Close();
        BeginEdit();
        if (!CanEdit || !IsEffectivelyEnabled || !IsInRange(value))
        {
            return;
        }

        if (!IsValid || !EqualityComparer<T?>.Default.Equals(ValueProperty.Peek(), value))
        {
            // It is a change of its own.
            ForgetSteps();
            Change(value);
            EndSteps();
        }

        Raise(CellEditing.FinishedEvent);
    }

    /// <summary>Gets the nearest value inside of the limits.</summary>
    private protected T Limit(T value) => value.CompareTo(Largest) > 0 ? Largest : value.CompareTo(Smallest) < 0 ? Smallest : value;

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.States |= IsOpen ? SemanticStates.Expanded : SemanticStates.Collapsed;
        if (CanEdit)
        {
            semantics.Actions |= IsOpen ? SemanticActions.Collapse : SemanticActions.Expand;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Expand:
                // What opens does not stay while its field is out of sight.
                ScrollIntoView(Motion.None);
                Open();
                return Bind.IsOpen.Peek();
            case SemanticActions.Collapse:
                Close();
                return true;
            default:
                return base.OnAction(request);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Key is Key.Up or Key.Down)
        {
            if (e.Modifiers == KeyModifiers.Alt)
            {
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    Open();
                }

                return;
            }

            if (e.Modifiers == KeyModifiers.None && CanEdit && IsEffectivelyEnabled && HasRange)
            {
                HoldKey(ref e);
                StepBy(e.Key == Key.Up ? 1 : -1);
                return;
            }
        }

        base.OnKeyDown(ref e);
    }

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => TextInputKind.Text;

    /// <inheritdoc/>
    private protected override void TellText()
    {
        base.TellText();
        IsOutside = !IsValid && Editor.Text.ToString() is { Length: > 0 } text && TryReadValue(text, _isFinished, out _);
    }

    /// <inheritdoc/>
    private protected override void FinishText()
    {
        _isFinished = true;
        try
        {
            base.FinishText();
        }
        finally
        {
            _isFinished = false;
        }
    }

    /// <inheritdoc/>
    private protected override bool TryRead(string text, out T? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return AllowsNone && !_isNeverEmpty;
        }

        if (!TryReadValue(text, _isFinished, out var read) || !IsInRange(read))
        {
            return false;
        }

        value = read;
        return true;
    }

    /// <inheritdoc/>
    private protected override string Write(T? value) => value is { } some ? WriteValue(some) : "";

    /// <inheritdoc/>
    private protected override string GetInvalidText() => GetErrorText(IsOutside);

    /// <inheritdoc/>
    private protected override string? GetError(T? value) => value is { } some && !IsInRange(some) ? GetErrorText(isRange: true) : base.GetError(value);

    /// <inheritdoc/>
    private protected override bool CanTake(T? value) => value is { } some ? IsInRange(some) : AllowsNone && !_isNeverEmpty;

    private string GetErrorText(bool isRange)
    {
        if (OwnInvalidText is { } own)
        {
            return own;
        }

        var strings = UIStrings.Of(this);
        var (first, last) = isRange ? (Smallest, Largest) : (Example, default);
        if (_error is not { } error || !ReferenceEquals(error.Strings, strings) || error.IsRange != isRange || error.First.CompareTo(first) != 0 || error.Last.CompareTo(last) != 0)
        {
            _error = error = (strings, isRange, first, last, isRange ? MakeRangeText(strings, first, last) : MakeInvalidText(strings, first));
        }

        return error.Text;
    }

    /// <summary>Gets whether there is a value inside of the limits. The calendar can end before the first one of the app.</summary>
    private bool HasRange => Smallest.CompareTo(Largest) <= 0;

    private bool IsInRange(T value) => value.CompareTo(Smallest) >= 0 && value.CompareTo(Largest) <= 0;

    private void Toggle()
    {
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    /// <summary>Changes the part of the text where somebody is, and selects it.</summary>
    private void StepBy(int way)
    {
        using var untracked = Run.Untracked();
        CancelComposition();
        BeginEdit();
        if (!IsValid)
        {
            // A short form that somebody has just written is where the steps begin.
            FinishText();
        }

        var part = GetPart();
        T? value = ValueProperty.Peek() is { } last ? Limit(StepPart(last, part, way)) : Limit(GetStart());
        if (!IsValid || !EqualityComparer<T?>.Default.Equals(value, ValueProperty.Peek()))
        {
            Change(value);
        }

        var text = Editor.Text.ToString()!;
        var (start, length) = FindPlace(text, part).GetOffsetAndLength(text.Length);
        Editor.Select(start, new TextPosition(start + length));
        ShowText();
    }

    /// <summary>Gets the part that is selected, or the one with the caret. When more is selected, it is the first one of <see cref="Parts"/>.</summary>
    private DatePart GetPart()
    {
        var (text, selection) = (Editor.Text.ToString()!, Editor.Selection);
        if (selection.IsEmpty)
        {
            return FindPart(text, selection.Caret.Index);
        }

        foreach (var part in Parts)
        {
            var (start, length) = FindPlace(text, part).GetOffsetAndLength(text.Length);
            if (length > 0 && selection.Start >= start && selection.End <= start + length)
            {
                return part;
            }
        }

        return Parts[0];
    }
}

/// <summary>Lets a field that can have no value write one that has always one. No value never goes there.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
internal sealed class SomeAccessor<T> : BindingAccessor<T?> where T : struct
{
    // Whether it can be written is asked of the accessor, so there are two.
    private static readonly SomeAccessor<T> s_writable = new(isReadOnly: false);
    private static readonly SomeAccessor<T> s_readOnly = new(isReadOnly: true);

    private SomeAccessor(bool isReadOnly) : base("Value", isReadOnly, isCorrected: false)
    {
    }

    /// <summary>Makes the source of a field.</summary>
    public static Source<T?> From(Source<T> source)
        => source.IsConstant ? new Source<T?>(source.GetValue()) : new Binding<T?>(new Some(source.Binding), source.Binding.CanWrite ? s_writable : s_readOnly);

    /// <inheritdoc/>
    public override T? GetValue(object owner) => ((Some)owner).Binding.GetValue();

    /// <inheritdoc/>
    public override void SetValue(object owner, T? value)
    {
        if (value is { } some)
        {
            ((Some)owner).Binding.SetValue(some);
        }
    }

    private sealed class Some(Binding<T> binding)
    {
        public Binding<T> Binding => binding;
    }
}
