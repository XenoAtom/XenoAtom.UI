// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Settings.Model;

/// <summary>What a wrong value of a group can break. It decides whether a change counts at once.</summary>
public enum SettingRisk
{
    /// <summary>Nothing. A change counts at once, and can be undone.</summary>
    None,

    /// <summary>The connection to the machine.</summary>
    LosesConnection,

    /// <summary>The picture.</summary>
    LosesScreen,

    /// <summary>The safety of the machine. Only a person can allow a change, after a question.</summary>
    WeakensSecurity,

    /// <summary>Something that this version does not know. It is handled with care.</summary>
    Unknown,
}

/// <summary>What a group of settings has: a JSON Schema as the services of Melody describe theirs, with a few words more for the view.</summary>
/// <remarks>
/// The view does not need to understand everything. A type that it does not know becomes <see cref="SettingShape.Unknown"/>, and a limit that it does not know is
/// checked by the source. The words of its own are <c>title</c>, <c>x-unit</c>, <c>x-step</c> and <c>x-editor</c>.
/// </remarks>
public sealed class SettingsSchema
{
    private SettingsSchema(string name, string? title, SettingRisk risk, SettingNode root) => (Name, Title, Risk, Root) = (name, title, risk, root);

    /// <summary>Gets the name of the group, such as <c>melody.network</c>.</summary>
    public string Name { get; }

    /// <summary>Gets a title for people, or <see langword="null"/>.</summary>
    public string? Title { get; }

    /// <summary>Gets what the group is for.</summary>
    public string? Description => Root.Description;

    /// <summary>Gets what a wrong value can break.</summary>
    public SettingRisk Risk { get; }

    /// <summary>Gets the settings.</summary>
    public SettingNode Root { get; }

    /// <summary>Reads a schema.</summary>
    /// <param name="json">The JSON Schema.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="FormatException">It is no JSON, or does not describe a group.</exception>
    public static SettingsSchema Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var document = JsonDocument.Parse(json);
            var schema = document.RootElement;
            if (schema.ValueKind != JsonValueKind.Object || GetText(schema, "title") is not { Length: > 0 } name || !schema.TryGetProperty("properties", out _))
            {
                throw new FormatException("This does not describe a group of settings: it needs a title and properties.");
            }

            var risk = GetText(schema, "x-risk") switch
            {
                null or nameof(SettingRisk.None) => SettingRisk.None,
                nameof(SettingRisk.LosesConnection) => SettingRisk.LosesConnection,
                nameof(SettingRisk.LosesScreen) => SettingRisk.LosesScreen,
                nameof(SettingRisk.WeakensSecurity) => SettingRisk.WeakensSecurity,
                _ => SettingRisk.Unknown,
            };
            return new SettingsSchema(name, GetText(schema, "x-title"), risk, new SettingNode { Description = GetText(schema, "description"), Members = ReadMembers(schema, "") });
        }
        catch (JsonException exception)
        {
            throw new FormatException($"The schema is no JSON: {exception.Message}", exception);
        }
    }

    private static List<SettingNode> ReadMembers(JsonElement schema, string pattern)
    {
        var members = new List<SettingNode>();
        if (schema.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in properties.EnumerateObject())
            {
                members.Add(Read(property.Value, property.Name, SettingPath.Append(pattern, property.Name)));
            }
        }

        return members;
    }

    private static SettingNode Read(JsonElement schema, string name, string pattern)
    {
        var node = new SettingNode { Name = name, Pattern = pattern };
        if (schema.ValueKind != JsonValueKind.Object)
        {
            return node;
        }

        var (type, canBeNull) = GetType(schema);
        node = node with
        {
            Title = GetText(schema, "title"),
            Description = GetText(schema, "description"),
            CanBeNull = canBeNull,
            Default = schema.TryGetProperty("default", out var value) ? SettingJson.Normalize(value) : null,
            ReplacedBy = GetText(schema, "x-replaced-by"),
            Editor = GetText(schema, "x-editor"),
        };
        switch (type)
        {
            case "boolean":
                return node with { Shape = SettingShape.Boolean };
            case "integer" or "number":
                return node with
                {
                    Shape = type == "integer" ? SettingShape.Integer : SettingShape.Number,
                    Format = GetText(schema, "format"),
                    Minimum = GetNumber(schema, "minimum"),
                    Maximum = GetNumber(schema, "maximum"),
                    Step = GetNumber(schema, "x-step") ?? 1,
                    Unit = GetText(schema, "x-unit"),
                };
            case "string" when schema.TryGetProperty("x-secret", out _):
                return node with { Shape = SettingShape.Secret, MinLength = GetCount(schema, "minLength"), MaxLength = GetCount(schema, "maxLength"), BelongsTo = GetTexts(schema, "x-belongs-to") };
            case "string" when schema.TryGetProperty("enum", out _):
                return node with { Shape = SettingShape.Choice, Choices = ReadChoices(schema) };
            case "string":
                return node with { Shape = SettingShape.Text, Format = GetText(schema, "x-format"), MinLength = GetCount(schema, "minLength"), MaxLength = GetCount(schema, "maxLength") };
            case "array" when schema.TryGetProperty("items", out var items) && Read(items, name, pattern) is { Shape: SettingShape.Text or SettingShape.Integer or SettingShape.Number or SettingShape.Choice } element:
                return node with { Shape = SettingShape.List, Element = element, MaxCount = GetCount(schema, "maxItems") };
            case "object" when schema.TryGetProperty("additionalProperties", out var entry) && entry.ValueKind == JsonValueKind.Object:
                var members = ReadMembers(entry, SettingPath.Append(pattern, "*"));
                return members.Exists(static member => member.Shape is SettingShape.Dictionary or SettingShape.Unknown) || members.Count == 0
                    ? node
                    : node with { Shape = SettingShape.Dictionary, Members = members, KeyFormat = GetText(schema, "x-key-format"), MaxCount = GetCount(schema, "maxProperties") };
            default:
                return node;
        }
    }

    private static List<SettingChoice> ReadChoices(JsonElement schema)
    {
        var choices = new List<SettingChoice>();
        var hasTexts = schema.TryGetProperty("x-enum-descriptions", out var descriptions) && descriptions.ValueKind == JsonValueKind.Object;
        foreach (var name in GetTexts(schema, "enum"))
        {
            choices.Add(new SettingChoice(name, hasTexts ? GetText(descriptions, name) : null));
        }

        return choices;
    }

    /// <summary>Gets the type, which is a text, or a list of a text and "null".</summary>
    private static (string? Type, bool CanBeNull) GetType(JsonElement schema)
    {
        if (!schema.TryGetProperty("type", out var type))
        {
            return default;
        }

        if (type.ValueKind != JsonValueKind.Array)
        {
            return (type.ValueKind == JsonValueKind.String ? type.GetString() : null, false);
        }

        var names = GetTexts(schema, "type");
        return names is [var only, "null"] ? (only, true) : default;
    }

    private static string? GetText(JsonElement schema, string name) => schema.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? GetCount(JsonElement schema, string name) => schema.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) ? count : null;

    private static decimal? GetNumber(JsonElement schema, string name)
        => schema.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && decimal.TryParse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static List<string> GetTexts(JsonElement schema, string name)
    {
        var texts = new List<string>();
        if (schema.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    texts.Add(item.GetString()!);
                }
            }
        }

        return texts;
    }
}
