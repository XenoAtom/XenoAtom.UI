// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Files.Views;

/// <summary>The small picture of a file before its name.</summary>
internal sealed class PictureColumn : DataGridColumn<FileEntry>
{
    private readonly FilesContext _context;
    private readonly FolderPane _pane;

    public PictureColumn(FilesContext context, FolderPane pane) : base("Picture")
    {
        (_context, _pane, Title) = (context, pane, "");
        (CanSort, CanResize, CanMove) = (false, false, false);
    }

    /// <summary>Gets how wide the column is.</summary>
    public double WidthNow => GetSize().Width + 14;

    protected override void Show(FileEntry item, in DataGridCell cell)
        => cell.Drawing(GetSize(), (Column: this, Item: item), static (context, place, state) =>
        {
            var (column, item) = state;
            context.DrawEntry(place, item, column._context.Contents.Get(item, FileContents.SmallSide), column._context.GetColor(item, column._pane.Current), 4);
        });

    protected override string GetText(FileEntry item) => "";

    private SizeF64 GetSize() => _context.Session.Options.IsCompact ? new SizeF64(26 * _context.TextScale, 20 * _context.TextScale) : new SizeF64(46 * _context.TextScale, 34 * _context.TextScale);
}

/// <summary>How loud the sounds are, from their start to their end. It is only there for a folder with sounds.</summary>
internal sealed class WaveColumn : DataGridColumn<FileEntry>
{
    /// <summary>The width of a wave.</summary>
    public const double WaveWidth = 210;

    private readonly FilesContext _context;

    public WaveColumn(FilesContext context) : base("Wave")
    {
        (_context, Title) = (context, "");
        (CanSort, CanResize, CanMove) = (false, false, false);
    }

    protected override void Show(FileEntry item, in DataGridCell cell)
    {
        if (FileTypes.Get(item) == FileType.Sound && _context.Contents.Get(item, FileContents.SmallSide) is { Wave.Length: > 0 } content)
        {
            cell.Drawing(new SizeF64(WaveWidth, _context.Session.Options.IsCompact ? 18 : 28), content, static (context, place, content) => context.DrawWave(place, content.Wave, FileHues.Get(FileType.Sound)));
        }
    }

    protected override string GetText(FileEntry item) => "";
}

/// <summary>The size of a file. It is written into the memory of the stack, so a list that scrolls costs none.</summary>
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

/// <summary>When a file was changed, as people say it.</summary>
internal sealed class DateColumn : DataGridColumn<FileEntry>
{
    private readonly FilesSession _session;

    public DateColumn(FilesSession session) : base("Changed")
    {
        _session = session;
        Order = static (a, b) => a.Modified.CompareTo(b.Modified);
        Align = TextAlign.End;
    }

    protected override void Show(FileEntry item, in DataGridCell cell)
    {
        Span<char> buffer = stackalloc char[FileTexts.Longest];
        cell.Text(FileTexts.WriteDate(item.Modified, _session.Dates, _session.Zone, buffer), ThemeColor.InkSoft);
    }

    protected override string GetText(FileEntry item) => FileTexts.GetDate(item.Modified, _session.Dates, _session.Zone);
}

/// <summary>The folder of a file below the open one, which only a search shows.</summary>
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
