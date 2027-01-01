// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace XenoAtom.UI.Mcp.Server;

/// <summary>The arguments of a call. An agent makes mistakes, so each error says what is right.</summary>
public sealed class UIToolArguments
{
    private readonly KeyValuePair<string, JsonElement>[] _values;
    private readonly JsonElement _schema;

    /// <summary>Creates the arguments of a call.</summary>
    /// <param name="schema">The input schema of the tool.</param>
    /// <param name="values">The arguments, or <see langword="null"/> for none.</param>
    /// <exception cref="UIToolException">The tool has no such argument.</exception>
    public UIToolArguments(JsonElement schema, IEnumerable<KeyValuePair<string, JsonElement>>? values)
    {
        _values = values is null ? [] : [.. values];
        _schema = schema;
        var properties = schema.GetProperty("properties");
        foreach (var (name, _) in _values)
        {
            if (!properties.TryGetProperty(name, out _))
            {
                throw new UIToolException($"There is no argument \"{name}\". The arguments are {string.Join(", ", properties.EnumerateObject().Select(static property => property.Name))}.");
            }
        }
    }

    /// <summary>Gets a text. A number is one too, because a node can be both.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The text, or <see langword="null"/> when it is missing.</returns>
    /// <exception cref="UIToolException">It is something else.</exception>
    public string? GetText(string name) => Get(name) is not { } value ? null : value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
        _ => throw new UIToolException($"\"{name}\" must be a text."),
    };

    /// <summary>Gets a text that must be there.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The text.</returns>
    /// <exception cref="UIToolException">It is missing or something else.</exception>
    public string GetRequiredText(string name) => GetText(name) ?? throw new UIToolException($"\"{name}\" is missing.");

    /// <summary>Gets a number.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The number, or <see langword="null"/> when it is missing.</returns>
    /// <exception cref="UIToolException">It is something else.</exception>
    public double? GetNumber(string name)
    {
        if (GetText(name) is not { } text)
        {
            return null;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? number
            : throw new UIToolException($"\"{name}\" must be a number.");
    }

    /// <summary>Gets a whole number in a range.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <param name="missing">The result when it is missing.</param>
    /// <param name="maximum">The largest one. The smallest one is 1.</param>
    /// <returns>The number.</returns>
    /// <exception cref="UIToolException">It is something else, or outside of the range.</exception>
    public int GetCount(string name, int missing, int maximum)
    {
        if (GetNumber(name) is not { } number)
        {
            return missing;
        }

        return number >= 1 && number <= maximum && number == Math.Floor(number)
            ? (int)number
            : throw new UIToolException(string.Create(CultureInfo.InvariantCulture, $"\"{name}\" must be a whole number from 1 to {maximum}."));
    }

    /// <summary>Gets an index, which begins at 0.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The index, or 0 when it is missing.</returns>
    /// <exception cref="UIToolException">It is something else, or negative.</exception>
    public int GetIndex(string name)
    {
        var number = GetNumber(name) ?? 0;
        return number is >= 0 and <= int.MaxValue && number == Math.Floor(number) ? (int)number : throw new UIToolException($"\"{name}\" must be a whole number from 0 on.");
    }

    /// <summary>Gets whether something is wanted.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The value, or <see langword="false"/> when it is missing.</returns>
    /// <exception cref="UIToolException">It is something else.</exception>
    public bool GetFlag(string name) => GetText(name) switch
    {
        null or "false" => false,
        "true" => true,
        _ => throw new UIToolException($"\"{name}\" must be true or false."),
    };

    /// <summary>Gets a list of texts.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The texts. It is empty when the argument is missing.</returns>
    /// <exception cref="UIToolException">It is something else.</exception>
    public IReadOnlyList<string> GetTexts(string name)
    {
        if (Get(name) is not { } value)
        {
            return [];
        }

        return value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(static item => item.ValueKind == JsonValueKind.String)
            ? value.EnumerateArray().Select(static item => item.GetString()!).ToArray()
            : throw new UIToolException($"\"{name}\" must be a list of texts.");
    }

    /// <summary>Gets a list of objects. The schema of the tool says what an object can have.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The objects. It is empty when the argument is missing.</returns>
    /// <exception cref="UIToolException">It is something else, or an object has something that the schema does not have.</exception>
    public IReadOnlyList<UIToolArguments> GetObjects(string name)
    {
        if (Get(name) is not { } value)
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array || !value.EnumerateArray().All(static item => item.ValueKind == JsonValueKind.Object))
        {
            throw new UIToolException($"\"{name}\" must be a list of objects.");
        }

        var schema = _schema.GetProperty("properties").GetProperty(name).GetProperty("items");
        return [.. value.EnumerateArray().Select(item => new UIToolArguments(schema, item.EnumerateObject().Select(static property => KeyValuePair.Create(property.Name, property.Value))))];
    }

    /// <summary>Gets whether an argument is there, also an empty one.</summary>
    /// <param name="name">The name of the argument.</param>
    /// <returns>Whether it is there.</returns>
    public bool Has(string name) => Get(name) is not null;

    private JsonElement? Get(string name)
    {
        foreach (var (other, value) in _values)
        {
            if (other == name && value.ValueKind != JsonValueKind.Null)
            {
                return value;
            }
        }

        return null;
    }
}
