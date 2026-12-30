// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive.Inspection;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A line of text that stands for a value, such as a number or a date.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// <code>
/// var port = new State&lt;int&gt;(5432);
/// TextBox.For&lt;int&gt;().Name("Port").Value(port).Validate(port => port is > 0 and &lt; 65536 ? null : "Use a number from 1 to 65535.")
/// </code>
/// <para>
/// The value changes with each key that makes a valid text. Otherwise it stays what it was, and <see cref="TextField.Error"/> says so. When somebody has
/// finished, a valid text is written as the value is: <c>007</c> becomes <c>7</c>.
/// </para>
/// </remarks>
public sealed partial class TextBox<T> : TextField
{
    private readonly TextParser<T> _parse;
    private readonly Func<T, string> _format;
    private Func<T, string?>? _check;

    // The last value of the app that the text stands for.
    private T? _known;
    private bool _isKnown;

    /// <summary>Initializes a new instance of the <see cref="TextBox{T}"/> class. <see cref="TextBox.For{T}"/> makes one for numbers, dates and the like.</summary>
    /// <param name="parse">Makes the value of a text.</param>
    /// <param name="format">Makes the text of a value.</param>
    /// <param name="value">The value at the start.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parse"/> or <paramref name="format"/> is <see langword="null"/>.</exception>
    public TextBox(TextParser<T> parse, Func<T, string> format, T value) : base(new TextDocument(), isSecret: false)
    {
        ArgumentNullException.ThrowIfNull(parse);
        ArgumentNullException.ThrowIfNull(format);
        (_parse, _format, Value) = (parse, format, value);
    }

    /// <summary>Gets or sets the value.</summary>
    [Bindable]
    public partial T Value { get; set; }

    /// <summary>Gets or sets what the text is. A keyboard on the screen shows other keys for a number.</summary>
    [Bindable]
    public partial TextInputKind InputKind { get; set; }

    /// <summary>
    /// Gets or sets what <see cref="TextField.Error"/> says while the text stands for no value, or <see langword="null"/> for
    /// <see cref="UIStrings.InvalidValue"/>. A text of your own can say what works: "Use a number from 1 to 65535."
    /// </summary>
    [Bindable]
    public partial string? InvalidText { get; set; }

    /// <inheritdoc/>
    public override string? Error => !IsValid ? InvalidText ?? UIStrings.Of(this).InvalidValue : _check?.Invoke(Value);

    /// <summary>Gets or sets whether the text stands for a value.</summary>
    [Bindable]
    private partial bool IsValid { get; set; } = true;

    /// <inheritdoc/>
    private protected override bool CanWriteText
    {
        get
        {
            if (!Bind.Value.IsBound)
            {
                return true;
            }

            using var untracked = Run.Untracked();
            return ReactiveInspector.GetOrigin(Bind.Value).Kind is ValueOriginKind.Writable or ValueOriginKind.Override;
        }
    }

    /// <summary>Sets what a value must be, beside being one.</summary>
    /// <param name="check">Gets the error of a value, or <see langword="null"/>. It says what is wrong and what works. The value stays as it is written.</param>
    /// <returns>This field.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public TextBox<T> Validate(Func<T, string?> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        VerifyAccess();
        _check = check;
        return this;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        DescribeText(ref semantics);
    }

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => InputKind == TextInputKind.Secret ? TextInputKind.Text : InputKind;

    /// <inheritdoc/>
    internal override void ReadText()
    {
        var value = Value;
        if (!_isKnown || !EqualityComparer<T>.Default.Equals(value, _known))
        {
            Show(value);
        }
    }

    /// <inheritdoc/>
    private protected override void TellText()
    {
        if (!_parse(Editor.Text.ToString()!, out var value))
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
            Show(Value);
            ShowText();
        }
    }

    /// <inheritdoc/>
    /// <remarks>The text can say less than the value, such as a time without its seconds.</remarks>
    private protected override void TakeText(TextField old)
    {
        if (old is not TextBox<T> { IsValid: true } box)
        {
            base.TakeText(old);
            return;
        }

        Editor.Load(box.Editor.Text.ToString()!);
        Take(box.Value);
    }

    /// <summary>Gives the value to the app, for the text that is there.</summary>
    private void Take(T value)
    {
        IsValid = true;
        Value = value;

        // The source can have made another one of it. The text stays what somebody writes until they have finished.
        (_known, _isKnown) = (Bind.Value.Peek(), true);
    }

    private void Show(T value)
    {
        (_known, _isKnown) = (value, true);
        IsValid = true;
        var text = _format(value) ?? "";
        if (!text.AsSpan().SequenceEqual(Editor.Text.ToString()))
        {
            Editor.Load(text);
        }
    }
}
