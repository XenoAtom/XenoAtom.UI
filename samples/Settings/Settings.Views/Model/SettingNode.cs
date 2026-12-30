// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Settings.Model;

/// <summary>What the values of a setting look like. It decides which control edits it.</summary>
public enum SettingShape
{
    /// <summary>On or off.</summary>
    Boolean,

    /// <summary>A whole number.</summary>
    Integer,

    /// <summary>A number with decimals.</summary>
    Number,

    /// <summary>A text.</summary>
    Text,

    /// <summary>One of a few names.</summary>
    Choice,

    /// <summary>Several values in their order.</summary>
    List,

    /// <summary>A password. Nobody can read it.</summary>
    Secret,

    /// <summary>Entries with a key, such as network cards.</summary>
    Dictionary,

    /// <summary>Something that this version does not know. It can be seen, and not changed.</summary>
    Unknown,
}

/// <summary>One of the names of a <see cref="SettingShape.Choice"/>.</summary>
/// <param name="Name">The name, as the source knows it.</param>
/// <param name="Description">What it means, or <see langword="null"/>.</param>
public sealed record SettingChoice(string Name, string? Description);

/// <summary>What the schema says about one setting, or about the values of a list.</summary>
public sealed record SettingNode
{
    /// <summary>The <see cref="Editor"/> that shows a number between its limits as a slider.</summary>
    public const string SliderEditor = "slider";

    /// <summary>The <see cref="Editor"/> that shows a choice as a list that opens.</summary>
    public const string SelectEditor = "select";

    /// <summary>Gets the name, such as <c>nameServers</c>.</summary>
    public string Name { get; init; } = "";

    /// <summary>Gets the path in the group. A <c>*</c> stands for the key of an entry, as in <c>cards/*/address</c>.</summary>
    public string Pattern { get; init; } = "";

    /// <summary>Gets what the values look like.</summary>
    public SettingShape Shape { get; init; } = SettingShape.Unknown;

    /// <summary>Gets a title for people, or <see langword="null"/> when the schema has only the name.</summary>
    public string? Title { get; init; }

    /// <summary>Gets what the setting is for.</summary>
    public string? Description { get; init; }

    /// <summary>Gets whether it can have no value.</summary>
    public bool CanBeNull { get; init; }

    /// <summary>Gets the default in JSON, or <see langword="null"/> when somebody has to give a value.</summary>
    public string? Default { get; init; }

    /// <summary>Gets the type of a number, such as <c>int32</c>, or what a text is, such as <c>IPAddress</c>.</summary>
    public string? Format { get; init; }

    /// <summary>Gets what the key of an entry is, such as <c>HardwareAddress</c>.</summary>
    public string? KeyFormat { get; init; }

    /// <summary>Gets the smallest number.</summary>
    public decimal? Minimum { get; init; }

    /// <summary>Gets the largest number.</summary>
    public decimal? Maximum { get; init; }

    /// <summary>Gets by how much a key changes the number.</summary>
    public decimal Step { get; init; } = 1;

    /// <summary>Gets the unit of a number, such as <c>%</c>.</summary>
    public string? Unit { get; init; }

    /// <summary>Gets which control the schema asks for: <see cref="SliderEditor"/> or <see cref="SelectEditor"/>. Another one counts as none.</summary>
    public string? Editor { get; init; }

    /// <summary>Gets the least number of characters.</summary>
    public int? MinLength { get; init; }

    /// <summary>Gets the greatest number of characters.</summary>
    public int? MaxLength { get; init; }

    /// <summary>Gets how many values or entries there can be.</summary>
    public int? MaxCount { get; init; }

    /// <summary>Gets the names of a choice.</summary>
    public IReadOnlyList<SettingChoice> Choices { get; init; } = [];

    /// <summary>Gets what each value of a list is.</summary>
    public SettingNode? Element { get; init; }

    /// <summary>Gets the settings of the group itself, or of each entry of a dictionary.</summary>
    public IReadOnlyList<SettingNode> Members { get; init; } = [];

    /// <summary>Gets the names of the settings beside it that a password is for, such as the account.</summary>
    public IReadOnlyList<string> BelongsTo { get; init; } = [];

    /// <summary>Gets the newer setting that has taken its place, or <see langword="null"/>. An old one is not shown.</summary>
    public string? ReplacedBy { get; init; }
}
