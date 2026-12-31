// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using Files.Model;
using XenoAtom.UI;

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

    /// <summary>Writes a date as people say it: "Today 13:46", "Yesterday 9:10", "19 June", or a date with its year.</summary>
    /// <param name="date">The date in UTC.</param>
    /// <param name="dates">Says what today is.</param>
    /// <param name="zone">The time zone of the user.</param>
    /// <param name="buffer">Gets the text.</param>
    public static ReadOnlySpan<char> WriteDate(DateTime date, DateSteps dates, TimeZoneInfo zone, Span<char> buffer)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(date, zone);
        var group = dates.GetGroup(date);
        if (group is not (DateSteps.TodayGroup or DateSteps.YesterdayGroup))
        {
            return local.TryFormat(buffer, out var length, group is > DateSteps.YesterdayGroup and < DateSteps.Years ? "m" : "d", CultureInfo.CurrentCulture) ? buffer[..length] : default;
        }

        ReadOnlySpan<char> day = dates.GetName(group);
        day.CopyTo(buffer);
        buffer[day.Length] = ' ';
        return local.TryFormat(buffer[(day.Length + 1)..], out var time, "t", CultureInfo.CurrentCulture) ? buffer[..(day.Length + 1 + time)] : day;
    }

    /// <summary>Gets a date as people say it.</summary>
    public static string GetDate(DateTime date, DateSteps dates, TimeZoneInfo zone) => WriteDate(date, dates, zone, stackalloc char[Longest]).ToString();

    /// <summary>Gets a date with its year and its time, for the question which one of two files is newer.</summary>
    public static string GetWholeDate(DateTime date, TimeZoneInfo zone) => TimeZoneInfo.ConvertTimeFromUtc(date, zone).ToString("g", CultureInfo.CurrentCulture);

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
        return ending.Length is < 2 or > 12 ? "File"
            : s_kindsBySpan.TryGetValue(ending, out var known) ? known
            : s_kinds.GetOrAdd(ending.ToString(), static ending => FileTypes.Get($"x{ending}", FileKind.File) is not FileType.Other and var type ? $"{FileTypes.GetSingleName(type)}, {ending[1..].ToUpperInvariant()}" : $"{VisibleText.Of(ending[1..]).ToUpperInvariant()} file");
    }

    /// <summary>Gets a number of things as a text.</summary>
    public static string GetCount(int count, string one, string several) => string.Create(CultureInfo.CurrentCulture, $"{count:N0} {(count == 1 ? one : several)}");
}
