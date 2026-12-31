// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Looks;
using Gallery.Shell;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>A synthesizer with one voice. The knobs, the faders and the gauges are controls of the library. The curves and the keys are drawn here, with a canvas.</summary>
internal static class SynthPage
{
    // Below this level nothing is heard, and the meters end.
    private const double Silence = -60;

    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(50);
    private static readonly ValueMarks s_waveMarks = ValueMarks.Named((0, "Sine"), (1, "Tri"), (2, "Saw"), (3, "Square"), (4, "Noise"));
    private static readonly ValueMarks s_cutoffMarks = ValueMarks.Named((20, "20"), (200, "200"), (2_000, "2k"), (20_000, "20k"));
    private static readonly ValueMarks s_needleMarks = ValueMarks.At(-20, -10, -5, 0, 3);
    private static readonly ValueScale s_time = ValueScale.Power(3);
    private static readonly ColorScale s_levels = ColorScale.Zones((Silence, ThemeColor.Ok), (-12, ThemeColor.Caution), (0, ThemeColor.Fault));
    private static readonly ColorScale s_heat = ColorScale.Blend((0, ThemeColor.Chart3), (.5, ThemeColor.Chart3), (1, ThemeColor.Signal));

    public static Visual Create()
    {
        var voice = new SynthVoice();
        voice.Advance(0);
        var holds = new State<bool>(true);
        return new Measuring(s_interval, () => voice.Advance(s_interval.TotalSeconds), new VStack(
            new Columns
            {
                ColumnWidth = 290,
                Spacing = 12,
                LineSpacing = 12,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            }.With(
                CreatePanel("Oscillator", Icons.Wave, ThemeColor.Chart2, new Canvas { Name = "Wave", Ground = context => DrawWave(context, voice) },
                    CreateKnob("Wave", new Dial(voice.Wave) { Maximum = 4, Step = 1, Marks = s_waveMarks, Color = ThemeColor.Chart2, Width = 138 }, null),
                    CreateKnob("Octave", new Dial(voice.Octave) { Minimum = -2, Maximum = 2, Step = 1, FillFrom = 0, DefaultValue = 0, Kind = DialKind.Lights, Color = ThemeColor.Chart2 }, () => $"{voice.Octave.Value:+0;-0;0}"),
                    CreateKnob("Tune", new Dial(voice.Tune) { Minimum = -50, Maximum = 50, Step = 1, FillFrom = 0, DefaultValue = 0, Color = ThemeColor.Chart2 }, () => $"{voice.Tune.Value:+0;-0;0} ct")),
                CreatePanel("Filter", Icons.Filter, ThemeColor.Chart1, new Canvas { Name = "Filter", Ground = context => DrawFilter(context, voice) },
                    CreateKnob("Cutoff", new Dial(voice.Cutoff) { Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic, Marks = s_cutoffMarks, DefaultValue = 640, Color = ThemeColor.Chart1, Width = 104 }.Modulation(voice.Depth).LiveValue(voice.LiveCutoff), () => GetFrequency(voice.Cutoff.Value)),
                    CreateKnob("Resonance", new Dial(voice.Resonance) { Minimum = -6, Maximum = 24, DefaultValue = 0, Color = ThemeColor.Chart1, Width = 56 }, () => $"{voice.Resonance.Value:0.0} dB")),
                CreatePanel("Envelope", Icons.ChartLine, ThemeColor.Chart6, new Canvas { Name = "Envelope", Ground = context => DrawEnvelope(context, voice) },
                    CreateFader("Attack", new Slider(voice.Attack) { Color = ThemeColor.Chart6, Minimum = 1, Maximum = 4_000, Scale = s_time }, () => GetTime(voice.Attack.Value)),
                    CreateFader("Decay", new Slider(voice.Decay) { Color = ThemeColor.Chart6, Minimum = 1, Maximum = 4_000, Scale = s_time }, () => GetTime(voice.Decay.Value)),
                    CreateFader("Sustain", new Slider(voice.Sustain) { Color = ThemeColor.Chart6 }, () => $"{voice.Sustain.Value:P0}"),
                    CreateFader("Release", new Slider(voice.Release) { Color = ThemeColor.Chart6, Minimum = 1, Maximum = 8_000, Scale = s_time }, () => GetTime(voice.Release.Value))),
                CreatePanel("Movement", Icons.Sync, ThemeColor.Chart5, new Canvas { Name = "Movement", Ground = context => DrawMovement(context, voice) },
                    CreateKnob("Rate", new Dial(voice.Rate) { Minimum = .1, Maximum = 20, Scale = ValueScale.Logarithmic, DefaultValue = 1, Color = ThemeColor.Chart5, Width = 56 }, () => $"{voice.Rate.Value:0.0#} Hz"),
                    CreateKnob("Depth", new Dial(voice.Depth) { Minimum = -1, FillFrom = 0, DefaultValue = 0, Color = ThemeColor.Chart5, Width = 56 }, () => $"{voice.Depth.Value:P0}")),
                CreatePanel("Amplifier", Icons.Faders, ThemeColor.Chart3, null,
                    CreateKnob("Drive", new Dial(voice.Drive) { Kind = DialKind.Ring, Colors = s_heat, DefaultValue = 0, ShowsValue = true, Format = static value => $"{value:P0}", Width = 72 }, null),
                    CreateKnob("Volume", new Dial(voice.Volume) { Minimum = Silence, Maximum = 6, Scale = ValueScale.Decibels, MarkDistance = 6, DefaultValue = 0, ShowsValue = true, Format = static value => $"{value:0.0} dB", Color = ThemeColor.Chart3, Width = 120 }, null),
                    CreateKnob("Balance", new Dial(voice.Balance) { Minimum = -100, Maximum = 100, Step = 1, FillFrom = 0, DefaultValue = 0, Color = ThemeColor.Chart3 }, () => voice.Balance.Value == 0 ? "Middle" : $"{Math.Abs(voice.Balance.Value):0} {(voice.Balance.Value < 0 ? "left" : "right")}")),
                CreatePanel("Output", Icons.Gauge, ThemeColor.Signal, null, CreateOutput(voice))),
            CreateKeys(voice, holds),
            new WrapStack(
                new CheckBox("Hold the note when the key is up").IsOn(holds),
                new TextBlock("It makes no sound. The meters show how loud it would be.") { VerticalAlignment = VerticalAlignment.Center }.Color(ThemeColor.InkFaint)) { Spacing = 24, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Center })
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        });
    }

    private static Columns With(this Columns columns, params ReadOnlySpan<Visual> panels)
    {
        foreach (var panel in panels)
        {
            columns.Add(panel);
        }

        return columns;
    }

    /// <summary>Creates a group of the front, with its own color: a head, a curve, and the knobs.</summary>
    private static Plate CreatePanel(string name, IconData icon, ThemeColor color, Canvas? picture, params ReadOnlySpan<Visual> knobs)
    {
        var row = new HStack(knobs) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var content = new VStack(new HStack(new Icon(icon).Color(color), new TextBlock(name).Kind(TextKind.LabelStrong)) { Spacing = 8 }) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (picture is not null)
        {
            (picture.Height, picture.HorizontalAlignment) = (60, HorizontalAlignment.Stretch);
            content.Add(picture);
        }

        content.Add(new ZStack(row) { MinHeight = picture is null ? 184 : 116, HorizontalAlignment = HorizontalAlignment.Stretch });
        return new Plate(content) { Padding = new InsetsF64(14, 12), HorizontalAlignment = HorizontalAlignment.Stretch }.Use(FramePlate.Default);
    }

    /// <summary>Creates a knob with its name above and its value below. A screen reader says the same.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="dial">The knob.</param>
    /// <param name="text">Gets the text of the value, or <see langword="null"/> when the knob or the names around it say it.</param>
    private static VStack CreateKnob(string name, Dial dial, Func<string>? text)
    {
        var knob = new VStack(new TextBlock(name).Kind(TextKind.Caption).Color(ThemeColor.InkSoft).HorizontalAlignment(HorizontalAlignment.Center), dial.Name(name).HorizontalAlignment(HorizontalAlignment.Center)) { Spacing = 6, MinWidth = 56, VerticalAlignment = VerticalAlignment.Center };
        if (text is not null)
        {
            dial.Format ??= _ => text();
            knob.Add(new TextBlock(() => text()).Kind(TextKind.Numeric).HorizontalAlignment(HorizontalAlignment.Center));
        }

        return knob;
    }

    private static VStack CreateFader(string name, Slider fader, Func<string> text)
    {
        (fader.IsVertical, fader.Height, fader.Format) = (true, 84, _ => text());
        return new VStack(
            fader.Name(name).HorizontalAlignment(HorizontalAlignment.Center),
            new TextBlock(() => text()).Kind(TextKind.Numeric).HorizontalAlignment(HorizontalAlignment.Center),
            new TextBlock(name).Kind(TextKind.Caption).Color(ThemeColor.InkSoft).HorizontalAlignment(HorizontalAlignment.Center)) { Spacing = 4, MinWidth = 52 };
    }

    private static HStack CreateOutput(SynthVoice voice)
    {
        return new HStack(
            new VStack(CreateNeedle("Left", voice.Left), CreateNeedle("Right", voice.Right)) { Spacing = 10 },
            CreateStrip("L", "Left", voice.Left),
            CreateStrip("R", "Right", voice.Right)) { Spacing = 14 };

        // The zero of such an instrument is 18 dB below the loudest level.
        static Gauge CreateNeedle(string name, State<double> level)
            => new Gauge { Name = $"{name}, needle", Minimum = -20, Maximum = 3, Unit = "VU", Kind = GaugeKind.Needle, Arc = GaugeArc.Flat, Scale = ValueScale.Decibels, Marks = s_needleMarks, FaultFrom = 0, Width = 168 }.Value(() => Math.Max(-20, level.Value + 18));

        static VStack CreateStrip(string sign, string name, State<double> level) => new(
            new Meter { Name = name, IsVertical = true, Minimum = Silence, Maximum = 6, Unit = "dB", Scale = ValueScale.Decibels, Colors = s_levels, HoldsPeak = true, Height = 156, HorizontalAlignment = HorizontalAlignment.Center }.Value(() => Math.Max(Silence, level.Value)),
            new TextBlock(sign).Kind(TextKind.Caption).Color(ThemeColor.InkSoft).HorizontalAlignment(HorizontalAlignment.Center)) { Spacing = 6 };
    }

    private static string GetFrequency(double value) => value >= 1000 ? $"{value / 1000:0.0#} kHz" : $"{value:0} Hz";

    private static string GetTime(double value) => value >= 1000 ? $"{value / 1000:0.0} s" : $"{value:0} ms";

    private static void DrawWave(CanvasContext context, SynthVoice voice)
    {
        var wave = (int)voice.Wave.Value;
        DrawCurve(context, ThemeColor.Chart2, .5, x => .5 - (.38 * SynthVoice.GetWave(wave, x * 2 % 1)));
    }

    private static void DrawFilter(CanvasContext context, SynthVoice voice)
    {
        // Both axes are those that people know: each decade has the same width, and 48 dB are the height.
        var live = voice.LiveCutoff.Value;
        DrawCurve(context, ThemeColor.Chart1, 1, x => Math.Clamp(.52 - (20 * Math.Log10(voice.GetFilter(20 * Math.Pow(1000, x), live)) / 52), .04, 1));
    }

    private static void DrawMovement(CanvasContext context, SynthVoice voice)
    {
        // Two seconds.
        var (rate, depth) = (voice.Rate.Value, voice.Depth.Value);
        DrawCurve(context, ThemeColor.Chart5, .5, x => .5 - (.42 * depth * (.5 - (.5 * Math.Cos(Math.Tau * rate * 2 * x)))));
    }

    private static void DrawEnvelope(CanvasContext context, SynthVoice voice)
    {
        var (attack, decay, release, sustain) = (GetWidth(voice.Attack.Value, 4_000), GetWidth(voice.Decay.Value, 4_000), GetWidth(voice.Release.Value, 8_000), voice.Sustain.Value);
        DrawCurve(context, ThemeColor.Chart6, 1, x =>
        {
            var level = x < attack ? x / attack
                : x < attack + decay ? 1 - ((1 - sustain) * (x - attack) / decay)
                : x < 1 - release ? sustain
                : sustain * (1 - x) / release;
            return .94 - (.84 * level);
        });

        static double GetWidth(double time, double longest) => .02 + (.28 * Math.Cbrt(time / longest));
    }

    /// <summary>Draws a curve in a well, with a soft area down or up to a line.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="color">The color.</param>
    /// <param name="ground">Where the area ends, from 0 at the top to 1.</param>
    /// <param name="get">Gets the height of a place, both from 0 to 1.</param>
    private static void DrawCurve(CanvasContext context, ThemeColor color, double ground, Func<double, double> get)
    {
        var all = context.Bounds;
        context.Surface(all, 6, ThemeColor.Well, Relief.Well);
        for (var i = 1; i < 4; i++)
        {
            context.Line(new PointF64(all.Width * i / 4, 6), new PointF64(all.Width * i / 4, all.Height - 6), 1, ThemeColor.Line);
        }

        var area = all.Deflate(8);
        var count = Math.Max(2, (int)area.Width);
        var (line, fill) = (new PathBuilder(), new PathBuilder());
        fill.MoveTo(new PointF64(area.Left, area.Top + (ground * area.Height)));
        for (var i = 0; i <= count; i++)
        {
            var x = (double)i / count;
            var point = new PointF64(area.Left + (x * area.Width), area.Top + (get(Math.Min(x, .9999)) * area.Height));
            _ = i == 0 ? line.MoveTo(point) : line.LineTo(point);
            fill.LineTo(point);
        }

        fill.LineTo(new PointF64(area.Right, area.Top + (ground * area.Height)));
        context.Recorder.Fill(fill, context.GetColor(color).WithAlpha(.18), context.Transform);
        context.Line(line.Build(), 2, color);
    }

    private static Canvas CreateKeys(SynthVoice voice, State<bool> holds)
    {
        const int Octaves = 2;
        ReadOnlySpan<string> names = ["C", "C sharp", "D", "D sharp", "E", "F", "F sharp", "G", "G sharp", "A", "A sharp", "B"];
        var keys = new Canvas { Name = "Keys", Extent = new RectF64(0, 0, Octaves * 7 * PianoKey.Wide, PianoKey.Long), ShowsAll = true, Height = PianoKey.Long + 4, HorizontalAlignment = HorizontalAlignment.Stretch };

        // The black ones lie above the white ones, so they come last.
        foreach (var isBlack in new[] { false, true })
        {
            for (var i = 0; i < Octaves * 12; i++)
            {
                if (names[i % 12].Length > 1 == isBlack)
                {
                    var number = i;
                    var key = new PianoKey(i, isBlack, voice, holds) { Name = string.Create(CultureInfo.InvariantCulture, $"{names[i % 12]} {3 + (i / 12)}") };
                    keys.Nodes.Add(key.IsDown(() => voice.Key.Value == number));
                }
            }
        }

        return keys;
    }
}

/// <summary>A key of the keyboard. It sounds from the press on, and not only after the click.</summary>
internal sealed partial class PianoKey : CanvasNode
{
    public const double Wide = 38;
    public const double Long = 112;

    private readonly int _number;
    private readonly bool _isBlack;
    private readonly SynthVoice _voice;
    private readonly State<bool> _holds;
    private bool _isInHand;

    public PianoKey(int number, bool isBlack, SynthVoice voice, State<bool> holds)
    {
        (_number, _isBlack, _voice, _holds, CornerRadius) = (number, isBlack, voice, holds, 4);

        // Each octave has seven white keys, and a black one lies over the gap after its white one.
        var white = (number / 12 * 7) + (int)Math.Ceiling((number % 12 > 4 ? (number % 12) + 1 : number % 12) / 2d);
        Area = isBlack ? RectF64.FromSize((white * Wide) - 11, 0, 22, Long * .62) : RectF64.FromSize((white * Wide) + 1, 0, Wide - 2, Long);

        // Enter, and a screen reader. The hand has done it already.
        Clicked += (_, _) =>
        {
            if (!_isInHand && _voice.Key.Value == _number)
            {
                _voice.LetGo();
            }
            else if (!_isInHand)
            {
                _voice.Press(_number);
            }
        };
    }

    [Bindable]
    public partial bool IsDown { get; set; }

    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        base.OnPointerPressed(ref e);
        if (e.Button == PointerButton.Left)
        {
            _isInHand = true;
            _voice.Press(_number);
        }
    }

    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        base.OnPointerReleased(ref e);
        LetGo();
    }

    protected internal override void OnPointerCanceled()
    {
        base.OnPointerCanceled();
        LetGo();
    }

    protected override void OnDraw(CanvasContext context)
    {
        // A piano has these two colors in each theme.
        var all = context.Bounds;
        context.Fill(all, 4, _isBlack ? Color.FromOklch(.26, .012, 265) : Color.FromOklch(.965, .008, 90));
        context.Outline(all, 4, 1, ThemeColor.LineStrong);
        if (IsDown)
        {
            context.Fill(new RectF64(all.Left + 4, all.Bottom - 14, all.Right - 4, all.Bottom - 5), 3, ThemeColor.Signal);
        }
    }

    private void LetGo()
    {
        if (_isInHand)
        {
            _isInHand = false;
            if (!_holds.Value)
            {
                _voice.LetGo();
            }
        }
    }
}
