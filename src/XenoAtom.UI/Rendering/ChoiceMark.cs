// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The small well of a check box and of a radio button.</summary>
internal static class ChoiceMark
{
    public static void DrawFace(Pressable control, DrawContext context, RectF64 place, double radius, bool isOn)
        => DrawFace(context, place, radius, isOn, control.IsEffectivelyEnabled, control.IsHovered, control.IsPressed);

    public static void DrawFace(DrawContext context, RectF64 place, double radius, bool isOn, bool isEnabled, bool isHovered, bool isPressed)
    {
        if (!isEnabled)
        {
            context.Outline(place, radius, 1, ThemeColor.Line);
        }
        else if (isOn)
        {
            context.Fill(place, radius, isPressed ? ThemeColor.AccentDown : isHovered ? ThemeColor.AccentHover : ThemeColor.Accent);
        }
        else
        {
            context.Fill(place, radius, ThemeColor.Well);
            if (isPressed || isHovered)
            {
                context.Fill(place, radius, isPressed ? ThemeColor.Choice : ThemeColor.Hover);
            }

            context.Outline(place, radius, 1, ThemeColor.LineStrong);
        }
    }
}
