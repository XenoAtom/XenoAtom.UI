// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>The same way in each note value, side by side.</summary>
internal static class MotionPage
{
    public static Visual Create()
    {
        var isAtEnd = new State<bool>(false);
        var ways = new VStack { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (name, motion) in ((string, Motion)[])[("Sixteenth", Motion.Sixteenth), ("Eighth", Motion.Eighth), ("Quarter", Motion.Quarter)])
        {
            ways.Add(new Grid { ColumnSpacing = 16, HorizontalAlignment = HorizontalAlignment.Stretch }
                .Columns(Track.Fixed(90), Track.Share(1))
                .Cell(0, 0, new TextBlock(name) { VerticalAlignment = VerticalAlignment.Center }.Color(ThemeColor.InkSoft))
                .Cell(0, 1, new Plate(new VStack(new Knot().HorizontalAlignment(() => isAtEnd.Value ? HorizontalAlignment.End : HorizontalAlignment.Start).Animate(motion)) { HorizontalAlignment = HorizontalAlignment.Stretch }) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch }.Use(CodePlate.Default)));
        }

        return PageView.Section("Note values", "A sixteenth for a color, an eighth for something small, a quarter for a pane.", new VStack(ways, new Button("Go").Click(() => isAtEnd.Value = !isAtEnd.Value)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    private sealed class Knot : Visual
    {
        protected override SizeHints OnMeasure(XenoAtom.UI.Rendering.MeasureContext context) => new(new SizeF64(20, 20));

        protected override void OnRender(XenoAtom.UI.Rendering.DrawContext context) => context.Fill(context.Bounds, 5, ThemeColor.Accent);
    }
}
