// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A line of text that stands for a value, such as a date or an address. For a number there is the <see cref="NumberBox{T}"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// <code>
/// var start = new State&lt;DateOnly&gt;(new DateOnly(2027, 1, 7));
/// TextBox.For&lt;DateOnly&gt;().Name("Start").Value(start).Validate(date => date.Year >= 2027 ? null : "Use a day from 2027 on.");
/// </code>
/// </remarks>
public sealed partial class TextBox<T> : ValueField<T>
{
    private readonly TextParser<T> _parse;
    private readonly Func<T, string> _format;

    /// <summary>Initializes a new instance of the <see cref="TextBox{T}"/> class. <see cref="TextBox.For{T}"/> makes one for numbers, dates and the like.</summary>
    /// <param name="parse">Makes the value of a text.</param>
    /// <param name="format">Makes the text of a value.</param>
    /// <param name="value">The value at the start.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parse"/> or <paramref name="format"/> is <see langword="null"/>.</exception>
    public TextBox(TextParser<T> parse, Func<T, string> format, T value)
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
    /// <see cref="UIStrings.InvalidValue"/>. A text of your own can say what works: "Use a day, such as 2027-01-07."
    /// </summary>
    [Bindable]
    public partial string? InvalidText { get; set; }

    /// <inheritdoc/>
    private protected override Binding<T> ValueProperty => Bind.Value;

    /// <summary>Sets what a value must be, beside being one.</summary>
    /// <param name="check">Gets the error of a value, or <see langword="null"/>. It says what is wrong and what works. The value stays as it is written.</param>
    /// <returns>This field.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public TextBox<T> Validate(Func<T, string?> check)
    {
        SetCheck(check);
        return this;
    }

    /// <inheritdoc/>
    private protected override TextInputKind GetKind() => InputKind == TextInputKind.Secret ? TextInputKind.Text : InputKind;

    /// <inheritdoc/>
    private protected override bool TryRead(string text, [MaybeNullWhen(false)] out T value) => _parse(text, out value);

    /// <inheritdoc/>
    private protected override string Write(T value) => _format(value);

    /// <inheritdoc/>
    private protected override string GetInvalidText() => InvalidText ?? UIStrings.Of(this).InvalidValue;
}
