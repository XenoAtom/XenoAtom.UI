// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;

namespace Files.Views;

/// <summary>A file as a tile: its picture or its shape, and its name below. In a wall it is only the picture.</summary>
internal sealed class FileTile : Visual
{
    private const double Shape = .66;
    private const double LabelGap = 6;
    private const double Radius = 5;

    // In a narrower tile the size would take the place of the name.
    private const double RoomForSize = 150;

    private readonly FilesContext _context;
    private readonly FolderPane _pane;
    private readonly State<FileEntry> _item;
    private readonly Visual? _label;

    // The name on the tile of a wall. A picture has it only while it is selected, and all other files always.
    private readonly TextBlock? _caption;

    /// <summary>Initializes a new instance of the <see cref="FileTile"/> class.</summary>
    /// <param name="context">What the window shares.</param>
    /// <param name="pane">The folder.</param>
    /// <param name="item">The file, which changes when the list gives the tile to another one.</param>
    /// <param name="isWall">Whether it is only the picture.</param>
    /// <param name="createEditor">Makes the field for another name.</param>
    /// <param name="renamed">The file that gets another name now.</param>
    public FileTile(FilesContext context, FolderPane pane, State<FileEntry> item, bool isWall, Func<FileEntry, Visual> createEditor, State<long> renamed)
    {
        (_context, _pane, _item) = (context, pane, item);
        (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        if (!isWall)
        {
            _label = new If(() => renamed.Value == item.Value.Id, () => createEditor(item.Value), () => CreateLabel(context, item)) { HorizontalAlignment = HorizontalAlignment.Stretch };
            AddChild(_label);
        }
        else
        {
            AddChild(_caption = new TextBlock { Kind = TextKind.Label, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.Middle }.Text(() => VisibleText.Of(item.Value.Name)).Color(() => HasPicture ? Colors.White : ThemeColor.Ink));
        }
    }

    private bool HasPicture => !_item.Value.IsFolder && _context.Contents.GetKnown(_item.Value)?.Picture is not null;

    private static Grid CreateLabel(FilesContext context, State<FileEntry> item)
    {
        var name = new TextBlock { Kind = TextKind.Label, Wrapping = TextWrapping.NoWrap, Trimming = TextTrimming.Middle }.Text(() => VisibleText.Of(item.Value.Name)).Color(() => (item.Value.Marks & FileMarks.Hidden) != 0 ? ThemeColor.InkFaint : ThemeColor.Ink);
        var size = new TextBlock(() =>
        {
            Span<char> buffer = stackalloc char[FileTexts.Longest];
            return $"{(item.Value.Kind == FileKind.File ? FileTexts.WriteSize(item.Value.Size, buffer) : default)}";
        }) { Kind = TextKind.Caption, Color = ThemeColor.InkFaint, Margin = new InsetsF64(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        size.IsVisible(() => context.Session.Options.TileWidth >= RoomForSize && item.Value.Kind == FileKind.File);
        return new Grid { HorizontalAlignment = HorizontalAlignment.Stretch }.Columns(Track.Share(1), Track.Auto).Cell(0, 0, name).Cell(0, 1, size);
    }

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var width = double.IsFinite(context.Constraints.MaxWidth) ? context.Constraints.MaxWidth : _context.Session.Options.TileWidth;
        if (_label is null)
        {
            _ = context.Measure(_caption!, new LayoutConstraints(Math.Max(0, width - 20), double.PositiveInfinity));
            return new SizeHints(new SizeF64(width, 0));
        }

        var label = context.Measure(_label, new LayoutConstraints(width, double.PositiveInfinity)).Natural.Height;
        return new SizeHints(context.RoundUp(new SizeF64(width, (width * Shape) + LabelGap + label)));
    }

    protected override void OnArrange(ArrangeContext context)
    {
        if (_caption is not null)
        {
            var room = Math.Max(0, context.Bounds.Width - 20);
            var line = context.Measure(_caption, new LayoutConstraints(room, double.PositiveInfinity)).Natural.Height;
            context.Arrange(_caption, RectF64.FromSize(10, context.Bounds.Height - line - 8, room, line), HorizontalAlignment.Start, VerticalAlignment.Center);
        }
        else if (_label is not null)
        {
            var height = context.Measure(_label, new LayoutConstraints(context.Bounds.Width, double.PositiveInfinity)).Natural.Height;
            context.Arrange(_label, new RectF64(0, context.Bounds.Height - height, context.Bounds.Width, context.Bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    protected override void OnRender(DrawContext context)
    {
        var item = _item.Value;
        var side = context.Bounds.Width * (Window?.Scale ?? 1) > FileContents.SmallSide * 1.2 ? FileContents.LargeSide : FileContents.SmallSide;
        var (content, color) = (_context.Contents.Get(item, side), _context.GetColor(item, _pane.Current));
        if (_label is null)
        {
            if (content?.Picture is not null && !item.IsFolder)
            {
                context.DrawEntry(context.Bounds, item, content, color, 0);
                if (_pane.View.Selection.Contains(item.Id))
                {
                    context.Recorder.FillRect(new RectF64(0, context.Bounds.Height - _caption!.Size.Height - 16, context.Bounds.Width, context.Bounds.Height), Colors.Black.WithAlpha(.55f), context.Transform);
                    context.Draw(_caption);
                }

                return;
            }

            context.Fill(context.Bounds, context.Theme.GetGround());
            if (context.Theme.Mode != ThemeMode.Light)
            {
                context.Outline(context.Bounds, 0, 1, ThemeColor.Line);
            }

            context.DrawEntry(Inset(new RectF64(0, 0, context.Bounds.Width, Math.Max(0, context.Bounds.Height - _caption!.Size.Height - 6))), item, content, color, 0);
            context.Draw(_caption);
            return;
        }

        var place = new RectF64(0, 0, context.Bounds.Width, Math.Max(0, context.Bounds.Height - _label.Size.Height - LabelGap));
        if (item.IsFolder || content?.Picture is null)
        {
            // Something quiet behind the shape, so that all tiles have the same size.
            context.Fill(place, Radius, context.Theme.GetGround());
            if (context.Theme.Mode == ThemeMode.HighContrast)
            {
                context.Outline(place, Radius, 1, ThemeColor.Line);
            }

            context.DrawEntry(Inset(place), item, content, color, 0);
        }
        else
        {
            context.DrawEntry(place, item, content, color, Radius);
        }

        context.Draw(_label);
    }

    private static RectF64 Inset(RectF64 place)
    {
        var gap = place.Height * .15;
        return new RectF64(place.Left + gap, place.Top + gap, place.Right - gap, place.Bottom - gap);
    }
}
