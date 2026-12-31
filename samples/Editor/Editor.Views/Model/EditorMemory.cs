// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using Files.Model;

namespace Editor.Model;

/// <summary>What the app knows again when it starts the next time. It is a text in JSON.</summary>
public sealed record EditorMemory
{
    /// <summary>Gets what the user has chosen.</summary>
    public EditorOptions Options { get; init; } = new();

    /// <summary>Gets the folder that was open, or <see langword="null"/>.</summary>
    public string? Folder { get; init; }

    /// <summary>Gets the folders that were open before, the newest first.</summary>
    public IReadOnlyList<KnownFolder> Folders { get; init; } = [];

    /// <summary>Gets the open tabs, side by side and in their order.</summary>
    public IReadOnlyList<KnownTab> Tabs { get; init; } = [];

    /// <summary>Gets in which side the keys work.</summary>
    public int ActiveSide { get; init; }

    /// <summary>Gets whether the tree is there.</summary>
    public bool ShowsTree { get; init; } = true;

    /// <summary>Gets how much of the window the tree has, from 0 to 1.</summary>
    public double TreeShare { get; init; } = .18;

    /// <summary>Gets how much of the room beside the tree the code has while the panel with what was found is there, from 0 to 1.</summary>
    public double CodeShare { get; init; } = .67;

    /// <summary>Gets how much of the room for two sides the first one has, from 0 to 1.</summary>
    public double SideShare { get; init; } = .5;

    /// <summary>Reads what the app has written.</summary>
    /// <param name="text">The text, or <see langword="null"/> at the first start.</param>
    /// <returns>What was in it. Of a text that cannot be read it is nothing, because no app may fail to start because of its settings.</returns>
    public static EditorMemory Read(string? text)
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) || JsonSerializer.Deserialize(text, EditorMemoryContext.Default.EditorMemory) is not { } memory ? new EditorMemory() : memory with
            {
                Options = memory.Options ?? new EditorOptions(),
                Folder = memory.Folder is { } folder && Path.IsPathRooted(folder) ? folder : null,
                Folders = [.. (memory.Folders ?? []).Where(static folder => folder is not null && Path.IsPathRooted(folder.Path))],
                Tabs = [.. (memory.Tabs ?? []).Where(static tab => tab is not null && (tab.Kept is not null || Path.IsPathRooted(tab.Path)))],
                ActiveSide = memory.ActiveSide == 1 ? 1 : 0,
                TreeShare = GetShare(memory.TreeShare, .18),
                CodeShare = GetShare(memory.CodeShare, .67),
                SideShare = GetShare(memory.SideShare, .5),
            };
        }
        catch (JsonException)
        {
            return new EditorMemory();
        }
    }

    /// <summary>Writes it for <see cref="Read"/>.</summary>
    public string Write() => JsonSerializer.Serialize(this, EditorMemoryContext.Default.EditorMemory);

    private static double GetShare(double share, double usual) => share is >= .05 and <= .95 ? share : usual;
}

/// <summary>A folder that was open before, see <see cref="RecentFolder"/>.</summary>
public sealed record KnownFolder(string Path, DateTimeOffset Opened, string? Branch, int FileCount, IReadOnlyList<KnownShare>? Shares, IReadOnlyList<string>? Files)
{
    /// <summary>Makes what is written.</summary>
    public static KnownFolder Create(RecentFolder folder) => new(folder.Path, folder.Opened, folder.Branch, folder.FileCount, [.. folder.Shares.Select(static share => new KnownShare(share.Kind.Name, Math.Round(share.Share, 4)))], folder.Files);

    /// <summary>Makes what the app shows.</summary>
    public RecentFolder ToRecent() => new(Path)
    {
        Opened = Opened,
        Branch = Branch,
        FileCount = Math.Max(0, FileCount),
        Shares = [.. (Shares ?? []).Where(static share => share is { Share: > 0 and <= 1 }).Select(static share => (FileKind.Find(share.Kind), share.Share))],
        Files = [.. (Files ?? []).Where(static file => !string.IsNullOrEmpty(file)).Distinct(StringComparer.Ordinal)],
    };
}

/// <summary>How much of a folder is of a kind.</summary>
/// <param name="Kind">The name of the kind.</param>
/// <param name="Share">The share, from 0 to 1.</param>
public sealed record KnownShare(string Kind, double Share);

/// <summary>An open tab.</summary>
/// <param name="Path">The path of its file, or <see langword="null"/> for a new text.</param>
/// <param name="Kept">The id of its text among those that nobody has saved, or <see langword="null"/>.</param>
/// <param name="Side">At which side it is.</param>
/// <param name="Line">The line of the caret, from 1.</param>
/// <param name="Column">Its column, from 1.</param>
public sealed record KnownTab(string? Path, string? Kept, int Side, int Line, int Column)
{
    /// <summary>Gets whether it is the one in front of its side.</summary>
    public bool IsSelected { get; init; }

    /// <summary>Gets whether the next file takes it.</summary>
    public bool IsPassing { get; init; }
}

/// <summary>Reads and writes the JSON without reflection.</summary>
[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(EditorMemory))]
internal sealed partial class EditorMemoryContext : JsonSerializerContext;

/// <summary>The folder of the app: what it knows at the next start, and the texts that nobody has saved. Only the user can read it.</summary>
/// <param name="folder">Its path. It is made with the first write.</param>
public sealed class EditorStore(string folder) : IDisposable
{
    private readonly string _memory = Path.Join(folder, "editor.json");

    /// <summary>Gets the texts that nobody has saved.</summary>
    public UnsavedStore Unsaved { get; } = new(Path.Join(folder, "unsaved"));

    /// <summary>Reads what the app knows.</summary>
    /// <returns>It, or nothing at the first start or when nobody can read it.</returns>
    public EditorMemory Read()
    {
        try
        {
            OwnFiles.DeleteOld(_memory);
            return EditorMemory.Read(File.ReadAllText(_memory));
        }
        catch (Exception exception) when (DiskThread.IsFromDisk(exception))
        {
            return new EditorMemory();
        }
    }

    /// <summary>Writes what the app knows. A program that ends in the middle leaves the old file whole.</summary>
    /// <param name="text">What <see cref="EditorMemory.Write"/> has made.</param>
    /// <exception cref="IOException">The disk is full, or cannot be reached.</exception>
    /// <exception cref="UnauthorizedAccessException">Nobody lets the app write there.</exception>
    public void Write(string text) => OwnFiles.Replace(_memory, text, static (stream, text) => stream.Write(System.Text.Encoding.UTF8.GetBytes(text)));

    /// <inheritdoc/>
    public void Dispose() => Unsaved.Dispose();
}
