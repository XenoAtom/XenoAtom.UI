// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>The memory of a program with the number beside it, in a look of the app.</summary>
internal static class MeterSample
{
    // Lines as on a ruler, each fifth one longer. The meter shows as many of the lit ones as there are.
    private sealed class RulerLook : MeterLook
    {
        protected override void DrawRest(Meter control, DrawContext context, RectF64 track) => DrawLines(control, context, track, isLit: false);

        protected override void DrawLight(Meter control, DrawContext context, RectF64 track) => DrawLines(control, context, track, isLit: true);

        private void DrawLines(Meter control, DrawContext context, RectF64 track, bool isLit)
        {
            for (var i = 0; i <= 50; i++)
            {
                var line = GetPart(control, track, i / 50.5, (i + .5) / 50.5);
                var top = i % 5 == 0 ? line.Top : line.Center.Y;
                context.Fill(new RectF64(line.Left, top, line.Right, line.Bottom), isLit ? GetColor(control, context, i / 50d) : RestColor);
            }
        }
    }

    public static Visual Create()
    {
        var memory = new State<double>(12.4);
        return new VStack(
            new HStack(
                new TextBlock("Memory").Grow(1),
                new TextBlock(() => $"{memory.Value:0.0} of 32 GiB").Color(ThemeColor.InkSoft)) { Spacing = 12 },
            new Meter { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, Look = new RulerLook { Breadth = 20, Radius = 0 } }.Value(() => memory.Value),
            new WrapStack(
                new Button("Open a file").IsEnabled(() => memory.Value < 30).Click(() => memory.Value += 4.2),
                new Button("Close all").Click(() => memory.Value = 3.1)) { Spacing = 8, LineSpacing = 8 }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
