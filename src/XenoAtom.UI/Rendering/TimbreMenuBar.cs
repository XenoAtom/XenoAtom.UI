// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a bar with menus as a low plate. In the title of a window it has none of its own.</summary>
public class TimbreMenuBar : ControlRenderer<MenuBar>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreMenuBar Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(MenuBar control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.IsInSystemMenu ? default : context.Content(control, GetPadding(control), TextKind.Body);
    }

    /// <inheritdoc/>
    public override void Arrange(MenuBar control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsInSystemMenu)
        {
            return;
        }

        context.Arrange(control.ItemsPart, context.Bounds.Deflate(context.Round(GetPadding(control))), HorizontalAlignment.Stretch, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(MenuBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.IsInSystemMenu)
        {
            return;
        }

        if (!control.IsInTitleBar)
        {
            DrawFace(control, context);
        }

        context.Draw(control.ItemsPart);
    }

    /// <summary>Draws the bar without its items.</summary>
    /// <param name="control">The bar.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(MenuBar control, DrawContext context)
        => context.Surface(context.Bounds, context.Theme.Sizes.PlateRadius, ThemeColor.PlateLow, Relief.Plate);

    private static InsetsF64 GetPadding(MenuBar bar) => bar.IsInTitleBar ? default : new InsetsF64(4);
}
