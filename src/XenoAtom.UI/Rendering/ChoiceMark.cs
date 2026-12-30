// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The small well of a check box and of a radio button.</summary>
internal static class ChoiceMark
{
    public static void DrawFace(Pressable control, DrawContext context, RectF64 place, double radius, bool isOn)
    {
        if (!control.IsEffectivelyEnabled)
        {
            context.Outline(place, radius, 1, ThemeColor.Line);
        }
        else if (isOn)
        {
            context.Fill(place, radius, control.IsPressed ? ThemeColor.AccentDown : control.IsHovered ? ThemeColor.AccentHover : ThemeColor.Accent);
        }
        else
        {
            context.Fill(place, radius, ThemeColor.Well);
            if (control.IsPressed || control.IsHovered)
            {
                context.Fill(place, radius, control.IsPressed ? ThemeColor.Choice : ThemeColor.Hover);
            }

            context.Outline(place, radius, 1, ThemeColor.LineStrong);
        }
    }
}
