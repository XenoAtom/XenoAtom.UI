// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using System.Text.Json;

namespace Editor.Model;

/// <summary>What a part of a file is.</summary>
public enum OutlineKind
{
    /// <summary>A namespace.</summary>
    Space,

    /// <summary>A class, a struct, an interface, an enum or a record.</summary>
    Type,

    /// <summary>A method, a constructor or an operator.</summary>
    Method,

    /// <summary>A property, an indexer or an event.</summary>
    Property,

    /// <summary>A name in a file with data.</summary>
    Name,

    /// <summary>A heading in a text.</summary>
    Heading,
}

/// <summary>A part of a file that has a name.</summary>
/// <param name="Name">The name.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Line">Its line, from 1 on.</param>
/// <param name="Depth">In how many others it is.</param>
public sealed record OutlineItem(string Name, OutlineKind Kind, int Line, int Depth);

/// <summary>Finds the parts of a file that have names. It reads the text and knows no compiler, so it goes on where something is wrong.</summary>
public static class Outline
{
    private const int DeepestName = 2;

    /// <summary>Gets whether somebody can find the parts of a kind of file.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="name">The name of the file.</param>
    public static bool Knows(FileKind kind, string name) => kind == FileKind.CSharp || kind == FileKind.Json || kind == FileKind.JsonWithComments || IsMarkdown(kind, name);

    /// <summary>Finds the parts, in the order of the text.</summary>
    /// <param name="kind">The kind of the file.</param>
    /// <param name="name">The name of the file.</param>
    /// <param name="text">Its text.</param>
    public static IReadOnlyList<OutlineItem> Read(FileKind kind, string name, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return kind == FileKind.CSharp ? new CSharpOutline(text).Read()
            : kind == FileKind.Json || kind == FileKind.JsonWithComments ? ReadJson(text)
            : IsMarkdown(kind, name) ? ReadMarkdown(text)
            : [];
    }

    private static bool IsMarkdown(FileKind kind, string name) => kind == FileKind.Words && name.EndsWith(".md", StringComparison.OrdinalIgnoreCase);

    private static List<OutlineItem> ReadMarkdown(string text)
    {
        var (items, line, isCode) = (new List<OutlineItem>(), 0, false);
        foreach (var part in text.AsSpan().EnumerateLines())
        {
            line++;
            if (part.TrimStart(' ').StartsWith("```"))
            {
                isCode = !isCode;
            }
            else if (!isCode && part.IndexOfAnyExcept('#') is > 0 and <= 6 and var depth && part[depth] == ' ' && part[depth..].Trim().TrimEnd('#').TrimEnd() is { Length: > 0 } heading)
            {
                items.Add(new OutlineItem(heading.ToString(), OutlineKind.Heading, line, depth - 1));
            }
        }

        return items;
    }

    private static List<OutlineItem> ReadJson(string text)
    {
        var (items, bytes) = (new List<OutlineItem>(), Encoding.UTF8.GetBytes(text));
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var (line, place) = (1, 0);
        try
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName && reader.CurrentDepth <= DeepestName)
                {
                    var start = (int)reader.TokenStartIndex;
                    line += bytes.AsSpan(place, start - place).Count((byte)'\n');
                    place = start;
                    items.Add(new OutlineItem(reader.GetString()!, OutlineKind.Name, line, reader.CurrentDepth - 1));
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // What stands before the fault is right.
        }

        return items;
    }
}
