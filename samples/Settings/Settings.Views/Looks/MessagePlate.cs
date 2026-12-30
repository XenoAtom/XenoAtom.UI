// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Settings.Looks;

/// <summary>Draws a plate as a message: a soft ground of one color, on the plate that the message is about.</summary>
internal sealed class MessagePlate(ThemeColor ground, ThemeColor edge) : TimbrePlate
{
    /// <summary>Something is wrong.</summary>
    public static readonly MessagePlate Fault = new(ThemeColor.FaultSoft, ThemeColor.FaultInk);

    /// <summary>Somebody has to decide.</summary>
    public static readonly MessagePlate Caution = new(ThemeColor.CautionSoft, ThemeColor.CautionInk);

    /// <summary>The machine works.</summary>
    public static readonly MessagePlate Signal = new(ThemeColor.SignalSoft, ThemeColor.SignalInk);

    protected override void DrawFace(Plate control, DrawContext context)
    {
        var radius = context.Theme.Sizes.ControlRadius;
        context.Fill(context.Bounds, radius, ground);
        if (context.Theme.Mode == ThemeMode.HighContrast)
        {
            context.Outline(context.Bounds, radius, 1, edge);
        }
    }
}
