// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A line of text that stands for a value: <see cref="TextBox{T}"/> and <see cref="NumberBox{T}"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// The value changes with each key that makes a valid text. Otherwise it stays what it was, and <see cref="TextField.Error"/> says so. When somebody has
/// finished, a valid text is written as the value is: <c>007</c> becomes <c>7</c>.
/// </remarks>
public abstract partial class ValueField<T> : TextField
{
    private Func<T, string?>? _check;

    // The last value of the app that the text stands for.
    private T? _known;
    private bool _isKnown;

    private protected ValueField() : base(new TextDocument(), isSecret: false)
    {
    }

    /// <inheritdoc/>
    public override string? Error => IsValid ? GetError(ValueProperty.GetValue()) : GetInvalidText();

    /// <summary>Gets or sets whether the text stands for a value.</summary>
    [Bindable]
    private protected partial bool IsValid { get; set; } = true;

    /// <inheritdoc/>
    private protected override bool CanWriteText => !ValueProperty.IsBound || ((Binding)ValueProperty).CanBeWritten();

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

    /// <summary>Gets what <see cref="TextField.Error"/> says while the text stands for no value.</summary>
    private protected abstract string GetInvalidText();

    /// <summary>Gets what is wrong with a value, or <see langword="null"/>.</summary>
    private protected virtual string? GetError(T value) => _check?.Invoke(value);

    private protected void SetCheck(Func<T, string?> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        VerifyAccess();
        _check = check;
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

    /// <summary>Lets the text be made again from the value, because it is written another way now.</summary>
    private protected void ForgetText() => _isKnown = false;

    /// <inheritdoc/>
    private protected override void TellText()
    {
        if (!TryRead(Editor.Text.ToString()!, out var value))
        {
            IsValid = false;
            return;
        }

        Take(value);
    }

    /// <inheritdoc/>
    private protected override void FinishText()
    {
        using var untracked = Run.Untracked();
        if (IsValid)
        {
            Show(ValueProperty.GetValue());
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

        // A wrong text comes with the last good value.
        Editor.Load(box.Editor.Text.ToString()!);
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
        var text = Write(value) ?? "";
        if (!text.AsSpan().SequenceEqual(Editor.Text.ToString()))
        {
            Editor.Load(text);
        }
    }
}
