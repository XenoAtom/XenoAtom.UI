// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A plate that glides, and rows that come and go.</summary>
internal static class MotionSample
{
    public static Visual Create()
    {
        var isAtEnd = new State<bool>(false);
        return new VStack(
            new Button("Move").Click(() => isAtEnd.Value = !isAtEnd.Value),
            new Plate(new TextBlock("A note"))
            {
                IsQuiet = true,
                Padding = new InsetsF64(12, 8),
            }
                .HorizontalAlignment(() => isAtEnd.Value ? HorizontalAlignment.End : HorizontalAlignment.Start)
                .Animate(Motion.Quarter),
            new If(() => isAtEnd.Value, static () => new TextBlock("It has arrived"))
                .Transition(Transition.Fade.And(Transition.Slide(0, -8)), Motion.Eighth))
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
    }
}
