// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>The colors of the theme, by what they are for.</summary>
internal static class ColorsPage
{
    public static Visual Create() => PageView.Sections(
        Group("Grounds", "From the window in the back to what floats in front.", ThemeColor.Chassis, ThemeColor.PlateLow, ThemeColor.Plate, ThemeColor.Well, ThemeColor.Key, ThemeColor.KeyHover, ThemeColor.KeyDown, ThemeColor.Float),
        Group("Ink", "How important a text is.", ThemeColor.Ink, ThemeColor.InkSoft, ThemeColor.InkFaint, ThemeColor.InkOff, ThemeColor.Line, ThemeColor.LineStrong),
        Group("You", "What the person does, and where the keyboard is.", ThemeColor.Accent, ThemeColor.AccentHover, ThemeColor.AccentDown, ThemeColor.AccentSoft, ThemeColor.AccentInk),
        Group("The machine", "What works right now, by itself.", ThemeColor.Signal, ThemeColor.SignalSoft, ThemeColor.SignalInk),
        Group("What it means", "Always with a word or an icon, never the color alone.", ThemeColor.Ok, ThemeColor.OkInk, ThemeColor.Caution, ThemeColor.CautionInk, ThemeColor.Fault, ThemeColor.FaultInk),
        Group("Charts", "In this order.", ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart3, ThemeColor.Chart4, ThemeColor.Chart5, ThemeColor.Chart6),
        Group("Code", "The words of a language are azure, texts green and numbers yellow. These two are for names.", ThemeColor.CodeType, ThemeColor.CodeName));

    private static Visual Group(string title, string text, params ReadOnlySpan<ThemeColor> colors)
    {
        var row = new Columns { ColumnWidth = 92, IsTiled = true, Spacing = 8, LineSpacing = 12 };
        foreach (var color in colors)
        {
            row.Add(new VStack(new Swatch(color) { HorizontalAlignment = HorizontalAlignment.Stretch }, new TextBlock(color.ToString()).Kind(TextKind.BodySmall)).Spacing(4));
        }

        return PageView.Section(title, text, row);
    }

    private sealed class Swatch(ThemeColor color) : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(92, 48));

        protected override void OnRender(DrawContext context)
        {
            context.Fill(context.Bounds, 6, color);
            context.Outline(context.Bounds, 6, 1, ThemeColor.Line);
        }
    }
}
