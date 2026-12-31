// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.DragDrop;

/// <summary>What the person has in the hand: a row or a text on a small plate, others below it, a sign of what a drop does, and why it does nothing.</summary>
internal sealed partial class DragCard : Visual
{
    // How far a sheet below looks out.
    private const double Step = 4;
    private const int MostSheets = 2;
    private const double WidestRow = 360;
    private const double SignSize = 20;

    private readonly Visual _content;
    private readonly FloatPlate _plate;
    private readonly FloatPlate _reason;
    private readonly TextBlock? _number;
    private readonly int _count;
    private readonly SizeF64? _row;

    /// <param name="content">What is on the plate.</param>
    /// <param name="count">How many things it stands for.</param>
    /// <param name="row">The size of the row that it shows, or <see langword="null"/> for something that is as large as its content.</param>
    public DragCard(Visual content, int count, SizeF64? row)
    {
        (_content, _count, _row) = (content, count, row);
        if (Zoom < 1)
        {
            // What does not get narrower would go on beside the plate.
            content.ClipToBounds = true;
        }

        // It flies to its place at the end, so it is a part of its own from the start.
        GetEffects();
        AddChild(_plate = new FloatPlate(content) { Padding = row is null ? new InsetsF64(10, 6) : default, IsSmall = true, HasOwnShadow = true });
        if (count > 1)
        {
            AddChild(_number = new TextBlock(count.ToString("N0", CultureInfo.CurrentCulture)) { Kind = TextKind.LabelStrong, Color = ThemeColor.OnAccent });
        }

        AddChild(_reason = new FloatPlate(new TextBlock(() => Reason ?? "") { MaxWidth = 240, Color = ThemeColor.FaultInk }) { Padding = new InsetsF64(8, 4), IsSmall = true, HasOwnShadow = true });
        _reason.Bind.IsVisible.BindTo(new Computed<bool>(() => Reason is not null));
    }

    /// <summary>Gets or sets what a drop does here.</summary>
    [Bindable]
    public partial DropEffect Effect { get; set; }

    /// <summary>Gets or sets whether something below the pointer knows it and does not take it.</summary>
    [Bindable]
    public partial bool IsRefused { get; set; }

    /// <summary>Gets or sets why it is refused.</summary>
    [Bindable]
    public partial string? Reason { get; set; }

    /// <summary>Gets how much of a row is seen.</summary>
    public double Zoom => _row is { Width: > WidestRow and var width } ? WidestRow / width : 1;

    /// <summary>Gets what shows a row that is in its list too, or <see langword="null"/>. Who reads the window finds the one in the list.</summary>
    public Visual? SecondRow => _row is null ? null : _plate;

    /// <summary>Lets go of the content.</summary>
    public void Release() => _plate.Content = null;

    /// <summary>Gets the content, or <see langword="null"/> after <see cref="Release"/>.</summary>
    public Visual? Content => _plate.Content is null ? null : _content;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
        => new(_row is { } row ? new SizeF64(Math.Min(row.Width, WidestRow), row.Height) : context.Measure(_plate, context.Constraints).Natural);

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var bounds = context.Bounds;
        context.Arrange(_plate, bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        if (_number is not null)
        {
            context.Arrange(_number, GetNumberPlace(context.Measure(_number, LayoutConstraints.Unbounded).Natural, bounds), HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        var reason = context.Measure(_reason, LayoutConstraints.Unbounded).Natural;
        context.Arrange(_reason, RectF64.FromSize(0, bounds.Height + 8, reason.Width, reason.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        var (bounds, radius) = (context.Bounds, context.Sizes.ControlRadius);
        for (var i = Math.Min(_count - 1, MostSheets); i > 0; i--)
        {
            context.Surface(new RectF64(i * Step, i * Step, bounds.Width - (i * Step), bounds.Height + (i * Step)), radius, ThemeColor.Float, Relief.Float);
        }

        context.Draw(_plate);
        if (Zoom < 1)
        {
            DrawSoftEnd(context, bounds, radius);
        }

        if (_number is not null)
        {
            var place = GetNumberPlace(_number.Size, bounds);
            context.Fill(IsRightToLeft ? new RectF64(bounds.Width - place.Right, place.Top, bounds.Width - place.Left, place.Bottom) : place, place.Height / 2, ThemeColor.Accent);
            context.Draw(_number);
        }

        DrawSign(context, bounds);
        context.Draw(_reason);
    }

    /// <summary>A row that is too wide goes out at its end, so that no word is cut.</summary>
    private void DrawSoftEnd(DrawContext context, RectF64 bounds, double radius)
    {
        const double Length = 56;
        var (face, color) = (bounds.Deflate(1), context.GetColor(ThemeColor.Float));
        var (from, to) = IsRightToLeft ? (face.Left + Length, face.Left) : (face.Right - Length, face.Right);
        context.Recorder.FillRoundedRect(new RoundedRectF64(face, radius - 1), new LinearGradient(new PointF64(from, 0), new PointF64(to, 0), color.WithAlpha(0), color), context.Transform);
    }

    private static RectF64 GetNumberPlace(SizeF64 number, RectF64 bounds)
    {
        // Large texts need more than the sign.
        var height = Math.Max(number.Height + 2, SignSize);
        var width = Math.Max(number.Width + 10, height);
        return RectF64.FromSize(bounds.Width - (width / 2) - 4, -height / 2, width, height);
    }

    private void DrawSign(DrawContext context, RectF64 bounds)
    {
        var (icon, color, ink) = IsRefused ? (Icons.Block, ThemeColor.Fault, ThemeColor.OnFault)
            : Effect == DropEffect.Copy ? (Icons.Plus, ThemeColor.Accent, ThemeColor.OnAccent)
            : Effect == DropEffect.Link ? (Icons.Link, ThemeColor.Accent, ThemeColor.OnAccent)
            : (null, default, default);
        if (icon is not null)
        {
            var left = IsRightToLeft ? bounds.Width - (SignSize / 2) : -SignSize / 2;
            var place = RectF64.FromSize(left, bounds.Height - (SignSize / 2), SignSize, SignSize);
            context.Fill(place, SignSize / 2, color);
            context.Icon(icon, place.Deflate(4), ink);
        }
    }
}
