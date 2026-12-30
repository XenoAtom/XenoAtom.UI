// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace MotionSample;

/// <summary>Everything that moves. Press "Work for 2 seconds" and scroll: the handler sleeps, and nothing that the user sees waits for it.</summary>
internal static class MainWindow
{
    public static Window Create()
    {
        var isWide = new State<bool>(true);
        var hasDetails = new State<bool>(false);
        var names = new State<string[]>(["Kick", "Snare", "Hat", "Bass", "Keys", "Voice"]);
        var pressed = new State<string>("nothing");
        return new Window("Motion")
        {
            Width = 720,
            Height = 480,
            Background = ThemeColor.Chassis,
            Content = new DockLayout()
                .Top(new Plate(new HStack(
                    new Button("Pane").Click(() => isWide.Value = !isWide.Value),
                    new Button("Reverse").Click(() => names.Value = [.. names.Value.Reverse()]),
                    new Button("Details").Click(() => hasDetails.Value = !hasDetails.Value),
                    new Button("Work for 2 seconds").Primary().Click(static () => Thread.Sleep(2000)),
                    new Lamps()).Spacing(8)).Padding(12).Stretch())
                .Left(new Plate(new VStack(
                    new TextBlock("Tracks").Kind(TextKind.Title),
                    new ForEach<string, string>(() => names.Value, static name => name, static name => new Button(name.Value).Stretch())
                        .Transition(Transition.Fade, Motion.Eighth)
                        .Animate(Motion.Eighth)).Spacing(4).Stretch()).Padding(12).Stretch().Width(() => isWide.Value ? 220 : 96).Animate(Motion.Eighth))
                .Center(new Plate(new VStack(
                    new TextBlock(() => $"Last: {pressed.Value}"),
                    new If(() => hasDetails.Value, static () => new Plate(new TextBlock("What comes and goes, and the rest makes room.")).IsQuiet(true).Padding(12))
                        .Transition(Transition.Fade.And(Transition.Slide(0, -8)), Motion.Eighth),
                    new ScrollViewer(new VStack([.. Enumerable.Range(1, 200).Select(i => Field(i, pressed))]).Spacing(4)).Animate(Motion.Eighth)).Spacing(8).Stretch()).Padding(12).Stretch().Animate(Motion.Eighth)).Stretch(),
        };
    }

    private static T Stretch<T>(this T visual) where T : Visual => visual.HorizontalAlignment(HorizontalAlignment.Stretch).VerticalAlignment(VerticalAlignment.Stretch);

    private static Visual Field(int number, State<string> pressed) => new HStack(
        new TextBlock($"Field {number}").Width(80),
        new Button("Change").Click(() => pressed.Value = $"field {number}")).Spacing(8);
}

/// <summary>Three lamps that go on without the app.</summary>
internal sealed class Lamps : Visual
{
    private const double Diameter = 8;

    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(3 * Diameter + 8, 28));

    protected override void OnRender(DrawContext context)
    {
        for (var i = 0; i < 3; i++)
        {
            var place = RectF64.FromSize(i * (Diameter + 4), (context.Bounds.Height - Diameter) / 2, Diameter, Diameter);
            using (context.Pulsing(Pulse.Step(Motion.Quarter, i / 3d, (i + 1) / 3d, .25)))
            {
                context.Fill(place, Diameter / 2, ThemeColor.Signal);
            }
        }
    }
}
