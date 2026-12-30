// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Files.Model;

/// <summary>What the app knows again when it starts the next time: the open tabs, the pinned folders, and how each folder looks. It is a text in JSON.</summary>
public sealed record FilesMemory
{
    /// <summary>Gets what is the same for all folders.</summary>
    public FilesOptions Options { get; init; } = new();

    /// <summary>Gets the paths of the pinned folders, in their order.</summary>
    public IReadOnlyList<string> Pins { get; init; } = [];

    /// <summary>Gets the folders that somebody has given a color or a look.</summary>
    public IReadOnlyList<KnownFolder> Folders { get; init; } = [];

    /// <summary>Gets the open tabs, in their order.</summary>
    public IReadOnlyList<KnownTab> Tabs { get; init; } = [];

    /// <summary>Gets which tab is in front.</summary>
    public int SelectedTab { get; init; }

    /// <summary>Reads what the app has written.</summary>
    /// <param name="text">The text, or <see langword="null"/> at the first start.</param>
    /// <returns>What was in it. Of a text that cannot be read it is nothing, because no app may fail to start because of its settings.</returns>
    public static FilesMemory Read(string? text)
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) || JsonSerializer.Deserialize(text, FilesMemoryContext.Default.FilesMemory) is not { } memory ? new FilesMemory() : memory with
            {
                Options = memory.Options is { } options ? options with { TileWidth = double.IsFinite(options.TileWidth) ? Math.Clamp(options.TileWidth, FilesOptions.SmallestTile, FilesOptions.LargestTile) : new FilesOptions().TileWidth } : new FilesOptions(),
                Pins = [.. (memory.Pins ?? []).Where(Path.IsPathRooted)],
                Folders = [.. (memory.Folders ?? []).Where(static folder => folder is not null && Path.IsPathRooted(folder.Path))],
                Tabs = [.. (memory.Tabs ?? []).Where(static tab => tab is not null && Path.IsPathRooted(tab.Path))],
            };
        }
        catch (JsonException)
        {
            return new FilesMemory();
        }
    }

    /// <summary>Writes it for <see cref="Read"/>.</summary>
    public string Write() => JsonSerializer.Serialize(this, FilesMemoryContext.Default.FilesMemory);
}

/// <summary>A folder that looks as somebody wants it.</summary>
/// <param name="Path">Its path.</param>
/// <param name="Color">Its color, or <see langword="null"/> for the usual one.</param>
/// <param name="Look">How its files are shown, or <see langword="null"/> when the app chooses.</param>
public sealed record KnownFolder(string Path, FolderColor? Color, FolderLook? Look);

/// <summary>An open tab.</summary>
/// <param name="Path">The path of its folder.</param>
/// <param name="Second">The path of the folder beside it, or <see langword="null"/>.</param>
public sealed record KnownTab(string Path, string? Second);

/// <summary>Where the app keeps its memory.</summary>
public interface IFilesStore
{
    /// <summary>Reads what was written the last time, or <see langword="null"/>.</summary>
    string? Read();

    /// <summary>Writes it. It can run on any thread.</summary>
    /// <param name="text">The text.</param>
    void Write(string text);
}

/// <summary>Reads and writes the JSON without reflection.</summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FilesMemory))]
internal sealed partial class FilesMemoryContext : JsonSerializerContext;
