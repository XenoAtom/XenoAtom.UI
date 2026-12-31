// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>What all controls have in common.</summary>
internal static class BasePages
{
    private const string Group = "Base";

    public static GalleryPage[] All { get; } =
    [
        new("Overview", Group, Icons.Overview, "XenoAtom.UI draws desktop apps in C#. Try a control, change the look, and copy the code of a sample.")
        {
            Banner = static shelf => Banner.Create(shelf.Look),
            Body = OverviewPage.Create,
        },
        new("Synthesizer", Group, Icons.Faders, "Many controls at work together. Turn a knob, and the curves, the needles and the meters follow. Each group has its own color.")
        {
            Body = static _ => SynthPage.Create(),
            Doc = "doc/values.md",
        },
        new("Looks", Group, Icons.Palette, "Seven ways to change how an app looks, from small to large. None needs what a later one knows, and none needs another control.")
        {
            Body = static _ => LooksPage.Create(),
            Doc = "doc/looks.md",
        },
        new("Colors", Group, Icons.Drop, "Code names a color by its role, and the theme gives the color. Blue is what you do, and orange is what the machine does.")
        {
            Body = static _ => ColorsPage.Create(),
            Doc = "doc/looks.md",
        },
        new("Text", Group, Icons.Text, "Two styles of letters: one for reading, and one for numbers, code and technical names.")
        {
            Body = static _ => TextPage.Create(),
            Sample = ("TextSample.cs", TextSample.Create),
            Doc = "doc/text.md",
        },
        new("Icons", Group, Icons.Star, "Drawn with a line of 1.4 units on a grid of 16. An app contains only the icons it uses.")
        {
            Body = static _ => IconsPage.Create(),
            Sample = ("IconSample.cs", IconSample.Create),
            Doc = "doc/controls.md",
        },
        new("Motion", Group, Icons.Metronome, "All times are notes, so they fit each other. At the right you can choose another time for each kind of motion, and the speed of all. What your hand holds, points at or scrolls is there at once in any case.")
        {
            Body = static _ => MotionPage.Create(),
            Sample = ("MotionSample.cs", MotionSample.Create),
            Doc = "doc/motion.md",
        },
    ];
}
