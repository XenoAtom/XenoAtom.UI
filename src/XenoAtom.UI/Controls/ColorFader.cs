// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A fader of a <see cref="ColorPanel"/>. Its track shows the colors that it leads to. The panel makes it, and <see cref="Skin.GetColorFader"/> draws it.</summary>
public sealed class ColorFader : Slider
{
    // The strongest color of sRGB has a chroma of 0.323.
    private const double MostChroma = .33;

    private readonly ColorPanel _panel;

    internal ColorFader(ColorPanel panel, ColorFaderKind kind)
    {
        (_panel, Kind) = (panel, kind);
        Maximum = kind switch
        {
            ColorFaderKind.Chroma => MostChroma,
            ColorFaderKind.Hue => 360,
            _ => 1,
        };
        Format = value => kind switch
        {
            ColorFaderKind.Hue => string.Create(CultureInfo.CurrentCulture, $"{value:0}°"),
            ColorFaderKind.Alpha => string.Create(CultureInfo.CurrentCulture, $"{value:P0}"),
            _ => string.Create(CultureInfo.CurrentCulture, $"{value:0.000}"),
        };
        this.Value(new Binding<double>(this, PartAccessor.Default));
    }

    /// <summary>Gets what it changes.</summary>
    public ColorFaderKind Kind { get; }

    /// <inheritdoc/>
    private protected override double KeyStep => Kind switch
    {
        ColorFaderKind.Chroma => .005,
        ColorFaderKind.Hue => 1,
        _ => .01,
    };

    /// <inheritdoc/>
    private protected override bool CanChange => _panel.CanChange;

    /// <summary>For a renderer: gets the color to which a value leads, with the other parts as they are now.</summary>
    /// <param name="value">The value.</param>
    /// <param name="color">The color, or the nearest one that sRGB has.</param>
    /// <returns>Whether sRGB has the color itself. Otherwise the track says that the screen cannot show it.</returns>
    public bool TryGetColor(double value, out Color color)
    {
        var point = _panel.Point;
        if (Kind == ColorFaderKind.Alpha)
        {
            color = point.Color.WithAlpha(value);
            return true;
        }

        return ColorPoint.TryGetColor(
            Kind == ColorFaderKind.Lightness ? value : point.Lightness,
            Kind == ColorFaderKind.Chroma ? value : point.Chroma,
            Kind == ColorFaderKind.Hue ? value : point.Hue,
            out color);
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetColorFader(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        var strings = UIStrings.Of(this);
        semantics.Name = Kind switch
        {
            ColorFaderKind.Lightness => strings.Lightness,
            ColorFaderKind.Chroma => strings.Chroma,
            ColorFaderKind.Hue => strings.Hue,
            _ => strings.Alpha,
        };
    }

    /// <summary>Reads and writes the part of the color. The panel has the color, so a fader follows each other one.</summary>
    private sealed class PartAccessor() : BindingAccessor<double>("Value", isReadOnly: false, isCorrected: false)
    {
        public static readonly PartAccessor Default = new();

        /// <inheritdoc/>
        public override double GetValue(object owner)
        {
            var fader = (ColorFader)owner;
            var point = fader._panel.Point;
            return fader.Kind switch
            {
                ColorFaderKind.Lightness => point.Lightness,
                ColorFaderKind.Chroma => point.Chroma,
                ColorFaderKind.Hue => point.Hue,
                _ => point.Alpha,
            };
        }

        /// <inheritdoc/>
        public override void SetValue(object owner, double value)
        {
            var fader = (ColorFader)owner;
            using var untracked = Run.Untracked();
            var point = fader._panel.Point;
            fader._panel.Set(ColorPoint.At(
                fader.Kind == ColorFaderKind.Lightness ? value : point.Lightness,
                fader.Kind == ColorFaderKind.Chroma ? value : point.Chroma,
                fader.Kind == ColorFaderKind.Hue ? value : point.Hue,
                fader.Kind == ColorFaderKind.Alpha ? value : point.Alpha));
        }
    }
}
