// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Inspector.Views;

/// <summary>A place with a tint of a color. The text on it keeps the color of a text, so it can be read on each tint.</summary>
internal sealed partial class Tinted : Visual
{
    public const double Faint = .07;
    public const double Quiet = .12;
    public const double Strong = .20;

    /// <summary>A corner that makes a chip of a line of text.</summary>
    public const double Pill = 100;

    public Tinted(Visual content, ThemeColor color, double strength = Quiet)
    {
        (Color, Strength) = (color, strength);
        AddChild(content);
    }

    [Bindable(Kind = PropertyKind.Picture)]
    public partial ThemeColor Color { get; set; }

    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Strength { get; set; }

    [Bindable(Kind = PropertyKind.Picture)]
    public partial double Radius { get; set; } = 6;

    [Bindable(Kind = PropertyKind.Content)]
    public partial InsetsF64 Padding { get; set; }

    /// <summary>Creates a small sign with a dot or an icon in a color and a word.</summary>
    /// <param name="color">The color.</param>
    /// <param name="text">The word.</param>
    /// <param name="icon">The icon, or <see langword="null"/> for a dot.</param>
    public static Tinted CreateChip(ThemeColor color, Func<string> text, IconData? icon = null) => new(
        new HStack(
            icon is null ? new Swatch(color) { VerticalAlignment = VerticalAlignment.Center } : new Icon(icon) { Color = color, VerticalAlignment = VerticalAlignment.Center },
            new TextBlock(() => text()) { Kind = TextKind.BodySmall, Color = ThemeColor.Ink, Wrapping = Drawing.Text.TextWrapping.NoWrap }) { Spacing = 5 }, color, Strong)
    { Radius = Pill, Padding = new InsetsF64(8, 2), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Gets the tint. On a dark plate a color is seen earlier than on a light one.</summary>
    public static Color Get(in DrawContext context, ThemeColor color, double strength) => context.GetColor(color).WithAlpha(context.Theme.Mode == ThemeMode.Dark ? strength * .45 : strength * 1.2);

    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var padding = context.Round(Padding);
        return context.Measure(Children[0], context.Constraints.Deflate(padding)).Inflate(padding);
    }

    protected override void OnArrange(ArrangeContext context)
        => context.Arrange(Children[0], context.Bounds.Deflate(context.Round(Padding)), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

    protected override void OnRender(DrawContext context)
    {
        var bounds = context.Bounds;
        context.Fill(bounds, Math.Min(Radius, Math.Min(bounds.Width, bounds.Height) / 2), Get(context, Color, Strength));
        context.Draw(Children[0]);
    }
}

/// <summary>A dot in a color, beside the word that says the same.</summary>
internal sealed class Swatch(ThemeColor? color) : Visual
{
    protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(8, 8));

    protected override void OnRender(DrawContext context)
    {
        if (color is { } fill)
        {
            context.Fill(context.Bounds, 2.5, fill);
        }
    }
}
