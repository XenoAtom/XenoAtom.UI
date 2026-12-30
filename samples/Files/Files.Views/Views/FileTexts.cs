// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using Files.Model;

namespace Files.Views;

/// <summary>What the app writes about files.</summary>
internal static class FileTexts
{
    /// <summary>The longest text of a size or a date.</summary>
    public const int Longest = 64;

    private static readonly string[] s_units = [" B", " KB", " MB", " GB", " TB", " PB", " EB"];

    // The endings of a disk are few, and a text for each row would cost memory with each scroll.
    private static readonly ConcurrentDictionary<string, string> s_kinds = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> s_kindsBySpan = s_kinds.GetAlternateLookup<ReadOnlySpan<char>>();

    /// <summary>Writes a size with at most three digits before the unit: <c>1.2 MB</c>. A KB has 1000 bytes, as on the box of a disk.</summary>
    /// <returns>The text, which is in the buffer.</returns>
    public static ReadOnlySpan<char> WriteSize(long size, Span<char> buffer)
    {
        var (value, unit) = ((decimal)size, 0);
        while (value >= 999.5m && unit < s_units.Length - 1)
        {
            value /= 1000;
            unit++;
        }

        value.TryFormat(buffer, out var length, unit == 0 || value >= 99.95m ? "0" : "0.0", CultureInfo.CurrentCulture);
        s_units[unit].CopyTo(buffer[length..]);
        return buffer[..(length + s_units[unit].Length)];
    }

    /// <summary>Gets a size as a text.</summary>
    public static string GetSize(long size) => WriteSize(size, stackalloc char[Longest]).ToString();

    /// <summary>Writes a date in the language of the app and the time zone of the computer.</summary>
    /// <returns>The text, which is in the buffer.</returns>
    public static ReadOnlySpan<char> WriteDate(DateTime date, TimeZoneInfo zone, Span<char> buffer)
        => TimeZoneInfo.ConvertTimeFromUtc(date, zone).TryFormat(buffer, out var length, "g", CultureInfo.CurrentCulture) ? buffer[..length] : default;

    /// <summary>Gets a date as a text.</summary>
    public static string GetDate(DateTime date, TimeZoneInfo zone) => WriteDate(date, zone, stackalloc char[Longest]).ToString();

    /// <summary>Gets what a file is, by the ending of its name.</summary>
    public static string GetKind(FileEntry entry)
    {
        switch (entry.Kind)
        {
            case FileKind.Folder:
                return "Folder";
            case FileKind.FolderLink:
                return "Link to a folder";
            case FileKind.Link:
                return "Link";
            case FileKind.Other:
                return "Device";
        }

        var ending = Path.GetExtension(entry.Name.AsSpan());
        return ending.Length is < 2 or > 12 ? "File" : s_kindsBySpan.TryGetValue(ending, out var known) ? known : s_kinds.GetOrAdd(ending.ToString(), static ending => $"{ending[1..].ToUpperInvariant()} file");
    }

    /// <summary>Gets a number of things as a text.</summary>
    public static string GetCount(int count, string one, string several) => string.Create(CultureInfo.CurrentCulture, $"{count:N0} {(count == 1 ? one : several)}");
}
