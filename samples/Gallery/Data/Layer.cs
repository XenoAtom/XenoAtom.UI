// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.Reactive;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Samples;

/// <summary>A shape of a picture, a text, or a group of others. The first one of a list lies above the others.</summary>
internal sealed partial class Layer(string name, Color color = default, string shape = "")
{
    public static readonly SizeF64 PictureSize = new(400, 240);

    private static readonly Color s_night = Color.Parse("#1A2347");

    private readonly GeometryPath _shape = GeometryPath.Parse(shape);

    /// <summary>Gets what is in a group, and for a shape <see langword="null"/>.</summary>
    public BindableList<Layer>? Layers { get; init; }

    /// <summary>Gets where the letters of a text begin. They grow with the size of the text of the theme, so there is room for larger ones.</summary>
    public PointF64? TextPlace { get; init; }

    public TextKind TextKind { get; init; }

    [Bindable]
    public partial string Name { get; set; } = name;

    [Bindable]
    public partial bool IsHidden { get; set; }

    [Bindable]
    public partial bool IsLocked { get; set; }

    /// <summary>Gets the place in the picture that it takes.</summary>
    public RectF64 Area
    {
        get
        {
            if (Layers is null)
            {
                return TextPlace is { } place ? RectF64.FromSize(place.X, place.Y, 190, 36) : _shape.Bounds;
            }

            RectF64? all = null;
            foreach (var layer in Layers)
            {
                all = all is { } area ? RectF64.Union(area, layer.Area) : layer.Area;
            }

            return all ?? default;
        }
    }

    public void Draw(CanvasContext context)
    {
        if (Layers is not null)
        {
            Draw(Layers, context);
        }
        else if (TextPlace is { } place)
        {
            context.Text(Name, new RectF64(place, new SizeF64(PictureSize.Width - place.X, 40)), TextKind, color);
        }
        else
        {
            context.Recorder.Fill(_shape, color, context.Transform);
        }
    }

    public static void Draw(BindableList<Layer> layers, CanvasContext context)
    {
        for (var i = layers.Count - 1; i >= 0; i--)
        {
            if (!layers[i].IsHidden)
            {
                layers[i].Draw(context);
            }
        }
    }

    /// <summary>Makes the small picture of a layer: all of it, in a square with the color of the night.</summary>
    public static Canvas CreateSmall(State<Layer> layer, double side) => new Canvas
    {
        Width = side,
        Height = side,
        MinZoom = .01,
        Ground = context =>
        {
            context.Fill(context.Bounds, 3 * context.Hairline, s_night);
            layer.Value.Draw(context);
        },
    }.Zoom(() => GetZoom(layer.Value.Area, side)).Origin(() =>
    {
        var (area, half) = (layer.Value.Area, side / 2 / GetZoom(layer.Value.Area, side));
        return new PointF64(area.Center.X - half, area.Center.Y - half);
    });

    private static double GetZoom(RectF64 area, double side) => (side - 2) / Math.Max(1, Math.Max(area.Width, area.Height));

    /// <summary>A lighthouse at night, and a boat that lies above the water until somebody moves it between the waves.</summary>
    public static BindableList<Layer> CreatePicture() =>
    [
        new("Words")
        {
            Layers =
            [
                new("Harbor Nights", Color.Parse("#FFF6E3")) { TextPlace = new PointF64(118, 12), TextKind = TextKind.Title },
                new("14 to 16 August", Color.Parse("#F6C945")) { TextPlace = new PointF64(119, 50), TextKind = TextKind.LabelStrong },
            ],
        },
        new("Boat")
        {
            Layers =
            [
                new("Sail", Color.Parse("#FFF6E3"), "M274 186V108L318 180Z"),
                new("Small sail", Color.Parse("#F2A541"), "M266 184V122L236 180Z"),
                new("Mast", Color.Parse("#8C5A3C"), "M268 102H272V196H268Z"),
                new("Hull", Color.Parse("#E4572E"), "M226 192H316L300 218H244Z"),
            ],
        },
        new("Lighthouse")
        {
            Layers =
            [
                new("Roof", Color.Parse("#C8372D"), "M56 74L74 56L92 74Z"),
                new("Lamp", Color.Parse("#FFD75E"), "M62 76H86V92H62Z"),
                new("Stripes", Color.Parse("#C8372D"), "M61.4 108H86.6L88.4 126H59.6ZM57.8 144H90.2L92 162H56Z"),
                new("Tower", Color.Parse("#F7F1E5"), "M63 92H85L94 182H54Z"),
                new("Light", Color.Parse("#FFE9A030"), "M84 84L400 62V160Z"),
                new("Rock", Color.Parse("#10182E"), "M14 200C34 172 52 180 74 176S128 176 146 200Z"),
            ],
        },
        new("Water")
        {
            Layers =
            [
                new("Front wave", Color.Parse("#14607A"), "M0 206Q20 196 40 206T80 206T120 206T160 206T200 206T240 206T280 206T320 206T360 206T400 206V240H0Z"),
                new("Back wave", Color.Parse("#1F86A0"), "M0 188Q25 178 50 188T100 188T150 188T200 188T250 188T300 188T350 188T400 188V240H0Z"),
            ],
        },
        new("Sky")
        {
            IsLocked = true,
            Layers =
            [
                new("Moon", Color.Parse("#FFF1C9"), "M330 40A20 20 0 1 1 370 40A20 20 0 1 1 330 40Z"),
                new("Stars", Color.Parse("#FFFFFF"), "M24 30L26 24L28 30L34 32L28 34L26 40L24 34L18 32ZM214 92L215 88L216 92L220 93L216 94L215 98L214 94L210 93ZM94 30L95 26L96 30L100 31L96 32L95 36L94 32L90 31ZM160 110L161 106L162 110L166 111L162 112L161 116L160 112L156 111ZM384 88L385 84L386 88L390 89L386 90L385 94L384 90L380 89Z"),
                new("Hills", Color.Parse("#2F3B69"), "M0 170C60 138 118 166 180 152S320 128 400 158V240H0Z"),
                new("Night", s_night, "M0 0H400V240H0Z"),
            ],
        },
    ];
}
