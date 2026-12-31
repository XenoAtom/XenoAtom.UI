// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.DragDrop;

/// <summary>Lies above a window while the user drags something over it: the picture beside the pointer, and the mark where it would drop.</summary>
internal partial class DragOverlay : Visual
{
    // Beside the pointer, so that the user sees where it drops.
    private const double Distance = 14;

    private readonly Visual? _picture;
    private readonly HStack? _content;

    /// <param name="data">What is dragged, or <see langword="null"/> when the system shows a picture of it.</param>
    public DragOverlay(DragData? data)
    {
        IsHitTestVisible = false;
        if (data is null)
        {
            return;
        }

        var sign = new Icon { VerticalAlignment = VerticalAlignment.Center };
        sign.Bind.Data.BindTo(new XenoAtom.Reactive.Computed<IconData?>(() => Effect switch
        {
            DropEffect.Copy => Icons.Plus,
            DropEffect.Link => Icons.Link,
            _ => null,
        }));
        sign.Bind.IsVisible.BindTo(new XenoAtom.Reactive.Computed<bool>(() => Effect is DropEffect.Copy or DropEffect.Link));
        var content = data.Picture ?? CreateText(data);
        content.VerticalAlignment = VerticalAlignment.Center;
        _content = new HStack(sign, content) { Spacing = 6 };
        _picture = new FloatPlate(_content) { Padding = new InsetsF64(10, 6), IsSmall = true, HasOwnShadow = true };
        SetOnlyChild(_picture);
    }

    /// <summary>Gets whether it shows a picture of what is dragged, besides the mark.</summary>
    public bool HasPicture => _picture is not null;

    /// <summary>Gets whether it marks the visual that takes it.</summary>
    private protected virtual bool HasMark => true;

    /// <summary>Gets or sets where the pointer is in the window.</summary>
    [Bindable]
    public partial PointF64 Place { get; set; }

    [Bindable]
    private partial DropEffect Effect { get; set; }

    /// <summary>Gets who takes it now, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial Visual? Target { get; private set; }

    [Bindable(Kind = PropertyKind.Picture)]
    private partial RectF64? Mark { get; set; }

    /// <summary>Lets go of the picture of the app, which goes into another window, or into the next drag.</summary>
    public virtual void Clear()
    {
        if (_content is { Children: [_, var picture] } content)
        {
            content.Remove(picture);
        }
    }

    /// <summary>Shows who takes it, or nobody.</summary>
    public void Show(Visual? target, RectF64? mark, DropEffect effect) => (Target, Mark, Effect) = (target, mark, effect);

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(context.Constraints.MaxWidth, context.Constraints.MaxHeight));

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (_picture is null)
        {
            return;
        }

        var (room, place) = (context.Bounds, Place);
        var size = context.Measure(_picture, new LayoutConstraints(room.Width / 2, room.Height)).Natural;

        // On the other side where there is no room. The place is one of the window, and the layout mirrors what it gets.
        var left = IsRightToLeft ? place.X - Distance - size.Width : place.X + Distance;
        left = left + size.Width > room.Width ? place.X - Distance - size.Width : left < 0 ? place.X + Distance : left;
        var top = place.Y + Distance + size.Height > room.Height ? place.Y - Distance - size.Height : place.Y + Distance;
        context.Arrange(_picture, RectF64.FromSize(IsRightToLeft ? room.Width - left - size.Width : left, top, size.Width, size.Height));
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawContext context)
    {
        if (HasMark && Target is { } target && ReferenceEquals(target.SystemWindow, SystemWindow) && GetSeenPart(target, Mark) is { } area)
        {
            var isLine = Mark is { } mark && (mark.Width == 0 || mark.Height == 0);
            if (isLine)
            {
                context.Fill(area.Inflate(1), ThemeColor.Accent);
            }
            else
            {
                // Inside of the target, because around it another one can cover the line.
                context.Outline(area.Deflate(2), Math.Max(0, Math.Max(target.PointerRadius, context.Theme.Sizes.ControlRadius) - 2), 2, ThemeColor.Accent);
            }
        }

        base.OnRender(context);
    }

    /// <summary>Gets the part of a visual that the user can see, in the window. The run that asks hears when something scrolls or moves.</summary>
    private static RectF64? GetSeenPart(Visual target, RectF64? mark)
    {
        var area = mark ?? new RectF64(default, target.Size);
        for (var visual = target; visual is not null; visual = visual.PlaceParent)
        {
            var position = visual.Position;
            area = area.Offset(new SizeF64(position.X, position.Y));
            if (visual.ScrolledBy is { } scroller)
            {
                area = area.Offset(scroller.GetShift());
                var viewport = scroller.Viewport;
                if (area.Right < viewport.Left || area.Left > viewport.Right || area.Bottom < viewport.Top || area.Top > viewport.Bottom)
                {
                    return null;
                }

                area = RectF64.Intersect(area, viewport);
            }
        }

        return area;
    }

    private TextBlock CreateText(DragData data)
    {
        if (data.Text is { } text)
        {
            return Create(text);
        }

        if (data.Find<FileList>() is { } files)
        {
            return files.Count == 1 ? Create(VisibleText.Of(files[0].Name)) : new TextBlock(() => UIText.Fill(UIStrings.Of(this).GetFileCount(files.Count), files.Count, "N0")) { MaxWidth = 240 };
        }

        // Of a long text only the beginning says what it is.
        return Create(data.Find<string>() is { } content ? content.Trim() is { Length: > 80 } trimmed ? trimmed[..80] : content.Trim() : data.DefaultText ?? "");

        static TextBlock Create(string text) => new(VisibleText.OfLines(text)) { MaxWidth = 240, MaxLines = 1 };
    }
}
