// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>The size of a file. It is written for each row that comes into view, and leaves no text behind.</summary>
internal sealed class SizeColumn : DataGridColumn<FileEntry>
{
    public SizeColumn() : base("Size")
    {
        Order = static (a, b) => a.Size.CompareTo(b.Size);
        Align = TextAlign.End;
    }

    protected override void Show(FileEntry item, in DataGridCell cell)
    {
        if (item.Kind == FileKind.File)
        {
            Span<char> buffer = stackalloc char[FileTexts.Longest];
            cell.Text(FileTexts.WriteSize(item.Size, buffer), ThemeColor.InkSoft, TextKind.Numeric);
        }
    }

    protected override string GetText(FileEntry item) => item.Kind == FileKind.File ? FileTexts.GetSize(item.Size) : "";
}

/// <summary>When a file was written.</summary>
internal sealed class DateColumn : DataGridColumn<FileEntry>
{
    private readonly TimeZoneInfo _zone;

    public DateColumn(TimeZoneInfo zone) : base("Changed")
    {
        _zone = zone;
        Order = static (a, b) => a.Modified.CompareTo(b.Modified);
    }

    protected override void Show(FileEntry item, in DataGridCell cell)
    {
        Span<char> buffer = stackalloc char[FileTexts.Longest];
        cell.Text(FileTexts.WriteDate(item.Modified, _zone, buffer), ThemeColor.InkSoft, TextKind.Numeric);
    }

    protected override string GetText(FileEntry item) => FileTexts.GetDate(item.Modified, _zone);
}

/// <summary>Where a file is that a search has found, from the open folder on.</summary>
internal sealed class PlaceColumn(Func<string?> getFolder) : DataGridColumn<FileEntry>("Folder")
{
    protected override void Show(FileEntry item, in DataGridCell cell) => cell.Text(GetPlace(item), ThemeColor.InkSoft);

    protected override string GetText(FileEntry item) => GetPlace(item).ToString();

    private ReadOnlySpan<char> GetPlace(FileEntry item)
    {
        var place = item.Folder.AsSpan();
        return getFolder() is { } folder && place.StartsWith(folder, StringComparison.Ordinal) ? place[folder.Length..].TrimStart(['/', '\\']) : place;
    }
}
