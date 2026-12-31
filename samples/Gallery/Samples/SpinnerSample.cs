// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>A look of the app, for one spinner and for all in a part of the window.</summary>
internal static class SpinnerSample
{
    // Six petals open one after the other, on a grid of 24 x 24.
    private static SpinnerLook Flower { get; } = new(
        TimeSpan.FromSeconds(1.8),
        [
            LoopMark.Dot(4.5),
            .. LoopMark.Bar(5, 7.5)
                .Scale(LoopValue.Wave(.45, 1))
                .Opacity(LoopValue.Wave(.4, 1))
                .Ring(6, radius: 7.5),
        ]);

    public static Visual Create()
    {
        var reading = new HStack(new Spinner(), "Reading 214 packages");
        var installing = new HStack(new Spinner(), "Installing");
        return new HStack(
            new Spinner { Look = Flower, Height = 56 },
            new VStack(
                reading.Spacing(8),
                new Button(installing.Spacing(8)).Primary())
                .Spacing(12)
                .Use(Flower)).Spacing(24);
    }
}
