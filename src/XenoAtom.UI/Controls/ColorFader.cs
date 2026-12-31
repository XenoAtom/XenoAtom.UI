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
    private readonly ColorPanel _panel;
    private readonly ColorModel _model;

    // The number of the part in its model: 3 is the alpha.
    private readonly int _part;

    /// <summary>Initializes a new instance of the <see cref="ColorFader"/> class for a part of a model.</summary>
    internal ColorFader(ColorPanel panel, ColorModel model, int part)
    {
        (_panel, _model, _part, Kind) = (panel, model, part, GetKind(model, part));
        (Maximum, Step) = (GetMaximum(Kind, model), model == ColorModel.Rgb && part < 3 ? 1 : 0);
        Format = GetText;
        this.Value(CreateBinding());
    }

    /// <summary>Initializes a new instance of the <see cref="ColorFader"/> class: the strip for the hue beside the area.</summary>
    internal ColorFader(ColorPanel panel)
    {
        (_panel, IsStrip, Kind, IsVertical, Maximum) = (panel, true, ColorFaderKind.Hue, true, 360);
        Format = GetText;
        this.Value(CreateBinding());
    }

    /// <summary>Gets what it changes.</summary>
    public ColorFaderKind Kind { get; }

    /// <summary>Gets the model whose part it changes.</summary>
    public ColorModel Model => IsStrip ? _panel.AreaModel : _model;

    /// <summary>Gets whether it is the strip for the hue beside the area. It shows each hue as a strong color, whatever the color of now is.</summary>
    public bool IsStrip { get; }

    /// <inheritdoc/>
    private protected override double KeyStep => GetKeyStep(Kind, Model);

    /// <inheritdoc/>
    private protected override bool CanChange => _panel.CanChange;

    /// <inheritdoc/>
    /// <remarks>An app that corrects the color can leave the fader where it was.</remarks>
    private protected override bool HasChanged => _panel.HasMoved;

    private int Part => IsStrip ? _panel.AreaModel == ColorModel.Oklch ? 2 : 0 : _part;

    /// <summary>For a renderer: gets the color to which a value leads, with the other parts as they are now.</summary>
    /// <param name="value">The value.</param>
    /// <param name="color">The color, or the nearest one that sRGB has.</param>
    /// <returns>Whether sRGB has the color itself. Otherwise the track says that the screen cannot show it.</returns>
    public bool TryGetColor(double value, out Color color)
    {
        if (IsStrip)
        {
            color = ColorPoint.GetVivid(Model, value);
            return true;
        }

        var point = _panel.GetPoint(_model);
        if (_part == 3)
        {
            color = point.Color.WithAlpha(value / 100);
            return true;
        }

        return ColorPoint.TryGetColor(_model, _part == 0 ? value : point.First, _part == 1 ? value : point.Second, _part == 2 ? value : point.Third, out color);
    }

    /// <summary>Gets what a part of a model is.</summary>
    internal static ColorFaderKind GetKind(ColorModel model, int part) => (model, part) switch
    {
        (_, 3) => ColorFaderKind.Alpha,
        (ColorModel.Rgb, 0) => ColorFaderKind.Red,
        (ColorModel.Rgb, 1) => ColorFaderKind.Green,
        (ColorModel.Rgb, _) => ColorFaderKind.Blue,
        (ColorModel.Oklch, 0) => ColorFaderKind.Lightness,
        (ColorModel.Oklch, 1) => ColorFaderKind.Chroma,
        (_, 0) or (ColorModel.Oklch, _) => ColorFaderKind.Hue,
        (_, 1) => ColorFaderKind.Saturation,
        (ColorModel.Hsl, _) => ColorFaderKind.Lightness,
        _ => ColorFaderKind.Brightness,
    };

    /// <summary>Gets the largest value of a part. The smallest one is always 0.</summary>
    internal static double GetMaximum(ColorFaderKind kind, ColorModel model) => kind switch
    {
        ColorFaderKind.Red or ColorFaderKind.Green or ColorFaderKind.Blue => byte.MaxValue,
        ColorFaderKind.Hue => 360,
        ColorFaderKind.Chroma => ColorPoint.MostChroma,
        ColorFaderKind.Lightness when model == ColorModel.Oklch => 1,
        _ => 100,
    };

    /// <summary>Gets how far an arrow goes.</summary>
    internal static double GetKeyStep(ColorFaderKind kind, ColorModel model) => kind switch
    {
        ColorFaderKind.Chroma => .005,
        ColorFaderKind.Lightness when model == ColorModel.Oklch => .01,
        _ => 1,
    };

    /// <summary>Gets the name of a part.</summary>
    internal static string GetName(ColorFaderKind kind, UIStrings strings) => kind switch
    {
        ColorFaderKind.Red => strings.Red,
        ColorFaderKind.Green => strings.Green,
        ColorFaderKind.Blue => strings.Blue,
        ColorFaderKind.Hue => strings.Hue,
        ColorFaderKind.Saturation => strings.Saturation,
        ColorFaderKind.Lightness => strings.Lightness,
        ColorFaderKind.Brightness => strings.Brightness,
        ColorFaderKind.Chroma => strings.Chroma,
        _ => strings.Alpha,
    };

    /// <inheritdoc/>
    /// <remarks>The hand holds it.</remarks>
    protected override int FadingStates => 0;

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
        semantics.Name = IsStrip ? strings.HueStrip : GetName(Kind, strings);
    }

    /// <inheritdoc/>
    /// <remarks>The value of a fader says less than the color.</remarks>
    private protected override void TakeBack() => _panel.TakeBack();

    private string GetText(double value) => Kind switch
    {
        ColorFaderKind.Red or ColorFaderKind.Green or ColorFaderKind.Blue => string.Create(CultureInfo.CurrentCulture, $"{value:0}"),
        ColorFaderKind.Hue => string.Create(CultureInfo.CurrentCulture, $"{value:0}°"),
        ColorFaderKind.Chroma => string.Create(CultureInfo.CurrentCulture, $"{value:0.000}"),
        ColorFaderKind.Lightness when _model == ColorModel.Oklch => string.Create(CultureInfo.CurrentCulture, $"{value:0.000}"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{value / 100:P0}"),
    };

    private Binding<double> CreateBinding() => new(this, PartAccessor.Default);

    /// <summary>Reads and writes the part of the color. The panel has the color, so a fader follows each other one.</summary>
    private sealed class PartAccessor() : BindingAccessor<double>("Value", isReadOnly: false, isCorrected: false)
    {
        public static readonly PartAccessor Default = new();

        /// <inheritdoc/>
        public override double GetValue(object owner)
        {
            var fader = (ColorFader)owner;
            return fader._panel.GetPoint(fader.Model).Get(fader.Part);
        }

        /// <inheritdoc/>
        public override void SetValue(object owner, double value)
        {
            var fader = (ColorFader)owner;
            using var untracked = Run.Untracked();
            fader._panel.Set(fader._panel.GetPoint(fader.Model).With(fader.Part, value));
        }
    }
}
