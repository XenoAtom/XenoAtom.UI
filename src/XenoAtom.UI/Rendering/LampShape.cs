// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The light of a <see cref="Lamp"/>, and of one in a cell of a grid.</summary>
internal static class LampShape
{
    public static void Draw(DrawContext context, RectF64 place, LampState state)
    {
        const double Radius = 2;
        if (state == LampState.Off)
        {
            context.Outline(place, Radius, 1.5, ThemeColor.LineStrong);
        }
        else
        {
            context.Surface(place, Radius, GetColor(state), state == LampState.Busy ? Relief.Live : Relief.None);
        }
    }

    public static ThemeColor GetColor(LampState state) => state switch
    {
        LampState.Ok => ThemeColor.Ok,
        LampState.Busy => ThemeColor.Signal,
        LampState.Caution => ThemeColor.Caution,
        LampState.Fault => ThemeColor.Fault,
        _ => ThemeColor.LineStrong,
    };
}
