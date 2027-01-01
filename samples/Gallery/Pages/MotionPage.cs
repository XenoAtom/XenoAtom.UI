// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>Rows that make room, and the same way in each note value.</summary>
internal static class MotionPage
{
    public static Visual Create() => PageView.Sections(
        PageView.Section("Rows", "The rows of a list are at their places at once. This list has a RowMotion, so they make room.", CreateRows()),
        PageView.Section("Note values", "A sixteenth for a menu, an eighth for a pane, a quarter for a page.", CreateWays()));

    private static Visual CreateWays()
    {
        var isAtEnd = new State<bool>(false);
        var ways = PageView.Table(("Sixteenth", CreateWay(Motion.Sixteenth)), ("Eighth", CreateWay(Motion.Eighth)), ("Quarter", CreateWay(Motion.Quarter)));
        return new VStack(ways, new Button("Go").Click(() => isAtEnd.Value = !isAtEnd.Value)) { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Stretch };

        Visual CreateWay(Motion motion) => new Plate(new VStack(new Knot().HorizontalAlignment(() => isAtEnd.Value ? HorizontalAlignment.End : HorizontalAlignment.Start).Animate(motion)) { HorizontalAlignment = HorizontalAlignment.Stretch }) { Padding = new InsetsF64(4), HorizontalAlignment = HorizontalAlignment.Stretch }.Use(CodePlate.Default);
    }

    private static Visual CreateRows()
    {
        var names = new Queue<string>(["Triangle", "Shaker", "Cowbell", "Clave"]);
        var tracks = new BindableList<string>(["Kick", "Snare", "Hi-hat", "Clap", "Ride"]);
        var list = new ListView<string, string>(tracks, static track => track) { ItemContent = static (track, _) => new TextBlock(() => track.Value), Name = "Tracks", Height = 200, RowMotion = Motion.Sixteenth, HorizontalAlignment = HorizontalAlignment.Stretch };
        return new VStack(
            new HStack(
                new Button("Add").Click(() => tracks.Insert(1, names.Dequeue())).IsEnabled(() => tracks.Count < 9),
                new Button("Remove").Click(() =>
                {
                    names.Enqueue(tracks[1]);
                    tracks.RemoveAt(1);
                }).IsEnabled(() => tracks.Count > 5)).Spacing(8),
            list) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private sealed class Knot : Visual
    {
        protected override SizeHints OnMeasure(XenoAtom.UI.Rendering.MeasureContext context) => new(new SizeF64(20, 20));

        protected override void OnRender(XenoAtom.UI.Rendering.DrawContext context) => context.Fill(context.Bounds, 5, ThemeColor.Accent);
    }
}
