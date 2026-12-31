// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace XenoAtom.UI.Docking;

public sealed partial class DockLayout
{
    private const int Version = 1;

    // Each split in a split needs two levels.
    internal const int MaxDepth = 1000;

    private static readonly string[] s_sides = ["left", "top", "right", "bottom"];
    private static readonly string[] s_corners = ["topLeft", "topRight", "bottomLeft", "bottomRight"];

    /// <summary>Writes the layout as JSON, for a file with what the app remembers.</summary>
    /// <returns>The text.</returns>
    public string ToJson()
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, MaxDepth = MaxDepth }))
        {
            WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Writes the layout as a JSON object, for an app that keeps it in a file with other things.</summary>
    /// <param name="writer">Gets the object.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    public void WriteTo(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStartObject();
        writer.WriteNumber("version", Version);
        writer.WritePropertyName("documents");
        Write(writer, Documents);
        for (var i = 0; i < 4; i++)
        {
            if (_tools[i] is { } tools)
            {
                writer.WriteStartObject(s_sides[i]);
                writer.WriteNumber("length", tools.Length);
                writer.WritePropertyName("content");
                Write(writer, tools.Content);
                writer.WriteEndObject();
            }
        }

        if (Corners != DockCorners.None)
        {
            writer.WriteStartArray("corners");
            for (var i = 0; i < 4; i++)
            {
                if (((int)Corners & (1 << i)) != 0)
                {
                    writer.WriteStringValue(s_corners[i]);
                }
            }

            writer.WriteEndArray();
        }

        if (Windows.Length > 0)
        {
            writer.WriteStartArray("windows");
            foreach (var window in Windows)
            {
                writer.WriteStartObject();
                writer.WriteString("id", window.Id);
                writer.WriteNumber("width", window.Size.Width);
                writer.WriteNumber("height", window.Size.Height);
                if (window.Place is { } place)
                {
                    writer.WriteNumber("x", place.X);
                    writer.WriteNumber("y", place.Y);
                }

                writer.WritePropertyName("content");
                Write(writer, window.Content);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        if (Maximized is { } maximized)
        {
            writer.WritePropertyName("maximized");
            Write(writer, new DockItem(maximized));
        }

        if (Recent.Length > 0)
        {
            writer.WriteStartArray("recent");
            foreach (var key in Recent)
            {
                Write(writer, new DockItem(key));
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    /// <summary>Reads a layout that <see cref="ToJson"/> has written. What a newer version of the app has added to it is left out.</summary>
    /// <param name="json">The text.</param>
    /// <returns>The layout.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
    /// <exception cref="JsonException">The text is not a layout.</exception>
    public static DockLayout Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json), new JsonReaderOptions { MaxDepth = MaxDepth, CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        Advance(ref reader);
        var layout = ReadFrom(ref reader);
        return reader.Read() ? throw new JsonException("There is more behind the layout.") : layout;
    }

    /// <summary>Reads a layout that <see cref="ToJson"/> has written.</summary>
    /// <param name="json">The text.</param>
    /// <param name="layout">The layout, or <see langword="null"/> when the text is not one.</param>
    /// <returns>Whether the text is a layout.</returns>
    public static bool TryParse([NotNullWhen(true)] string? json, [NotNullWhen(true)] out DockLayout? layout)
    {
        layout = null;
        if (json is null)
        {
            return false;
        }

        try
        {
            layout = Parse(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Reads a layout out of a larger file.</summary>
    /// <param name="reader">The reader. It is at the start of the object, and afterwards at its end.</param>
    /// <returns>The layout.</returns>
    /// <exception cref="JsonException">There is no layout.</exception>
    public static DockLayout ReadFrom(ref Utf8JsonReader reader)
    {
        Expect(ref reader, JsonTokenType.StartObject);
        DockNode documents = new DockGroup();
        var tools = new DockTools?[4];
        var corners = DockCorners.None;
        var windows = ImmutableArray.CreateBuilder<DockWindow>();
        var recent = ImmutableArray.CreateBuilder<DockKey>();
        DockKey? maximized = null;
        while (NextProperty(ref reader, out var name))
        {
            if (Array.IndexOf(s_sides, name) is >= 0 and var side)
            {
                tools[side] = ReadTools(ref reader, (DockSide)side);
                continue;
            }

            switch (name)
            {
                case "version":
                    // A later version of this library writes a larger number only when an older one cannot read the layout.
                    if (ReadNumber(ref reader) > Version)
                    {
                        throw new JsonException("The layout was written by a newer version of XenoAtom.UI.");
                    }

                    break;

                case "documents":
                    documents = ReadNode(ref reader);
                    break;

                case "corners":
                    Expect(ref reader, JsonTokenType.StartArray);
                    while (NextElement(ref reader))
                    {
                        if (Array.IndexOf(s_corners, ReadString(ref reader)) is >= 0 and var corner)
                        {
                            corners |= (DockCorners)(1 << corner);
                        }
                    }

                    break;

                case "windows":
                    Expect(ref reader, JsonTokenType.StartArray);
                    while (NextElement(ref reader))
                    {
                        windows.Add(ReadWindow(ref reader));
                    }

                    break;

                case "maximized":
                    maximized = ReadItem(ref reader).Key;
                    break;

                case "recent":
                    Expect(ref reader, JsonTokenType.StartArray);
                    while (NextElement(ref reader))
                    {
                        recent.Add(ReadItem(ref reader).Key);
                    }

                    break;

                default:
                    SkipValue(ref reader);
                    break;
            }
        }

        return new(new Parts { Documents = documents, Tools = [.. tools], Windows = windows.DrainToImmutable(), Corners = corners, Recent = recent.DrainToImmutable(), Maximized = maximized });
    }

    private static void Write(Utf8JsonWriter writer, DockNode node)
    {
        writer.WriteStartObject();
        if (node is DockSplit split)
        {
            writer.WriteStartArray(split.IsVertical ? "column" : "row");
            foreach (var child in split.Children)
            {
                Write(writer, child);
            }

            writer.WriteEndArray();
            writer.WriteStartArray("shares");
            foreach (var share in split.Shares)
            {
                writer.WriteNumberValue(share);
            }

            writer.WriteEndArray();
        }
        else if (node is DockGroup group)
        {
            writer.WriteStartArray("tabs");
            foreach (var item in group.Items)
            {
                Write(writer, item);
            }

            writer.WriteEndArray();
            if (group.Selected is { } selected)
            {
                writer.WritePropertyName("selected");
                Write(writer, new DockItem(selected));
            }

            if (group.IsFolded)
            {
                writer.WriteBoolean("folded", true);
            }
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes a pane as its name when there is nothing else to say.</summary>
    private static void Write(Utf8JsonWriter writer, DockItem item)
    {
        if (item == new DockItem(new DockKey(item.Key.Name)))
        {
            writer.WriteStringValue(item.Key.Name);
            return;
        }

        writer.WriteStartObject();
        writer.WriteString("name", item.Key.Name);
        if (item.Key.View > 0)
        {
            writer.WriteNumber("view", item.Key.View);
        }

        WriteFlag(writer, "pinned", item.IsPinned);
        WriteFlag(writer, "preview", item.IsPreview);
        WriteFlag(writer, "closed", item.IsClosed);
        writer.WriteEndObject();

        static void WriteFlag(Utf8JsonWriter writer, string name, bool value)
        {
            if (value)
            {
                writer.WriteBoolean(name, true);
            }
        }
    }

    private static DockTools ReadTools(ref Utf8JsonReader reader, DockSide side)
    {
        Expect(ref reader, JsonTokenType.StartObject);
        DockNode content = new DockGroup();
        var length = DockRules.GetDefaultLength(side);
        while (NextProperty(ref reader, out var name))
        {
            switch (name)
            {
                case "length":
                    length = ReadNumber(ref reader);
                    break;

                case "content":
                    content = ReadNode(ref reader);
                    break;

                default:
                    SkipValue(ref reader);
                    break;
            }
        }

        return new DockTools(content, length);
    }

    private static DockWindow ReadWindow(ref Utf8JsonReader reader)
    {
        Expect(ref reader, JsonTokenType.StartObject);
        DockNode content = new DockGroup();
        var id = "";
        var (width, height) = (s_windowSize.Width, s_windowSize.Height);
        double? x = null;
        double? y = null;
        while (NextProperty(ref reader, out var name))
        {
            switch (name)
            {
                case "id":
                    id = ReadString(ref reader);
                    break;

                case "width":
                    width = ReadNumber(ref reader);
                    break;

                case "height":
                    height = ReadNumber(ref reader);
                    break;

                case "x":
                    x = ReadNumber(ref reader);
                    break;

                case "y":
                    y = ReadNumber(ref reader);
                    break;

                case "content":
                    content = ReadNode(ref reader);
                    break;

                default:
                    SkipValue(ref reader);
                    break;
            }
        }

        return new DockWindow(content, new SizeF64(width, height)) { Id = id, Place = x is { } left && y is { } top ? new PointF64(left, top) : null };
    }

    private static DockNode ReadNode(ref Utf8JsonReader reader)
    {
        Expect(ref reader, JsonTokenType.StartObject);
        var items = ImmutableArray.CreateBuilder<DockItem>();
        var children = ImmutableArray.CreateBuilder<DockNode>();
        var shares = ImmutableArray.CreateBuilder<double>();
        DockKey? selected = null;
        var isVertical = false;
        var isFolded = false;
        while (NextProperty(ref reader, out var name))
        {
            switch (name)
            {
                case "tabs":
                    Expect(ref reader, JsonTokenType.StartArray);
                    while (NextElement(ref reader))
                    {
                        items.Add(ReadItem(ref reader));
                    }

                    break;

                case "selected":
                    selected = ReadItem(ref reader).Key;
                    break;

                case "folded":
                    isFolded = ReadBoolean(ref reader);
                    break;

                case "row" or "column":
                    isVertical = name == "column";
                    Expect(ref reader, JsonTokenType.StartArray);
                    while (NextElement(ref reader))
                    {
                        children.Add(ReadNode(ref reader));
                    }

                    break;

                case "shares":
                    Expect(ref reader, JsonTokenType.StartArray);
                    while (NextElement(ref reader))
                    {
                        shares.Add(ReadNumber(ref reader));
                    }

                    break;

                default:
                    SkipValue(ref reader);
                    break;
            }
        }

        // Somebody can have changed the file by hand: then all parts get the same.
        return children.Count == 0
            ? new DockGroup(0, items.DrainToImmutable(), selected, isFolded)
            : new DockSplit(isVertical, children.ToImmutable(), shares.Count == children.Count ? shares.ToImmutable() : default);
    }

    private static DockItem ReadItem(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return MakeKey(ReadString(ref reader), 0);
        }

        Expect(ref reader, JsonTokenType.StartObject);
        var key = "";
        var view = 0d;
        var item = default(DockItem);
        while (NextProperty(ref reader, out var name))
        {
            switch (name)
            {
                case "name":
                    key = ReadString(ref reader);
                    break;

                case "view":
                    view = ReadNumber(ref reader);
                    break;

                case "pinned":
                    item = item with { IsPinned = ReadBoolean(ref reader) };
                    break;

                case "preview":
                    item = item with { IsPreview = ReadBoolean(ref reader) };
                    break;

                case "closed":
                    item = item with { IsClosed = ReadBoolean(ref reader) };
                    break;

                default:
                    SkipValue(ref reader);
                    break;
            }
        }

        return item with { Key = MakeKey(key, view) };

        static DockKey MakeKey(string name, double view) =>
            name.Length > 0 && view is >= 0 and <= int.MaxValue ? new DockKey(name, (int)view) : throw new JsonException("A pane in the layout has no name, or its view is not a number from 0.");
    }

    private static void Advance(ref Utf8JsonReader reader)
    {
        if (!reader.Read())
        {
            throw new JsonException("The layout ends too early.");
        }
    }

    private static bool NextProperty(ref Utf8JsonReader reader, out string name)
    {
        Advance(ref reader);
        if (reader.TokenType == JsonTokenType.EndObject)
        {
            name = "";
            return false;
        }

        name = GetText(ref reader);
        Advance(ref reader);
        return true;
    }

    private static bool NextElement(ref Utf8JsonReader reader)
    {
        Advance(ref reader);
        return reader.TokenType != JsonTokenType.EndArray;
    }

    /// <summary>Goes to the end of a value. The reader of a stream can have only a part of it, and then this throws.</summary>
    private static void SkipValue(ref Utf8JsonReader reader)
    {
        if (!reader.TrySkip())
        {
            throw new JsonException("The layout ends too early.");
        }
    }

    private static void Expect(ref Utf8JsonReader reader, JsonTokenType type)
    {
        if (reader.TokenType != type)
        {
            throw new JsonException($"The layout has {reader.TokenType} where {type} is expected.");
        }
    }

    private static double ReadNumber(ref Utf8JsonReader reader)
    {
        Expect(ref reader, JsonTokenType.Number);
        return reader.TryGetDouble(out var value) ? value : throw new JsonException("A number in the layout is too large.");
    }

    private static string ReadString(ref Utf8JsonReader reader)
    {
        Expect(ref reader, JsonTokenType.String);
        return GetText(ref reader);
    }

    /// <summary>Gets a text, or the name of a property. Half of a letter is none.</summary>
    private static string GetText(ref Utf8JsonReader reader)
    {
        try
        {
            return reader.GetString()!;
        }
        catch (InvalidOperationException exception)
        {
            throw new JsonException("A text in the layout is not valid.", exception);
        }
    }

    private static bool ReadBoolean(ref Utf8JsonReader reader) =>
        reader.TokenType is JsonTokenType.True or JsonTokenType.False ? reader.GetBoolean() : throw new JsonException($"The layout has {reader.TokenType} where true or false is expected.");
}
