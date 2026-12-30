// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>One choice out of a few, all visible: buttons in a well. The control for it comes later, so here is what a renderer alone can do.</summary>
internal static class Segments
{
    /// <summary>Creates the choices.</summary>
    /// <param name="read">Reads what is chosen now.</param>
    /// <param name="choose">Gets what the person has chosen.</param>
    /// <param name="values">The texts and their values.</param>
    public static Visual Create<T>(Func<T> read, Action<T> choose, params ReadOnlySpan<(string Text, T Value)> values)
    {
        var row = new HStack { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (text, value) in values)
        {
            row.Add(new Button(text)
                .Grow(1)
                .IsChecked(() => EqualityComparer<T>.Default.Equals(read(), value))
                .Click(() => choose(value))
                .Use(SegmentButton.Default));
        }

        // A plate is a pane and fills its place. This one stands on the line of a text beside it.
        return new Plate(row.FocusScope(FocusScope.Group)) { Padding = default, VerticalAlignment = VerticalAlignment.Auto }.Use(WellPlate.Default);
    }

    /// <summary>The well around the buttons.</summary>
    private sealed class WellPlate : TimbrePlate
    {
        public static new readonly WellPlate Default = new();

        protected override void DrawFace(Plate control, DrawContext context)
            => context.Surface(context.Bounds, context.Theme.Sizes.ControlRadius, ThemeColor.Well, Relief.Well);
    }

    /// <summary>Only the chosen one has the body of a key.</summary>
    private sealed class SegmentButton : TimbreButton
    {
        public static new readonly SegmentButton Default = new();

        protected override void DrawFace(Button control, DrawContext context)
        {
            var radius = GetRadius(context);
            if (control.IsChecked == true)
            {
                context.Surface(context.Bounds, radius, ThemeColor.Key, Relief.Key);
            }
            else if (control.IsHovered)
            {
                context.Surface(context.Bounds, radius, ThemeColor.Choice, Relief.Choice);
            }
        }

        protected override void DrawMark(Button control, DrawContext context)
        {
        }

        protected override ThemeColor GetInk(Button control)
            => !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsChecked == true || control.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft;
    }
}
