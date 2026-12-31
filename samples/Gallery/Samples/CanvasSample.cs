// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>The plan of a release. The user moves the steps, and a line goes from each one to those that wait for it.</summary>
internal static class CanvasSample
{
    public static Visual Create()
    {
        var chosen = new State<Step?>(null);
        Step interviews = new("Interviews", "Ada", new DateOnly(2027, 1, 8), 1, Icons.Users, ThemeColor.Chart1);
        Step prices = new("Prices", "Noor", new DateOnly(2027, 1, 15), .4, Icons.Tag, ThemeColor.Chart2, interviews);
        Step design = new("Design", "Mika", new DateOnly(2027, 1, 13), 1, Icons.Palette, ThemeColor.Chart5, interviews);
        Step payments = new("Payments", "Jonas", new DateOnly(2027, 2, 5), .1, Icons.Card, ThemeColor.Chart4, prices, design);
        Step app = new("App", "Lin", new DateOnly(2027, 2, 12), .65, Icons.Mobile, ThemeColor.Chart3, design);
        Step help = new("Help pages", "Ada", new DateOnly(2027, 2, 19), 0, Icons.Book, ThemeColor.Chart6, design);
        Step test = new("Test", "Mika", new DateOnly(2027, 2, 26), 0, Icons.Bug, ThemeColor.Chart2, payments, app);
        Step release = new("Release", "All", new DateOnly(2027, 3, 9), 0, Icons.Flag, ThemeColor.Chart1, test, help);
        Step[] steps = [interviews, prices, design, payments, app, help, test, release];
        ReadOnlySpan<PointF64> places = [new(0, 0), new(0, 100), new(146, 100), new(0, 200), new(146, 200), new(292, 200), new(73, 300), new(180, 400)];

        var board = new Canvas
        {
            Name = "Plan of the release",
            Description = "Eight steps. Each one says what it waits for.",
            Height = 500,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CanNavigate = true,
            ShowsAll = true,
            Grid = 20,
            Ground = context =>
            {
                DrawGround(context);
                foreach (var step in steps)
                {
                    foreach (var before in step.WaitsFor)
                    {
                        DrawWay(context, before.Area, step.Area, isStrong: chosen.Value == step || chosen.Value == before);
                    }
                }
            },
        };
        for (var i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            step.Area = RectF64.FromSize(places[i].X, places[i].Y, 138, 64);
            step.Clicked += (_, _) => chosen.Value = chosen.Value == step ? null : step;
            step.IsChosen(() => chosen.Value == step);
            board.Nodes.Add(step);
        }

        board.PointerClicked += (_, ref _) => chosen.Value = null;

        return new VStack(
            board,
            new HStack(
                new TextBlock(() => chosen.Value is { } step ? $"{step.Name}: {step.Description}" : "Press a step, or move it").Color(ThemeColor.InkSoft).Trimming(TextTrimming.End).Grow(1),
                Button.IconOnly(new Command("Smaller", () => board.ZoomBy(.8, board.Seen.Center)) { Icon = Icons.ZoomOut }).Kind(ButtonKind.Quiet),
                new TextBlock(() => board.ActualZoom.ToString("P0", CultureInfo.CurrentCulture)) { Kind = TextKind.Numeric, MinWidth = 44, TextAlign = TextAlign.Center },
                Button.IconOnly(new Command("Larger", () => board.ZoomBy(1.25, board.Seen.Center)) { Icon = Icons.ZoomIn }).Kind(ButtonKind.Quiet),
                Button.IconOnly(new Command("Show all", () => board.ShowsAll = true) { Icon = Icons.FullScreen }).Kind(ButtonKind.Quiet)) { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Stretch }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    // A dash without a length is a dot. So one line of the ground is one line to draw.
    private static readonly Stroke s_dots = new(1.6) { Cap = LineCap.Round, Dashes = [0, 20] };

    /// <summary>Shows where the canvas is, and with the dots that it moves.</summary>
    internal static void DrawGround(CanvasContext context)
    {
        context.Surface(context.Bounds, 8 * context.Hairline, ThemeColor.Well, Relief.Well);
        if (context.Zoom < .5)
        {
            return;
        }

        var seen = context.Bounds;
        for (var y = Math.Floor(seen.Top / 20) * 20; y < seen.Bottom; y += 20)
        {
            context.Recorder.StrokeLine(new PointF64(Math.Floor(seen.Left / 20) * 20, y), new PointF64(seen.Right, y), s_dots, context.GetColor(ThemeColor.LineStrong), context.Transform);
        }
    }

    /// <summary>A curve from the lower side of a step to the upper side of the next one.</summary>
    private static void DrawWay(CanvasContext context, RectF64 from, RectF64 to, bool isStrong)
    {
        var (start, end) = (new PointF64(from.Center.X, from.Bottom), new PointF64(to.Center.X, to.Top - 3));
        var pull = Math.Max(16, Math.Abs(end.Y - start.Y) / 2);
        var path = new PathBuilder().MoveTo(start).CubicTo(new PointF64(start.X, start.Y + pull), new PointF64(end.X, end.Y - pull), end)
            .MoveTo(new PointF64(end.X - 5, end.Y - 6)).LineTo(end).LineTo(new PointF64(end.X + 5, end.Y - 6)).Build();
        context.Line(path, isStrong ? 2.5 : 1.5, isStrong ? ThemeColor.Accent : ThemeColor.InkFaint);
    }
}

/// <summary>A step of the plan. It draws itself, in the units of the canvas.</summary>
internal sealed partial class Step : CanvasNode
{
    private readonly string _person;
    private readonly DateOnly _day;
    private readonly double _progress;
    private readonly IconData _icon;
    private readonly ThemeColor _color;

    public Step(string name, string person, DateOnly day, double progress, IconData icon, ThemeColor color, params Step[] waitsFor)
    {
        (Name, _person, _day, _progress, _icon, _color, WaitsFor) = (name, person, day, progress, icon, color, waitsFor);
        (CanMove, CornerRadius) = (true, 10);
        Description = waitsFor.Length == 0 ? $"{State}." : $"{State}. Waits for {string.Join(" and ", waitsFor.Select(static step => step.Name))}.";
    }

    public Step[] WaitsFor { get; }

    [Bindable]
    public partial bool IsChosen { get; set; }

    protected override void OnDraw(CanvasContext context)
    {
        var card = context.Bounds;
        context.Surface(card, CornerRadius, ThemeColor.Float, Relief.Float);

        var badge = RectF64.FromSize(8, 10, 30, 30);
        context.Fill(badge, 8, context.Theme.GetTint(_color));
        context.Icon(_icon, badge.Deflate(6), _color);

        // Far away the second line is too small to read. With large texts there is no room for it.
        var text = new RectF64(45, 8, card.Right - 5, 46);
        var title = context.Text(Name, text, TextKind.LabelStrong, ThemeColor.Ink);
        if (context.Zoom >= .6 && title < 24)
        {
            context.Text(string.Create(CultureInfo.CurrentCulture, $"{_person}, {_day:d MMM}"), new RectF64(text.Left, text.Top + title, text.Right, text.Bottom), TextKind.Caption, ThemeColor.InkSoft);
        }

        var bar = new RectF64(8, card.Bottom - 12, card.Right - 8, card.Bottom - 8);
        context.Fill(bar, 2, ThemeColor.Well);
        if (_progress > 0)
        {
            context.Fill(new RectF64(bar.Left, bar.Top, bar.Left + (bar.Width * _progress), bar.Bottom), 2, _color);
        }

        if (IsChosen)
        {
            context.Outline(card, CornerRadius, 2, ThemeColor.Accent);
        }
    }

    private string State => _progress switch
    {
        0 => "Not started",
        1 => "Done",
        _ => _progress.ToString("P0", CultureInfo.CurrentCulture),
    };
}
