// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Settings.Model;

/// <summary>Values of settings as JSON. Two texts are equal when the values are, because each value has only one text here.</summary>
public static class SettingJson
{
    /// <summary>No value.</summary>
    public const string Null = "null";

    /// <summary>Stands for a password that is there.</summary>
    public const string Secret = """{"$secret":true}""";

    /// <summary>Writes a value of JSON in the usual way.</summary>
    /// <param name="json">The value.</param>
    /// <returns>Its text.</returns>
    public static string Normalize(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Normalize(document.RootElement);
    }

    /// <summary>Writes a value of JSON in the usual way.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Its text.</returns>
    public static string Normalize(JsonElement value)
    {
        // 1.0 and 1 are the same number. One that is too large for each type stays as it is written.
        if (value.ValueKind == JsonValueKind.Number)
        {
            return value.TryGetDecimal(out var number) ? Write(number) : value.TryGetDouble(out var large) && double.IsFinite(large) ? Write(large) : value.GetRawText();
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            return $"[{string.Join(',', value.EnumerateArray().Select(static item => Normalize(item)))}]";
        }

        return value.ValueKind == JsonValueKind.Object ? $"{{{string.Join(',', value.EnumerateObject().Select(static member => $"{Write(member.Name)}:{Normalize(member.Value)}"))}}}"
            : value.ValueKind == JsonValueKind.String ? Write(value.GetString()!)
            : value.GetRawText();
    }

    /// <summary>Writes a text.</summary>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <returns>Its JSON.</returns>
    public static string Write(string? text) => text is null ? Null : JsonValue.Create(text).ToJsonString();

    /// <summary>Writes on or off.</summary>
    /// <param name="value">The value, or <see langword="null"/>.</param>
    /// <returns>Its JSON.</returns>
    public static string Write(bool? value) => value switch { null => Null, true => "true", false => "false" };

    /// <summary>Writes a number.</summary>
    /// <param name="value">The value, or <see langword="null"/>.</param>
    /// <returns>Its JSON.</returns>
    public static string Write(decimal? value) => value?.ToString("0.############################", CultureInfo.InvariantCulture) ?? Null;

    /// <summary>Writes a number.</summary>
    /// <param name="value">The value, or <see langword="null"/>.</param>
    /// <returns>Its JSON.</returns>
    public static string Write(double? value) => value is not { } number ? Null : Math.Abs(number) < 1e15 ? Write((decimal)number) : number.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Reads a text. Something else than a text is <see langword="null"/>.</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The text.</returns>
    public static string? ReadText(string? json) => json is not null && Parse(json) is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    /// <summary>Reads on or off. Something else is <see langword="null"/>.</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The value.</returns>
    public static bool? ReadBoolean(string? json) => json switch { "true" => true, "false" => false, _ => null };

    /// <summary>Reads a number. Something else is <see langword="null"/>.</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The value.</returns>
    public static decimal? ReadNumber(string? json) => json is not null && decimal.TryParse(json, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    /// <summary>Reads the values of a list, each as JSON.</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The values.</returns>
    public static IReadOnlyList<string> ReadList(string? json)
    {
        if (json is null)
        {
            return [];
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Array ? [.. document.RootElement.EnumerateArray().Select(static item => Normalize(item))] : [];
    }

    private static JsonNode? Parse(string json) => JsonNode.Parse(json);
}
