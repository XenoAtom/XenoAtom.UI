// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Looks for a <see cref="Spinner"/>. A program contains only those that it names.</summary>
/// <remarks>
/// <code>
/// var spinner = new Spinner { Look = SpinnerLooks.Orbit };   // This one
/// Application.Current.Use(SpinnerLooks.Comet);               // All of them
/// </code>
/// </remarks>
public static class SpinnerLooks
{
    /// <summary>Gets an arc that goes round, and grows and shrinks on its way.</summary>
    public static SpinnerLook Sweep => field ??= new(
        Seconds(1.6),
        LoopMark.Arc(9.5, 2.8, 1).Opacity(.26),
        LoopMark.Arc(9.5, 2.8, LoopValue.Through((0, .08), (.5, .7), (1, .08))).Turn(LoopValue.Through((0, 0), (.5, .72), (1, 2))));

    /// <summary>Gets a ring with a bright head and a long tail.</summary>
    public static SpinnerLook Comet => field ??= new(Seconds(1), LoopMark.Tail(9.5, 2.8, .82).Turn(LoopValue.Line(0, 1)));

    /// <summary>Gets eight dots in a ring. A light goes round, and each dot fades after it.</summary>
    public static SpinnerLook Dots => field ??= new(Seconds(1), LoopMark.Dot(LoopValue.Flash(3, 4.8)).Opacity(LoopValue.Flash(.32, 1)).Ring(8, radius: 9));

    /// <summary>Gets lines that point away from the middle, with a light that goes round.</summary>
    public static SpinnerLook Spokes => field ??= new(Seconds(1), LoopMark.Bar(2.4, 5.6).Opacity(LoopValue.Flash(.32, 1)).Ring(10, radius: 8.4));

    /// <summary>Gets arcs in each other that go against each other.</summary>
    public static SpinnerLook Duet => field ??= new(
        Seconds(1.8),
        [
            .. LoopMark.Arc(10, 2.4, .3).Turn(LoopValue.Line(0, 1)).Ring(2, radius: 0, spread: 0),
            .. LoopMark.Arc(5.2, 2.4, .32).Turn(LoopValue.Line(1, 0)).Opacity(.7).Ring(2, radius: 0, spread: 0),
        ]);

    /// <summary>Gets a dot that breathes, and two that go round it.</summary>
    public static SpinnerLook Orbit => field ??= new(
        Seconds(1.5),
        LoopMark.Arc(9, 1.4, 1).Opacity(.3),
        LoopMark.Dot(LoopValue.Wave(6, 7.4)),
        LoopMark.Dot(5.2).Y(-9).Orbit(LoopValue.Through((0, 0), (1, 1))),
        LoopMark.Dot(3.6).Y(-9).Orbit(LoopValue.Through((0, .5), (1, 1.5))).Opacity(.8));

    /// <summary>Gets a ring of segments, as the one of a gauge, that are lit one after the other.</summary>
    public static SpinnerLook Segments => field ??= new(Seconds(1.4), LoopMark.Arc(9.4, 3.6, .09).Turn(-.045).Opacity(LoopValue.Wave(.26, 1)).Ring(6, radius: 0));

    /// <summary>Gets three dots that jump one after the other.</summary>
    public static SpinnerLook Bounce => field ??= new(new LoopPicture(
        Seconds(1.1),
        LoopMark.Dot(5.4)
            .Y(LoopValue.Through((0, 5, LoopEase.SlowEnd), (.24, -6, LoopEase.SlowStart), (.48, 5, LoopEase.Hold), (1, 5)))
            .Opacity(LoopValue.Through((0, .6), (.24, 1), (.5, .6), (1, .6)))
            .Row(3, distance: 8, delay: .16)) { IsDirectional = true });

    /// <summary>Gets a row of dots that rise and sink as on a wave.</summary>
    public static SpinnerLook Swell => field ??= new(new LoopPicture(
        Seconds(1.2),
        LoopMark.Dot(LoopValue.Wave(2.8, 4.8)).Y(LoopValue.Wave(4, -4)).Opacity(LoopValue.Wave(.45, 1)).Row(5, distance: 6, delay: .13)) { Width = 30, IsDirectional = true });

    /// <summary>Gets nine dots, through which a light goes from corner to corner.</summary>
    public static SpinnerLook Grid => field ??= new(
        Seconds(1.3),
        LoopMark.Dot(LoopValue.Wave(3.2, 5.8)).Opacity(LoopValue.Wave(.32, 1)).Grid(3, 3, distance: 7.6, static (column, row) => (column + row) * .12));

    /// <summary>Gets five bars that go up and down as music does.</summary>
    public static SpinnerLook Equalizer => field ??= new(
        Seconds(1.6),
        Tone(-9, (0, 6), (.2, 15), (.45, 5), (.7, 12)),
        Tone(-4.5, (0, 14), (.25, 7), (.5, 20), (.78, 9)),
        Tone(0, (0, 8), (.18, 20), (.42, 10), (.66, 22)),
        Tone(4.5, (0, 18), (.3, 8), (.55, 16), (.8, 6)),
        Tone(9, (0, 7), (.25, 12), (.5, 5), (.75, 14)));

    /// <summary>Gets a wave that travels, as a tone on a scope.</summary>
    public static SpinnerLook Wave => field ??= new(new LoopPicture(Seconds(1.1), LoopMark.Wave(30, 20, 2, 2.4)) { Width = 32, IsDirectional = true });

    /// <summary>Gets three waves over each other, as a voice. Beside a text it is one that swells.</summary>
    public static SpinnerLook Voice => field ??= new(new LoopPicture(
        Seconds(1.8),
        LoopMark.Wave(34, LoopValue.Wave(8, 20), 1.5, 1.6).Opacity(.4).Delay(.5),
        LoopMark.Wave(34, LoopValue.Wave(18, 9), 2.5, 1.6).Opacity(.6).Delay(.2),
        LoopMark.Wave(34, LoopValue.Wave(12, 22), 2, 2.4)) { Width = 36, RestTime = .3, IsDirectional = true })
    {
        SmallPicture = new LoopPicture(Seconds(1.8), LoopMark.Wave(34, LoopValue.Wave(9, 22), 1.5, 2.6)) { Width = 36, RestTime = .3, IsDirectional = true },
    };

    /// <summary>Gets four squares that fold into one, turn, and open again.</summary>
    public static SpinnerLook Fold => field ??= new(
        Seconds(1.6),
        LoopMark.Bar(8, 8, 1.6)
            .Y(LoopValue.Through((0, 0), (.3, 5.5), (.7, 5.5), (1, 0)))
            .Orbit(LoopValue.Through((0, .125), (1, .625)))
            .Turn(.125)
            .Ring(4, radius: 11.4, spread: 0));

    /// <summary>Gets rings that grow from the middle and fade, as on water.</summary>
    public static SpinnerLook Ripple => field ??= new(
        Seconds(2),
        [
            LoopMark.Dot(3.8),
            .. LoopMark.Arc(LoopValue.Line(1.5, 11), 2.2, 1).Opacity(LoopValue.Through((0, 0), (.15, 1, LoopEase.Even), (1, 0))).Ring(2, radius: 0),
        ]);

    /// <summary>Gets the arm of a metronome. Beside a text it is only the arm.</summary>
    public static SpinnerLook Metronome => field ??= new(
        Seconds(1.6),
        LoopMark.Arc(18, 1.6, .16).Y(10).Turn(-.08).Opacity(.34),
        LoopMark.Dot(4.8).Y(9),
        LoopMark.Bar(2.4, 17).Y(.5).Turn(Swing, new PointF64(0, 8.5)),
        LoopMark.Bar(6.4, 4, 1.2).Y(-3.5).Turn(Swing, new PointF64(0, 12.5)))
    {
        SmallPicture = new LoopPicture(
            Seconds(1.6),
            LoopMark.Dot(6).Y(8.5),
            LoopMark.Bar(3.2, 19).Turn(LoopValue.Wave(-.1, .1), new PointF64(0, 8.5))),
    };

    private static LoopValue Swing => LoopValue.Wave(-.09, .09);

    private static LoopMark Tone(double x, params ReadOnlySpan<LoopStep> heights) => LoopMark.Bar(3, LoopValue.Through(heights)).X(x);

    private static TimeSpan Seconds(double seconds) => TimeSpan.FromSeconds(seconds);
}
