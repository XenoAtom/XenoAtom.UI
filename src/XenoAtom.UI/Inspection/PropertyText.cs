// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;

namespace XenoAtom.UI.Inspection;

/// <summary>Makes a text of a value of a property, and a value of a text. It is the same text in every culture.</summary>
/// <typeparam name="T">The type of the property.</typeparam>
/// <remarks><see cref="PropertyText"/> creates it. The generator chooses which one fits a property.</remarks>
public abstract class PropertyText<T>
{
    private T? _default;
    private bool _hasDefault;

    private protected PropertyText(string typeName)
    {
        ArgumentNullException.ThrowIfNull(typeName);
        TypeName = typeName;
    }

    /// <summary>Gets the name of the type as in C#, such as <c>double</c> or <c>string?</c>.</summary>
    public string TypeName { get; }

    /// <summary>Gets whether <see cref="TryParse"/> can read a value. Otherwise a value is only shown.</summary>
    public virtual bool CanParse => true;

    /// <summary>Gets the texts of all values, when there are only a few and each is one of them, or <see langword="null"/>.</summary>
    internal virtual string[]? Names => null;

    /// <summary>Makes a text of a value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or <see langword="null"/> when the value is <see langword="null"/>. An empty string has an empty text.</returns>
    public abstract string? Format(T value);

    /// <summary>Reads a value.</summary>
    /// <param name="text">The text, or <see langword="null"/> for the value <see langword="null"/>.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="false"/> when the text is no value of the type, or when the type can only be shown.</returns>
    public abstract bool TryParse(string? text, [MaybeNullWhen(false)] out T value);

    /// <summary>Makes a copy that knows the default of the property, which is the value in its declaration.</summary>
    /// <param name="value">The default.</param>
    /// <returns>The copy.</returns>
    public PropertyText<T> WithDefault(T value)
    {
        var text = (PropertyText<T>)MemberwiseClone();
        (text._default, text._hasDefault) = (value, true);
        return text;
    }

    /// <summary>Gets the default of the property.</summary>
    /// <param name="value">The default.</param>
    /// <returns><see langword="false"/> when it is not known, such as when the declaration calls a method.</returns>
    public bool TryGetDefault([MaybeNullWhen(false)] out T value)
    {
        value = _default;
        return _hasDefault;
    }
}

/// <summary>Creates a <see cref="PropertyText{T}"/> for a type. Generated code calls these methods, and they need no reflection.</summary>
public static class PropertyText
{
    /// <summary>Creates the text of numbers. A comma is an error, because it could stand for a decimal point.</summary>
    /// <typeparam name="T">The type of the number.</typeparam>
    /// <param name="typeName">The name of the type as in C#.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="typeName"/> is <see langword="null"/>.</exception>
    public static PropertyText<T> Number<T>(string typeName) where T : INumberBase<T> => new NumberText<T>(typeName);

    /// <summary>Creates the text of an enum: its names, in small or capital letters.</summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <param name="typeName">The name of the type as in C#.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="typeName"/> is <see langword="null"/>.</exception>
    public static PropertyText<T> Enum<T>(string typeName) where T : struct, Enum => new EnumText<T>(typeName);

    /// <summary>Creates the text of a type that reads and writes its text itself, such as <see cref="string"/> or <see cref="ThemeColor"/>.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="typeName">The name of the type as in C#.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="typeName"/> is <see langword="null"/>.</exception>
    public static PropertyText<T> Parsable<T>(string typeName) where T : IParsable<T> => new ParsableText<T>(typeName);

    /// <summary>Creates the text of a type parameter with <c>?</c> that can stand for a class or for a value type. Only a class can be <see langword="null"/>.</summary>
    /// <typeparam name="T">The type without <c>?</c>.</typeparam>
    /// <param name="typeName">The name of the type as in C#, without <c>?</c>.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="typeName"/> is <see langword="null"/>.</exception>
    public static PropertyText<T?> NullableParsable<T>(string typeName) where T : IParsable<T> => new NullableParsableText<T>(new ParsableText<T>(typeName));

    /// <summary>Creates the text of a number that can be <see langword="null"/>, when the type can be a class or a value type.</summary>
    /// <typeparam name="T">The type without <c>?</c>.</typeparam>
    /// <param name="typeName">The name of the type as in C#, without <c>?</c>.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="typeName"/> is <see langword="null"/>.</exception>
    public static PropertyText<T?> NullableNumber<T>(string typeName) where T : INumberBase<T> => new NullableParsableText<T>(new NumberText<T>(typeName));

    /// <summary>Creates the text of any other type. It can be shown and not read.</summary>
    /// <typeparam name="T">The type.</typeparam>
    /// <param name="typeName">The name of the type as in C#.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="typeName"/> is <see langword="null"/>.</exception>
    public static PropertyText<T> DisplayOnly<T>(string typeName) => new DisplayOnlyText<T>(typeName);

    /// <summary>Creates the text of a value type that can be <see langword="null"/>.</summary>
    /// <typeparam name="T">The type without <c>?</c>.</typeparam>
    /// <param name="text">The text of the type without <c>?</c>.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static PropertyText<T?> NullableValue<T>(PropertyText<T> text) where T : struct
    {
        ArgumentNullException.ThrowIfNull(text);
        return new NullableValueText<T>(text);
    }

    /// <summary>Creates the text of a class that can be <see langword="null"/>.</summary>
    /// <typeparam name="T">The type without <c>?</c>.</typeparam>
    /// <param name="text">The text of the type without <c>?</c>.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static PropertyText<T?> NullableReference<T>(PropertyText<T> text) where T : class
    {
        ArgumentNullException.ThrowIfNull(text);
        return new NullableReferenceText<T>(text);
    }

    private static string? FormatInvariant<T>(T value, string? format = null) => value switch
    {
        null => null,
        IFormattable formattable => formattable.ToString(format, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    private sealed class NumberText<T>(string typeName) : PropertyText<T>(typeName) where T : INumberBase<T>
    {
        public override string? Format(T value) => FormatInvariant(value);

        public override bool TryParse(string? text, [MaybeNullWhen(false)] out T value)
            => T.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private sealed class EnumText<T>(string typeName) : PropertyText<T>(typeName) where T : struct, Enum
    {
        private static readonly bool s_hasFlags = typeof(T).IsDefined(typeof(FlagsAttribute), inherit: false);

        internal override string[]? Names => s_hasFlags ? null : System.Enum.GetNames<T>();

        public override string? Format(T value) => value.ToString();

        // A number is the text of a wrong value. Only 0 is there without a name, as the default of each enum. Several names are one value only in an enum of
        // flags. Two names can differ only in the case.
        public override bool TryParse(string? text, out T value)
        {
            if (text == "0" && !System.Enum.IsDefined(default(T)))
            {
                value = default;
                return true;
            }

            if (text is not null && text.AsSpan().Trim() is [not ('-' or '+' or (>= '0' and <= '9')), ..] && (s_hasFlags || !text.Contains(','))
                && (System.Enum.TryParse(text, ignoreCase: false, out value) || System.Enum.TryParse(text, ignoreCase: true, out value)))
            {
                return true;
            }

            value = default;
            return false;
        }
    }

    private sealed class ParsableText<T>(string typeName) : PropertyText<T>(typeName) where T : IParsable<T>
    {
        internal override string[]? Names => typeof(T) == typeof(bool) ? [bool.TrueString, bool.FalseString] : null;

        // Without a format the types for dates and times leave out parts of a second.
        private static string? RoundTripFormat
            => typeof(T) == typeof(DateTime) || typeof(T) == typeof(DateTimeOffset) || typeof(T) == typeof(DateOnly) || typeof(T) == typeof(TimeOnly) ? "O" : null;

        public override string? Format(T value) => FormatInvariant(value, RoundTripFormat);

        public override bool TryParse(string? text, [MaybeNullWhen(false)] out T value)
        {
            // The interface has no way to say that a time in UTC stays one.
            if (typeof(T) == typeof(DateTime))
            {
                var isTime = DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time);
                value = (T)(object)time;
                return isTime;
            }

            return T.TryParse(text, CultureInfo.InvariantCulture, out value);
        }
    }

    private sealed class NullableParsableText<T>(PropertyText<T> text) : PropertyText<T?>(default(T) is null ? text.TypeName + "?" : text.TypeName) where T : IParsable<T>
    {
        public override string? Format(T? value) => value is null ? null : text.Format(value);

        public override bool TryParse(string? input, out T? value)
        {
            value = default;
            return input is null ? value is null : text.TryParse(input, out value);
        }
    }

    private sealed class DisplayOnlyText<T>(string typeName) : PropertyText<T>(typeName)
    {
        public override bool CanParse => false;

        public override string? Format(T value) => FormatInvariant(value);

        public override bool TryParse(string? text, [MaybeNullWhen(false)] out T value)
        {
            value = default;
            return false;
        }
    }

    private sealed class NullableValueText<T>(PropertyText<T> text) : PropertyText<T?>(text.TypeName + "?") where T : struct
    {
        internal override string[]? Names => text.Names;

        public override bool CanParse => text.CanParse;

        public override string? Format(T? value) => value is { } some ? text.Format(some) : null;

        public override bool TryParse(string? input, out T? value)
        {
            value = null;
            if (input is null)
            {
                return CanParse;
            }

            if (!text.TryParse(input, out var some))
            {
                return false;
            }

            value = some;
            return true;
        }
    }

    private sealed class NullableReferenceText<T>(PropertyText<T> text) : PropertyText<T?>(text.TypeName + "?") where T : class
    {
        public override bool CanParse => text.CanParse;

        public override string? Format(T? value) => value is null ? null : text.Format(value);

        public override bool TryParse(string? input, out T? value)
        {
            value = null;
            return input is null ? CanParse : text.TryParse(input, out value);
        }
    }
}
