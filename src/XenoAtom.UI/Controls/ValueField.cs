// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A line of text that stands for a value: <see cref="TextBox{T}"/>, <see cref="NumberBox{T}"/> and <see cref="PickerField{T}"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// The value changes with each key that makes a valid text. Otherwise it stays what it was, and <see cref="TextField.Error"/> says so. When somebody has
/// finished, a valid text is written as the value is: <c>007</c> becomes <c>7</c>.
/// </remarks>
public abstract partial class ValueField<T> : TextField
{
    private const int ShortLength = Text.ColorText.MaxLength;


    // The last value of the app that the text stands for.
    private T? _known;
    private bool _isKnown;

    // The values whose texts say less, such as 0.125 as "0.1", with the step that has made the text. So Undo brings back the value and not what its text says.
    private List<(int Step, T Value)>? _exact;

    private protected ValueField() : base(new FieldDocument(), isSecret: false)
    {
    }

    /// <summary>Gets the last value of the app that the text stands for.</summary>
    private protected T? KnownValue => _known;

    /// <summary>Gets the text with the steps of Undo.</summary>
    private protected FieldDocument Document => (FieldDocument)Editor.Text;

    /// <inheritdoc/>
    private protected override string? Problem => IsValid ? GetError(ValueProperty.GetValue()) : GetInvalidText();

    /// <inheritdoc/>
    /// <remarks>The text can be behind the value of the app until the next frame.</remarks>
    private protected override bool HasNoText => IsValid ? ValueProperty.GetValue() is not { } value || string.IsNullOrWhiteSpace(Write(value)) : !View.Shown.HasText;

    /// <summary>Gets or sets whether the text stands for a value.</summary>
    [Bindable]
    private protected partial bool IsValid { get; set; } = true;

    /// <inheritdoc/>
    private protected override bool CanWriteText => ValueProperty.CanWrite;

    /// <summary>Gets the property with the value.</summary>
    private protected abstract Binding<T> ValueProperty { get; }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        DescribeText(ref semantics);
    }

    /// <summary>Makes the value of a text.</summary>
    private protected abstract bool TryRead(string text, [MaybeNullWhen(false)] out T value);

    /// <summary>Makes the text of a value.</summary>
    private protected abstract string Write(T value);

    /// <summary>Makes the text of a value without a string, for a field that follows what somebody drags. It is the one of <see cref="Write"/>.</summary>
    /// <param name="value">The value.</param>
    /// <param name="destination">Where to write, with room for <see cref="ShortLength"/> characters.</param>
    /// <returns>The length, or -1 when the field does not do this.</returns>
    private protected virtual int WriteShort(T value, Span<char> destination) => -1;

    /// <summary>Gets what <see cref="TextField.Error"/> says while the text stands for no value.</summary>
    private protected abstract string GetInvalidText();

    /// <summary>Gets or sets the function of the app that knows what is wrong. It is bindable, so the error of another function is there at once.</summary>
    [Bindable]
    private partial Func<T, string?>? Validator { get; set; }

    /// <summary>Gets what is wrong with a value, or <see langword="null"/>.</summary>
    private protected virtual string? GetError(T value) => Validator?.Invoke(value);

    /// <summary>Gets whether the text can stand for a value now. The app can have changed what is valid since it was there.</summary>
    private protected virtual bool CanTake(T value) => true;

    private protected void SetCheck(Func<T, string?> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        VerifyAccess();
        Validator = check;
    }

    /// <inheritdoc/>
    internal override void ReadText()
    {
        var value = ValueProperty.GetValue();
        if (!_isKnown || !EqualityComparer<T>.Default.Equals(value, _known))
        {
            Show(value);
        }
    }

    /// <summary>Shows the value again, in the place of what somebody has written. A form calls this when somebody discards a text that stands for no value.</summary>
    /// <remarks>The value stays as it is, and what was written cannot be brought back.</remarks>
    public void ShowValue()
    {
        VerifyAccess();
        var value = ValueProperty.Peek();
        Load(Write(value) ?? "");
        Show(value);
        ShowText();
    }

    /// <summary>Lets the text be made again from the value, because it is written another way now.</summary>
    private protected void ForgetText() => _isKnown = false;

    /// <inheritdoc/>
    private protected override void TellText()
    {
        ForgetExact();
        if (!TryRead(Editor.Text.ToString()!, out var value))
        {
            IsValid = false;
            return;
        }

        Take(value);
    }

    /// <inheritdoc/>
    private protected override void TellUndone()
    {
        if (!TryGetExact(out var exact))
        {
            TellText();
        }
        else if (CanTake(exact))
        {
            Take(exact);
        }
        else
        {
            IsValid = false;
        }
    }

    /// <inheritdoc/>
    private protected override void FinishText()
    {
        // What was finished is a step of its own for Undo, also while a key is still down.
        _stepsBefore = null;
        using var untracked = Run.Untracked();
        if (!IsValid)
        {
            // The app can have changed what is valid.
            TellText();
        }

        if (IsValid)
        {
            var value = ValueProperty.GetValue();
            var text = Write(value) ?? "";
            if (!text.AsSpan().SequenceEqual(Editor.Text.ToString()) && !(TryGetExact(out var exact) && EqualityComparer<T>.Default.Equals(exact, value)))
            {
                // Undo still brings back what was written before.
                WriteFinished(text);
            }

            (_known, _isKnown) = (value, true);
            KeepExact(value);
            ShowText();
        }
    }

    /// <inheritdoc/>
    /// <remarks>The text can say less than the value, such as a time without its seconds.</remarks>
    private protected override void TakeText(TextField old)
    {
        if (old is not ValueField<T> box)
        {
            base.TakeText(old);
            return;
        }

        if (box.IsValid && box.Editor.Text.ToString() == box.Write(box.ValueProperty.GetValue()))
        {
            // Nobody is writing it now, so the new code says how it looks.
            Take(box.ValueProperty.GetValue());
            Show(ValueProperty.GetValue());
            return;
        }

        // A wrong text comes with the last good value.
        Load(box.Editor.Text.ToString()!);
        Take(box.ValueProperty.GetValue());
        IsValid = box.IsValid;
    }

    /// <summary>Gives the value to the app, for the text that is there.</summary>
    private protected void Take(T value)
    {
        IsValid = true;
        ValueProperty.SetValue(value);

        // The source can have made another one of it. The text stays what somebody writes until they have finished.
        (_known, _isKnown) = (ValueProperty.Peek(), true);
    }

    private void Show(T value)
    {
        (_known, _isKnown) = (value, true);
        IsValid = true;
        Span<char> memory = stackalloc char[ShortLength];
        if (WriteShort(value, memory) is >= 0 and var length)
        {
            if (!Document.IsText(memory[..length]))
            {
                Editor.Load(memory[..length]);
                _exact?.Clear();
            }

            AddExact(value);
            return;
        }

        var text = Write(value) ?? "";
        if (!text.AsSpan().SequenceEqual(Editor.Text.ToString()))
        {
            Load(text);
        }

        KeepExact(value);
    }

    /// <summary>Begins with another text, without anything to undo.</summary>
    private void Load(string text)
    {
        Editor.Load(text);
        _exact?.Clear();
    }

    /// <summary>Keeps the value of the text that has just been written, when the text says less.</summary>
    private protected void KeepExact(T value)
    {
        ForgetExact();
        if (!TryRead(Editor.Text.ToString()!, out var read) || !EqualityComparer<T>.Default.Equals(read, value))
        {
            (_exact ??= []).Add((Document.LastStep, value));
        }
    }

    /// <summary>Keeps the value of the text that has just been written. Whether the text says less would need a string.</summary>
    private void AddExact(T value)
    {
        ForgetExact();
        (_exact ??= []).Add((Document.LastStep, value));
    }

    /// <summary>Forgets the value of the text that is there, and of those that cannot come again.</summary>
    private void ForgetExact()
    {
        for (var i = (_exact?.Count ?? 0) - 1; i >= 0; i--)
        {
            var step = _exact![i].Step;
            if (step == Document.LastStep || !Document.HasStep(step))
            {
                _exact.RemoveAt(i);
            }
        }
    }

    private bool TryGetExact([MaybeNullWhen(false)] out T value)
    {
        for (var i = 0; i < _exact?.Count; i++)
        {
            if (_exact[i].Step == Document.LastStep)
            {
                value = _exact[i].Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
