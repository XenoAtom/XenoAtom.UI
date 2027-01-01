// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>A copy that goes on with each press, in a look of the app.</summary>
internal static class ProgressBarSample
{
    // Bars that rise. The filling is drawn as if all was done, and the progress bar shows as much of it as there is.
    private sealed class StairsLook : ProgressBarLook
    {
        protected override void DrawRest(ProgressBar control, DrawContext context, RectF64 track) => DrawStairs(context, track, RestColor);

        protected override void DrawFill(ProgressBar control, DrawContext context, RectF64 track, ThemeColor color) => DrawStairs(context, track, color);

        private static void DrawStairs(DrawContext context, RectF64 track, ThemeColor color)
        {
            for (var x = 0.0; x < track.Width; x += 8)
            {
                var height = track.Height * (.25 + (.75 * x / track.Width));
                context.Fill(RectF64.FromSize(track.Left + x, track.Bottom - height, 5, height), color);
            }
        }
    }

    public static Visual Create()
    {
        var copied = new State<int>(3);
        return new VStack(
            new ProgressBar { Name = "Copying files", Look = new StairsLook { Height = 28, Radius = 0 } }.Value(() => copied.Value / 10d),
            new TextBlock(() => copied.Value == 10 ? "All files are copied" : $"{copied.Value} of 10 files"),
            new Button("Copy one more").Click(() => copied.Value = (copied.Value + 1) % 11)) { Spacing = 8, Width = 320 };
    }
}
