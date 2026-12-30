// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Settings.Words;

namespace Settings.Model;

/// <summary>Checks a value by what its schema says.</summary>
public static class SettingRules
{
    /// <summary>Checks a value.</summary>
    /// <param name="node">The setting.</param>
    /// <param name="json">The value as somebody has written it.</param>
    /// <param name="words">The words of an error.</param>
    /// <param name="value">The value in its usual spelling, or <see langword="null"/> when it is wrong.</param>
    /// <returns>What is wrong and what works, or <see langword="null"/>.</returns>
    public static string? Check(SettingNode node, string json, SettingsWords words, out string? value)
    {
        value = null;
        if (json == SettingJson.Null)
        {
            value = node.CanBeNull ? json : null;
            return node.CanBeNull ? null : words.ValueIsMissing;
        }

        switch (node.Shape)
        {
            case SettingShape.Text:
                var text = SettingJson.ReadText(json) ?? "";
                var format = TextFormats.Parse(node.Format);
                if (text.Length == 0 && (format != TextFormat.Any || node.MinLength > 0))
                {
                    return words.ValueIsMissing;
                }

                if (TextFormats.Normalize(format, text) is not { } normalized)
                {
                    return words.GetFormatError(format);
                }

                if (GetLengthError(node, normalized.Length, words) is { } error)
                {
                    return error;
                }

                value = SettingJson.Write(normalized);
                return null;
            case SettingShape.Integer or SettingShape.Number:
                // What somebody writes in a field is a text in the culture of the user. A number of JSON is one from a source.
                var written = SettingJson.ReadText(json);
                if (written is not null && string.IsNullOrWhiteSpace(written))
                {
                    return words.ValueIsMissing;
                }

                if ((written is not null ? ParseNumber(written, node) : SettingJson.ReadNumber(json)) is not { } number || (node.Shape == SettingShape.Integer && number != decimal.Truncate(number)))
                {
                    return words.InvalidNumber;
                }

                if (number < node.Minimum || number > node.Maximum)
                {
                    return words.GetNumberRange(node.Minimum is { } minimum ? $"{minimum}" : null, node.Maximum is { } maximum ? $"{maximum}" : null);
                }

                value = SettingJson.Write(number);
                return null;
            case SettingShape.Choice when !node.Choices.Any(choice => SettingJson.Write(choice.Name) == json):
                return words.InvalidValue;
            default:
                value = json;
                return null;
        }
    }

    private static decimal? ParseNumber(string text, SettingNode node)
    {
        var number = node.Unit is { } unit && text.EndsWith(unit, StringComparison.CurrentCultureIgnoreCase) ? text.AsSpan()[..^unit.Length] : text;
        return decimal.TryParse(number, NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value) ? value : null;
    }

    /// <summary>Checks the length of a text, also of one that nobody can see.</summary>
    /// <param name="node">The setting.</param>
    /// <param name="length">The number of characters.</param>
    /// <param name="words">The words of an error.</param>
    /// <returns>What is wrong, or <see langword="null"/>.</returns>
    public static string? GetLengthError(SettingNode node, int length, SettingsWords words)
        => length < node.MinLength ? words.GetTooShort(node.MinLength.Value) : length > node.MaxLength ? words.GetTooLong(node.MaxLength.Value) : null;
}
