// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The places of a gauge and how it moves, the same in each skin.</summary>
internal static class GaugeShape
{
    /// <summary>From this diameter on there is room for the lines of the limits, and the arc has marks. A smaller one is only an arc.</summary>
    public const double Detailed = 44;

    /// <summary>The room outside of the arc for the lines of the limits, in a gauge with details.</summary>
    public const double Outside = 5;

    /// <summary>The length of a mark of the scale, with the space before it.</summary>
    public const double MarkRoom = 7;

    private const double NaturalDiameter = 112;
    private const double LeastDiameter = 16;

    // Of the radius: how far above its center a flat one ends.
    private const double FlatFloor = .25;

    // How thick the arc is, of its diameter.
    private const double MarkPart = .1;
    private const double BandPart = .055;

    // The parts that move: the light, the mark at its end, the same for a value below the start of the light, and what turns.
    private const int LightPart = 1;
    private const int EndPart = 2;
    private const int LowPart = 3;
    private const int TurnPart = 4;

    /// <summary>Gets where the arc begins, and how far it goes.</summary>
    private static (double Start, double Sweep) GetArc(Gauge control) => control.Arc switch
    {
        GaugeArc.Half => (Math.PI, Math.PI),
        GaugeArc.Flat => (-.75 * Math.PI, .5 * Math.PI),
        GaugeArc.Ring => (-.5 * Math.PI, Math.Tau),
        GaugeArc.FromTop => (-.5 * Math.PI, 1.5 * Math.PI),
        _ => (.75 * Math.PI, 1.5 * Math.PI),
    };

    /// <summary>Gets the rectangle around the arc and its needle for a radius of 1, measured from the center.</summary>
    private static RectF64 GetExtent(Gauge control)
    {
        var (half, room) = (Math.Sqrt(.5), control.Kind == GaugeKind.Band ? .05 : 0);
        return control.Arc switch
        {
            GaugeArc.Half => new RectF64(-1, -1, 1, control.Kind == GaugeKind.Needle ? .12 : room),
            GaugeArc.Flat => new RectF64(-half - room, -1, half + room, -FlatFloor),
            GaugeArc.Ring or GaugeArc.FromTop => new RectF64(-1, -1, 1, 1),
            _ => new RectF64(-1, -1, 1, half + room),
        };
    }

    /// <summary>Gets the room that the numbers of a needle need around its arc.</summary>
    private static InsetsF64 GetLabelInsets(Gauge control)
    {
        var room = GaugeText.GetLabelRoom(control.Scope!.Sizes);

        // The first and the last number of a flat one stand at its corners, half beside the arc and half above it. A number is wider than high.
        var side = control.Arc == GaugeArc.Flat ? .9 * room : room + 3;
        return new InsetsF64(side, room, side, control.Arc switch
        {
            GaugeArc.Half or GaugeArc.Flat => 0,
            GaugeArc.Ring or GaugeArc.FromTop => room,
            _ => room * Math.Sqrt(.5),
        });
    }

    public static SizeHints Measure(Gauge control, MeasureContext context)
    {
        if (control.Kind == GaugeKind.Needle && control.HasScale)
        {
            var insets = GetLabelInsets(control);
            var diameter = GetDiameter(control, context, new SizeF64(insets.Left + insets.Right, insets.Top + insets.Bottom));
            if (diameter >= Detailed && GaugeText.HasLabels(control, CreatePlace(control, default, diameter / 2)))
            {
                return CreateHints(control, context, diameter, new SizeF64(insets.Left + insets.Right, insets.Top + insets.Bottom));
            }
        }

        return CreateHints(control, context, GetDiameter(control, context, default), default);
    }

    private static SizeHints CreateHints(Gauge control, MeasureContext context, double diameter, SizeF64 around)
    {
        var extent = GetExtent(control);
        return new SizeHints(context.RoundUp(GetSize(extent, diameter, around))) { Min = context.RoundUp(GetSize(extent, LeastDiameter, default)), ShrinkX = 1, ShrinkY = 1 };

        static SizeF64 GetSize(RectF64 extent, double diameter, SizeF64 around) => new((diameter / 2 * extent.Width) + around.Width, (diameter / 2 * extent.Height) + around.Height);
    }

    /// <summary>Gets the diameter that the gauge would like to have, with some room around it.</summary>
    private static double GetDiameter(Gauge control, MeasureContext context, SizeF64 around)
    {
        var extent = GetExtent(control);
        var diameter = NaturalDiameter * context.Sizes.TextScale;
        if (control.Content is { } content)
        {
            var size = context.Measure(content, LayoutConstraints.Unbounded).Natural;
            diameter = Math.Max(diameter, GetAround(control, content is Gauge inner ? size.Width / GetExtent(inner).Width : GetReach(control, size)));
        }

        // A width alone says the height too, and the other way around.
        var (width, height) = (context.MinSize.Width, context.MinSize.Height);
        diameter = width > 0 || height > 0 ? Math.Max((width - around.Width) / extent.Width, (height - around.Height) / extent.Height) * 2 : diameter;
        var most = Math.Min((context.Constraints.MaxWidth - around.Width) / extent.Width, (context.Constraints.MaxHeight - around.Height) / extent.Height) * 2;
        return Math.Max(LeastDiameter, Math.Min(diameter, most));
    }

    public static void Arrange(Gauge control, ArrangeContext context, in ArcPlace place)
    {
        if (control.Content is not { } content)
        {
            return;
        }

        var center = place.Center;
        if (content is Gauge inner)
        {
            // Both have the same center. A ring must not reach out below an arc that is open there.
            var (extent, bounds) = (GetExtent(inner), context.Bounds);
            var radius = Math.Min(GetFree(control, place), (center.Y - bounds.Top) / -extent.Top);
            radius = Math.Max(0, extent.Bottom > 0 ? Math.Min(radius, (bounds.Bottom - center.Y) / extent.Bottom) : radius);
            context.Arrange(
                content,
                new RectF64(center.X + (radius * extent.Left), center.Y + (radius * extent.Top), center.X + (radius * extent.Right), center.Y + (radius * extent.Bottom)),
                HorizontalAlignment.Stretch,
                VerticalAlignment.Stretch);
            return;
        }

        // The largest place of the shape that the content has.
        var size = context.Measure(content, LayoutConstraints.Unbounded).Natural;
        var room = GetRoom(control, place);
        context.Arrange(content, room.Place(size), HorizontalAlignment.Center, room.Stands ? VerticalAlignment.Bottom : VerticalAlignment.Center);
    }

    /// <summary>Gets where the arc is: in the middle of the control, as large as it fits.</summary>
    /// <remarks>The numbers of a needle are outside of its arc, so that the needle never lies on the one that it points to.</remarks>
    public static ArcPlace GetPlace(Gauge control, RectF64 bounds)
    {
        ArcPlace place;
        if (control.Kind == GaugeKind.Needle && control.HasScale)
        {
            var insets = GetLabelInsets(control);
            var inner = new RectF64(bounds.Left + insets.Left, bounds.Top + insets.Top, bounds.Right - insets.Right, bounds.Bottom - insets.Bottom);
            if (inner.Width > 0 && inner.Height > 0 && HasDetails(place = Fit(control, inner)) && GaugeText.HasLabels(control, place))
            {
                return place with { LabelRoom = GaugeText.GetLabelRoom(control.Scope!.Sizes) };
            }

            return Fit(control, bounds);
        }

        place = Fit(control, bounds);
        return HasDetails(place) && GaugeText.HasLabels(control, place) ? place with { LabelRoom = GaugeText.GetLabelRoom(control.Scope!.Sizes) } : place;
    }

    private static ArcPlace Fit(Gauge control, RectF64 bounds)
    {
        var extent = GetExtent(control);
        var whole = Math.Max(0, Math.Min(bounds.Width / extent.Width, bounds.Height / extent.Height));
        return CreatePlace(control, new PointF64(bounds.Center.X, bounds.Center.Y - (whole * (extent.Top + extent.Bottom) / 2)), whole);
    }

    /// <summary>Creates the place of an arc.</summary>
    /// <param name="control">The gauge.</param>
    /// <param name="center">Its center.</param>
    /// <param name="whole">The radius with the lines outside of the arc.</param>
    private static ArcPlace CreatePlace(Gauge control, PointF64 center, double whole)
    {
        var radius = Math.Max(0, whole - GetOutside(control, 2 * whole));
        var (start, sweep) = GetArc(control);
        return new ArcPlace(center, radius, Math.Min(radius, GetThickness(control, 2 * whole)), start, sweep) { HasDetails = 2 * whole >= Detailed };
    }

    /// <summary>Gets whether there is room for more than the arc.</summary>
    public static bool HasDetails(in ArcPlace place) => place.HasDetails;

    /// <summary>Gets the place in the middle for the number or a content.</summary>
    public static GaugeRoom GetRoom(Gauge control, in ArcPlace place)
    {
        var (center, free) = (place.Center, GetFree(control, place));
        if (control.Kind == GaugeKind.Needle)
        {
            // Below the needle, or in the lower corner of a flat one, where the needle never is. In a half it goes over it, as on the face of an instrument.
            return control.Arc == GaugeArc.Half ? new GaugeRoom(new PointF64(center.X, center.Y - (.5 * free)), .24 * free, 0, Stands: false)
                : control.Arc == GaugeArc.Flat ? new GaugeRoom(new PointF64(center.X - (.52 * place.Radius), center.Y - (.33 * place.Radius)), .2 * free, 0, Stands: false)
                : control.ShowsName && control.Arc == GaugeArc.ThreeQuarters
                    ? new GaugeRoom(new PointF64(center.X, center.Y + (.42 * free)), .3 * free, 0, Stands: false)
                    : new GaugeRoom(new PointF64(center.X, center.Y + (.56 * free)), .4 * free, 0, Stands: false);
        }

        return control.Arc switch
        {
            GaugeArc.Half => new GaugeRoom(center, free, 0, Stands: true),
            GaugeArc.Flat => new GaugeRoom(center, free, place.Radius * (FlatFloor + .02), Stands: true),
            _ => new GaugeRoom(center, free, 0, Stands: false),
        };
    }

    /// <summary>Lets only the part of the arc up to the value be seen of what is drawn in it.</summary>
    /// <param name="control">The gauge.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arc.</param>
    /// <param name="isLow">Whether it is the part from the value up to the start of the light, for a value below it.</param>
    public static PartScope Light(Gauge control, DrawContext context, in ArcPlace place, bool isLow = false)
    {
        var (hasStart, value) = (LevelShape.TryGetStart(control, out var start), place.GetAngle(control.Fraction));

        // The sides of the arc are smooth, and the light must not make them darker.
        var from = place.GetAngle(start) - (hasStart || place.IsRing ? 0 : 1 / Math.Max(1, place.InnerRadius));
        return isLow
            ? context.Sweeping(LowPart, place.Center, GetReach(place), value, from, Motion.Eighth)
            : context.Sweeping(LightPart, place.Center, GetReach(place), from, value, Motion.Eighth);
    }

    /// <summary>Lets a whole ring that is drawn in it be only the mark at the value.</summary>
    /// <param name="control">The gauge.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the arc.</param>
    /// <param name="width">The width of the mark in the middle of the arc.</param>
    public static PartScope Point(Gauge control, DrawContext context, in ArcPlace place, double width)
    {
        var (from, to) = GetSides(place, control.Fraction, width);
        return context.Sweeping(EndPart, place.Center, GetReach(place), from, to, Motion.Eighth);
    }

    /// <summary>Turns what is drawn at the right side, so that it is at the value.</summary>
    public static PartScope Turn(Gauge control, DrawContext context, in ArcPlace place)
        => context.Turning(TurnPart, place.Center, Math.Max(1, place.Radius), place.GetAngle(control.Fraction), Motion.Eighth);

    /// <summary>Lets a whole ring that is drawn in it be only the mark at the highest value.</summary>
    /// <returns>Whether there is a highest value. Otherwise there is no scope.</returns>
    public static bool TryHoldPeak(Gauge control, DrawContext context, in ArcPlace place, double width, out PartScope scope)
    {
        var peaks = control.GetPeaks();
        if (peaks.IsEmpty)
        {
            scope = default;
            return false;
        }

        Span<WayPoint> way = stackalloc WayPoint[(2 * peaks.Length) - 1];
        for (var i = 0; i < peaks.Length; i++)
        {
            var (from, to) = GetSides(place, control.GetFraction(peaks[i].Value), width);
            LevelShape.AddPeak(way, peaks, i, new PointF64(from, to));
        }

        scope = context.Sweeping(place.Center, GetReach(place), way);
        return true;
    }

    /// <summary>Gets the radius of the place in the middle, inside of the arc and its scale.</summary>
    private static double GetFree(Gauge control, in ArcPlace place)
        => Math.Max(0, place.InnerRadius - (control.HasScale && HasDetails(place) ? MarkRoom : 0) - (control.Kind == GaugeKind.Needle ? 0 : place.LabelRoom) - (HasDetails(place) ? 4 : 1));

    /// <summary>Gets the sides of a mark. It stays within the arc, as the line of a meter does.</summary>
    private static (double From, double To) GetSides(in ArcPlace place, double fraction, double width)
    {
        var angle = width / Math.Max(1, place.Radius - (place.Thickness / 2));
        var from = place.IsRing ? place.GetAngle(fraction) - (angle / 2) : place.Start + (fraction * (place.Sweep - angle));
        return (from, from + angle);
    }

    /// <summary>Gets a radius around all that is drawn.</summary>
    private static double GetReach(in ArcPlace place) => place.Radius + Outside + 12;

    private static double GetOutside(Gauge control, double diameter)
        => diameter < Detailed ? 0
            : !double.IsNaN(control.CautionFrom) || !double.IsNaN(control.FaultFrom) || !double.IsNaN(control.Target) || control.Colors is { IsBlend: false } ? Outside
            : 1;

    private static double GetThickness(Gauge control, double diameter)
    {
        // Rings in each other are equally thick, so an inner one asks how large the outer one is.
        const double Between = 5;
        for (var outer = control.Parent as Gauge; outer is not null && diameter >= Detailed; outer = outer.Parent as Gauge)
        {
            diameter = (diameter + (2 * Between)) / (1 - (2 * (outer.Kind == GaugeKind.Marks ? MarkPart : BandPart)));
        }

        return GetOwnThickness(control, diameter);
    }

    private static double GetOwnThickness(Gauge control, double diameter) => (control.Kind, diameter < Detailed) switch
    {
        (GaugeKind.Needle, true) => Math.Max(2, diameter * .1),
        (_, true) => Math.Max(3, diameter * .17),
        (GaugeKind.Band, _) => Math.Clamp(diameter * BandPart, 4, 14),
        (GaugeKind.Needle, _) => Math.Clamp(diameter * .035, 3, 8),
        _ => Math.Clamp(diameter * MarkPart, 5, 26),
    };

    /// <summary>Gets the radius of the free place that a content needs.</summary>
    private static double GetReach(Gauge control, SizeF64 size) => (control.Kind, control.Arc) switch
    {
        (GaugeKind.Needle, GaugeArc.Half or GaugeArc.Flat) => double.Hypot(size.Width, size.Height) / 2 / .24,
        (GaugeKind.Needle, _) => double.Hypot(size.Width, size.Height) / 2 / .4,
        (_, GaugeArc.Half) => double.Hypot(size.Width / 2, size.Height),

        // The content stands above the center, so it needs a little more.
        (_, GaugeArc.Flat) => double.Hypot(size.Width / 2, size.Height) * 1.5,
        _ => double.Hypot(size.Width, size.Height) / 2,
    };

    /// <summary>Gets the diameter around a free place in the middle.</summary>
    private static double GetAround(Gauge control, double radius)
    {
        // The thickness has a least and a largest one, so there is no formula for it. Each step brings it a tenth of the rest nearer.
        var diameter = 2 * radius;
        var scale = !control.HasScale ? 0 : control.Kind == GaugeKind.Needle ? MarkRoom : MarkRoom + GaugeText.GetLabelRoom(control.Scope!.Sizes);
        for (var i = 0; i < 24; i++)
        {
            var outside = GetOutside(control, diameter) + GetThickness(control, diameter) + (diameter < Detailed ? 1 : 4 + scale);
            diameter = 2 * (radius + outside);
        }

        return diameter;
    }
}

/// <summary>A round place for a text or a content.</summary>
/// <param name="Center">Its center.</param>
/// <param name="Radius">Its radius.</param>
/// <param name="Floor">How far above the center something stands that <paramref name="Stands"/>.</param>
/// <param name="Stands">Whether there is only the upper half.</param>
internal readonly record struct GaugeRoom(PointF64 Center, double Radius, double Floor, bool Stands)
{
    /// <summary>Gets how much larger something can be, so that its corners are in the place.</summary>
    public double GetScale(double width, double height)
    {
        var (across, up) = (width / 2, Stands ? height : height / 2);
        var square = (across * across) + (up * up);
        if (!(square > 0))
        {
            return 1;
        }

        // The corner is at (s * across, floor + s * up), and as far from the center as the radius is.
        var floor = Stands ? Floor : 0;
        var middle = floor * up;
        var rest = (middle * middle) - (square * ((floor * floor) - (Radius * Radius)));
        return rest > 0 ? Math.Max(0, (Math.Sqrt(rest) - middle) / square) : 0;
    }

    /// <summary>Gets the largest rectangle of a shape. It is never narrower than the shape itself, so that no text gets a second line.</summary>
    public RectF64 Place(SizeF64 size)
    {
        var scale = GetScale(size.Width, size.Height);
        var (width, height) = (Math.Max(size.Width, size.Width * scale), Math.Max(size.Height, size.Height * scale));
        return RectF64.FromSize(Center.X - (width / 2), Stands ? Center.Y - Floor - height : Center.Y - (height / 2), width, height);
    }
}
