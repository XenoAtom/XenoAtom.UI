// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The icon of a <see cref="TitleBar"/>: the visual of the app, or the icon of the window.</summary>
/// <remarks>It draws the icon of the window itself. An <see cref="Image"/> would bring the code that loads images into each app.</remarks>
internal sealed class TitleIcon : Visual
{
    public Visual? Content
    {
        get => GetOnlyChild();
        set => SetOnlyChild(value);
    }

    /// <summary>Gets whether there is something to show.</summary>
    public bool HasPicture => Content is not null || Bitmap is not null;

    // The bar asks again when it comes into another window.
    private Bitmap? Bitmap => ((TitleBar)Parent!).WindowIcon;

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        if (Content is { } content)
        {
            return context.Measure(content, context.Constraints);
        }

        // The pixels of a bitmap say nothing about its size here.
        var side = context.Sizes.Icon + 2;
        return Bitmap is null ? default : new SizeHints(context.RoundUp(new SizeF64(side, side)));
    }

    protected override void OnArrange(ArrangeContext context)
    {
        if (Content is { } content)
        {
            context.Arrange(content, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    protected override void OnRender(DrawContext context)
    {
        if (Content is null && Bitmap is { Width: > 0, Height: > 0 } bitmap)
        {
            var (bounds, scale) = (context.Bounds, Math.Min(context.Bounds.Width / bitmap.Width, context.Bounds.Height / bitmap.Height));
            var (width, height) = (bitmap.Width * scale, bitmap.Height * scale);
            context.Recorder.DrawImage(bitmap, RectF64.FromSize((bounds.Width - width) / 2, (bounds.Height - height) / 2, width, height), default, context.Transform);
        }

        base.OnRender(context);
    }
}
