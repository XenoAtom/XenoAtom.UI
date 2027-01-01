// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace Gallery.Pages;

/// <summary>What an app draws itself.</summary>
internal static class CanvasPages
{
    public static GalleryPage[] All { get; } =
    [
        new("Canvas", "Show", Icons.Brush, "A surface to draw on, such as a plan, a map or a page. Whatever people can press or move on it is a node that draws itself.")
        {
            Stage = static () =>
            {
                var sofa = new Furniture("Sofa", 16, DrawSofa) { Area = RectF64.FromSize(170, 256, 190, 84) };
                var canvas = new Canvas
                {
                    Name = "Living room",
                    Description = "Five metres by three metres sixty. The door is at the left, and the window at the top.",
                    Height = 320,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    CanNavigate = true,
                    ShowsAll = true,
                    Extent = s_room,
                    Nodes =
                    {
                        new Furniture("Books", 4, DrawBooks) { Area = RectF64.FromSize(460, 60, 30, 170) },
                        sofa,
                        new Furniture("Chair", 18, DrawChair) { Area = RectF64.FromSize(60, 150, 76, 76) },
                        new Furniture("Table", 45, DrawTable) { Area = RectF64.FromSize(220, 140, 90, 90) },
                        new Furniture("Plant", 24, DrawPlant) { Area = RectF64.FromSize(20, 20, 48, 48) },
                    },
                    Ground = DrawRoom,
                };
                return new Stage(
                    canvas,
                    Knob.Number("Zoom", canvas.Bind.Zoom, .25, 4),
                    Knob.Switch("ShowsAll", canvas.Bind.ShowsAll),
                    Knob.Switch("CanNavigate", canvas.Bind.CanNavigate),
                    Knob.Choice("Grid", canvas.Bind.Grid, ("None", 0), ("10 cm", 10), ("50 cm", 50)),
                    Knob.Switch("CanMove (sofa)", sofa.Bind.CanMove),
                    Knob.Value("Area (sofa)", () => string.Create(CultureInfo.CurrentCulture, $"{sofa.Area.Left:N0}, {sofa.Area.Top:N0}"))) { FillsWidth = true };
            },
            Examples =
            [
                new("A page to draw on", "The app takes the press, and gets the pointer until the button is up, also outside of the canvas.", CreateSketch),
                new("Seats", "Each seat is a node: the pointer, the arrows and a screen reader find it. Nothing here moves or zooms.", CreateSeats),
            ],
            Keys =
            [
                ("Arrows", "Another node"),
                ("Enter, Space", "Presses the node"),
                ("Alt+Arrows", "Moves the node, with Shift by one unit"),
                ("Shift+Arrows", "Moves what is seen"),
                ("+, -", "Closer, and further away"),
                ("0", "Everything"),
            ],
            Sample = ("CanvasSample.cs", CanvasSample.Create),
            Guide = Guide.Canvas,
        },
        new("3D scene", "Show", Icons.Box, "The scene of a 3D engine, in the frame of the window. Turn it with the mouse, click an object, and change it with the controls beside it.")
        {
            Body = static _ => ScenePage.Create(),
            Keys =
            [
                ("Arrows", "Turns the camera around the scene"),
                ("+, -", "Closer, and further away"),
                ("Wheel", "The same, after a click on the scene"),
                ("Right button, Shift", "Moves the camera to the side"),
            ],
            Sample = ("SceneSample.cs", SceneSample.Create),
            IsWide = true,
            Guide = Guide.Scenes,
        },
    ];

    // The room, in centimetres.
    private static readonly RectF64 s_room = new(0, 0, 500, 360);
    private static readonly GeometryPath s_door = new PathBuilder().MoveTo(new(0, 260)).LineTo(new(80, 260)).QuadraticTo(new(80, 340), new(0, 340)).Build();

    private static void DrawRoom(CanvasContext context)
    {
        CanvasSample.DrawGround(context);
        context.Fill(s_room, 4, ThemeColor.Plate);
        context.Fill(new RectF64(140, 110, 390, 320), 10, context.Theme.GetTint(ThemeColor.Chart2));
        context.Outline(new RectF64(148, 118, 382, 312), 6, 2, ThemeColor.Chart2);
        context.Outline(s_room.Inflate(8), 6, 8, ThemeColor.InkFaint);

        // The window and the door are places without a wall.
        context.Fill(new RectF64(160, -8, 380, 0), 0, ThemeColor.Chart1);
        context.Fill(new RectF64(-8, 260, 0, 340), 0, ThemeColor.Plate);
        context.Line(s_door, 2, ThemeColor.InkFaint);
    }

    private static void DrawSofa(CanvasContext context)
    {
        var all = context.Bounds;
        context.Fill(all, 16, ThemeColor.Chart5);
        for (var i = 0; i < 3; i++)
        {
            context.Fill(RectF64.FromSize(14 + (i * 55), 6, 52, all.Bottom - 28), 8, context.Theme.GetTint(ThemeColor.Chart5));
        }

        context.Text("Sofa", new RectF64(68, 22, 122, all.Bottom - 24), TextKind.Subheading, ThemeColor.Ink, TextAlign.Center);
    }

    private static void DrawChair(CanvasContext context)
    {
        var all = context.Bounds;
        context.Fill(all, 18, ThemeColor.Chart6);
        context.Fill(new RectF64(20, 12, all.Right - 5, all.Bottom - 12), 12, context.Theme.GetTint(ThemeColor.Chart6));
    }

    private static void DrawTable(CanvasContext context)
    {
        var all = context.Bounds;
        context.Surface(all, all.Width / 2, ThemeColor.Float, Relief.Float);
        context.Outline(all, all.Width / 2, 3, ThemeColor.Chart2);
        context.Text("Table", new RectF64(0, all.Center.Y - 12, all.Right, all.Bottom), TextKind.Subheading, ThemeColor.Ink, TextAlign.Center);
    }

    private static void DrawPlant(CanvasContext context)
    {
        for (var i = 0; i < 6; i++)
        {
            var (x, y) = Math.SinCos(i * Math.PI / 3);
            var leaf = context.Bounds.Center + new SizeF64(x * 14, y * 14);
            context.Fill(RectF64.FromSize(leaf.X - 9, leaf.Y - 9, 18, 18), 9, ThemeColor.Chart6);
        }

        context.Fill(context.Bounds.Deflate(16), 8, context.Theme.GetTint(ThemeColor.Chart6));
    }

    private static void DrawBooks(CanvasContext context)
    {
        ReadOnlySpan<ThemeColor> backs = [ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart5, ThemeColor.Chart4, ThemeColor.Chart6, ThemeColor.Chart3];
        context.Surface(context.Bounds, 4, ThemeColor.Float, Relief.Float);
        for (var (i, y) = (0, 5d); y < context.Bounds.Bottom - 12; y += 10 + (i++ * 5 % 7))
        {
            context.Fill(RectF64.FromSize(5, y, 20, 7 + (i * 5 % 7)), 1, backs[i * 7 % backs.Length]);
        }
    }

    private static readonly (ThemeColor Color, string Name)[] s_inks = [(ThemeColor.Chart1, "Blue"), (ThemeColor.Chart2, "Orange"), (ThemeColor.Chart6, "Green"), (ThemeColor.Chart5, "Violet"), (ThemeColor.Ink, "Ink")];

    private static string GetName(ThemeColor color) => Array.Find(s_inks, ink => ink.Color == color).Name;

    private static Visual CreateSketch()
    {
        var strokes = new BindableList<(GeometryPath Path, ThemeColor Color)>();
        var color = new State<ThemeColor>(ThemeColor.Chart1);
        var current = new State<GeometryPath?>(null);
        var path = new PathBuilder();
        AddHouse(strokes);

        var canvas = new Canvas
        {
            Name = "Page",
            Height = 240,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Cursor = CursorShape.Crosshair,
            Ground = context =>
            {
                context.Surface(context.Bounds, 8, ThemeColor.Well, Relief.Well);
                foreach (var (line, ink) in strokes)
                {
                    context.Line(line, 4, ink);
                }
            },

            // Only this one draws again while the pen moves.
            Overlay = context =>
            {
                if (current.Value is { } line)
                {
                    context.Line(line, 4, color.Value);
                }
            },
        }.Description(() => string.Create(CultureInfo.CurrentCulture, $"{strokes.Count} lines"));

        var last = default(PointF64);
        canvas.PointerPressed += (_, ref e) =>
        {
            if (e.Button == PointerButton.Left)
            {
                e.IsHandled = true;
                last = canvas.ToPlane(e.GetPosition(canvas));
                current.Value = path.Clear().MoveTo(last).LineTo(last).Build();
            }
        };
        canvas.PointerMoved += (_, ref e) =>
        {
            if (current.Value is not null)
            {
                // Curves through the middle between two places of the pointer are smooth.
                var next = canvas.ToPlane(e.GetPosition(canvas));
                current.Value = path.QuadraticTo(last, new PointF64((last.X + next.X) / 2, (last.Y + next.Y) / 2)).Build();
                last = next;
            }
        };
        canvas.PointerReleased += (_, ref e) =>
        {
            if (current.Value is { } line)
            {
                strokes.Add((line, color.Value));
                current.Value = null;
            }
        };

        return new VStack(
            canvas,
            new WrapStack(
                new SegmentedControl<ThemeColor>(color, static ink => new Icon(Icons.Brush) { Name = GetName(ink) }.Color(ink), [.. s_inks.Select(static ink => ink.Color)]) { Name = "Color" },
                new Button("Undo").Click(() => strokes.RemoveAt(strokes.Count - 1)).IsEnabled(() => strokes.Count > 0),
                new Button("Clear").Kind(ButtonKind.Quiet).Click(strokes.Clear).IsEnabled(() => strokes.Count > 0)) { Spacing = 8 }) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static void AddHouse(BindableList<(GeometryPath, ThemeColor)> strokes)
    {
        strokes.Add((new PathBuilder().MoveTo(new(60, 200)).LinesTo(new(60, 120), new(110, 70), new(160, 120), new(160, 200)).LineTo(new(60, 200)).Build(), ThemeColor.Ink));
        strokes.Add((new PathBuilder().MoveTo(new(96, 200)).LinesTo(new(96, 150), new(124, 150), new(124, 200)).Build(), ThemeColor.Chart2));
        strokes.Add((new PathBuilder().ArcAround(new(250, 66), 22, 0, 2 * Math.PI).Build(), ThemeColor.Chart2));
        strokes.Add((new PathBuilder().MoveTo(new(20, 204)).CubicTo(new(120, 214), new(210, 190), new(330, 204)).Build(), ThemeColor.Chart6));
    }

    private static Visual CreateSeats()
    {
        const int Rows = 6, Columns = 14;
        var chosen = new BindableList<Seat>();
        var canvas = new Canvas
        {
            Name = "Seats",
            Extent = new RectF64(0, 0, (Columns * 26) + 20, (Rows * 28) + 40),
            ShowsAll = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            Ground = static context =>
            {
                var screen = new PathBuilder().MoveTo(new(50, 14)).QuadraticTo(new((Columns * 13) + 10, 0), new((Columns * 26) - 30, 14)).Build();
                context.Line(screen, 4, ThemeColor.Signal);
            },
        };
        for (var i = 0; i < Rows * Columns; i++)
        {
            var (row, column) = (i / Columns, i % Columns);

            // An aisle in the middle, and the seats of the others.
            var seat = new Seat($"Row {(char)('A' + row)}, seat {column + 1}", isTaken: (i * 37 % 100) < 34)
            {
                Area = RectF64.FromSize((column * 26) + (column >= Columns / 2 ? 20 : 0), 34 + (row * 28), 22, 22),
            };
            seat.IsEnabled = !seat.IsTaken;
            seat.IsChosen(() => chosen.Contains(seat)).Description(() => seat.IsTaken ? "Taken" : seat.IsChosen ? "Yours" : "Free");
            seat.Clicked += (_, _) =>
            {
                if (!chosen.Remove(seat))
                {
                    chosen.Add(seat);
                }
            };
            seat.Tooltip(seat.Name);
            canvas.Nodes.Add(seat);
        }

        return new VStack(
            canvas,
            new TextBlock(() => chosen.Count == 0 ? "No seat yet" : string.Join(" \u00b7 ", chosen.Select(static seat => seat.Name))) { HorizontalAlignment = HorizontalAlignment.Center }.Color(ThemeColor.InkSoft)) { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}

/// <summary>A piece of furniture, seen from above.</summary>
internal sealed class Furniture : CanvasNode
{
    private readonly CanvasPainter _draw;

    public Furniture(string name, double radius, CanvasPainter draw) => (Name, CornerRadius, _draw, CanMove) = (name, radius, draw, true);

    protected override void OnDraw(CanvasContext context) => _draw(context);
}

/// <summary>A seat of a cinema.</summary>
internal sealed partial class Seat : CanvasNode
{
    public Seat(string name, bool isTaken) => (Name, IsTaken, CornerRadius) = (name, isTaken, 6);

    public bool IsTaken { get; }

    [Bindable]
    public partial bool IsChosen { get; set; }

    protected override void OnDraw(CanvasContext context)
    {
        var place = context.Bounds;
        if (IsTaken)
        {
            context.Fill(place.Deflate(7), 4, ThemeColor.InkOff);
            return;
        }

        context.Fill(place, CornerRadius, IsChosen ? ThemeColor.Accent : ThemeColor.Well);
        if (IsChosen)
        {
            context.Icon(Icons.Check, place.Deflate(4), ThemeColor.OnAccent);
        }
        else
        {
            context.Outline(place, CornerRadius, 1.5, IsHovered ? ThemeColor.Accent : ThemeColor.LineStrong);
        }
    }
}
