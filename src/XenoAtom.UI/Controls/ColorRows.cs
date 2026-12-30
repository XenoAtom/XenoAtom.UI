// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>The parts of a <see cref="ColorModel"/> in a <see cref="ColorPanel"/>, one below the other: a letter, a fader and a number.</summary>
/// <remarks>All faders come before all numbers for Tab, so that somebody writes one number after the other.</remarks>
internal sealed class ColorRows : Visual
{
    // For the usual size of texts.
    private const double LetterWidth = 12;
    private const double NumberWidth = 74;
    private const double LeastFader = 48;
    private const double Gap = 8;
    private const double RowGap = 4;

    private readonly ColorPanel _panel;
    private readonly ColorModel _model;
    private readonly TextBlock[] _letters = new TextBlock[4];
    private readonly ColorFader[] _faders = new ColorFader[4];
    private readonly NumberBox<double>[] _numbers = new NumberBox<double>[4];

    public ColorRows(ColorPanel panel, ColorModel model)
    {
        (_panel, _model) = (panel, model);
        var letters = model switch { ColorModel.Rgb => "RGBA", ColorModel.Hsl => "HSLA", ColorModel.Hsv => "HSVA", _ => "LCHA" };
        for (var i = 0; i < 4; i++)
        {
            AddChild(_letters[i] = new TextBlock($"{letters[i]}") { Kind = TextKind.Overline }.Color(() => IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff));
            _faders[i] = new ColorFader(panel, model, i).OnValueCommitted(_ => panel.CommitMove());
        }

        foreach (var fader in _faders)
        {
            AddChild(fader);
        }

        for (var i = 0; i < 4; i++)
        {
            AddChild(_numbers[i] = CreateNumber(i));
        }

        _letters[3].IsVisible(() => panel.HasAlpha);
        _faders[3].IsVisible(() => panel.HasAlpha);
        _numbers[3].IsVisible(() => panel.HasAlpha);
    }

    /// <summary>Gets the faders. The last one is the one for the alpha.</summary>
    public ReadOnlySpan<ColorFader> Faders => _faders;

    /// <summary>Gets the numbers of the same parts.</summary>
    public ReadOnlySpan<NumberBox<double>> Numbers => _numbers;

    private int Count => _panel.HasAlpha ? 4 : 3;

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context)
    {
        var (letters, numbers, height) = GetSizes(context);
        var gaps = 2 * context.Round(Gap);
        var least = letters + numbers + gaps + (LeastFader * context.Sizes.TextScale);
        var all = (Count * height) + ((Count - 1) * context.Round(RowGap));
        return new SizeHints
        {
            Min = context.RoundUp(new SizeF64(least, all)),
            Natural = context.RoundUp(new SizeF64(least + (100 * context.Sizes.TextScale), all)),
            GrowX = 1,
            ShrinkX = 1,
        };
    }

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        var right = context.Bounds.Right;
        var (gap, rowGap) = (context.Round(Gap), context.Round(RowGap));
        var letters = LetterWidth * context.Sizes.TextScale;
        for (var i = 0; i < Count; i++)
        {
            letters = Math.Max(letters, context.Measure(_letters[i], LayoutConstraints.Unbounded).Natural.Width);
        }

        letters = context.Round(letters);
        var numbers = Math.Min(context.Round(NumberWidth * context.Sizes.TextScale), right);
        var height = (context.Bounds.Height - ((Count - 1) * rowGap)) / Count;
        var y = 0d;
        for (var i = 0; i < Count; i++)
        {
            var (from, to) = (Math.Min(right, letters + gap), right - numbers - gap);
            context.Arrange(_letters[i], new RectF64(0, y, Math.Min(right, letters), y + height), HorizontalAlignment.Start, VerticalAlignment.Center);
            context.Arrange(_faders[i], new RectF64(from, y, Math.Max(from, to), y + height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
            context.Arrange(_numbers[i], new RectF64(right - numbers, y, right, y + height), HorizontalAlignment.Stretch, VerticalAlignment.Center);
            y += height + rowGap;
        }
    }

    private (double Letters, double Numbers, double Height) GetSizes(MeasureContext context)
    {
        var scale = context.Sizes.TextScale;
        var (letters, numbers, height) = (LetterWidth * scale, NumberWidth * scale, 0d);
        for (var i = 0; i < Count; i++)
        {
            letters = Math.Max(letters, context.Measure(_letters[i], LayoutConstraints.Unbounded).Natural.Width);
            height = Math.Max(height, context.Measure(_faders[i], LayoutConstraints.Unbounded).Natural.Height);
            height = Math.Max(height, context.Measure(_numbers[i], new LayoutConstraints(numbers, double.PositiveInfinity)).Natural.Height);
        }

        return (context.Round(letters), context.Round(numbers), context.Round(height));
    }

    private NumberBox<double> CreateNumber(int part)
    {
        var kind = ColorFader.GetKind(_model, part);
        var isFine = _model == ColorModel.Oklch && part < 2;
        var number = new NumberBox<double>
        {
            Minimum = 0,
            Maximum = kind == ColorFaderKind.Chroma ? .4 : ColorFader.GetMaximum(kind, _model),
            Step = ColorFader.GetKeyStep(kind, _model),
            Format = isFine ? "0.000" : "0",
            Unit = kind == ColorFaderKind.Hue ? "°" : isFine || (_model == ColorModel.Rgb && part < 3) ? null : "%",
        };
        number.Name(() => ColorFader.GetName(kind, UIStrings.Of(number)));
        number.Value(new Binding<double>(this, NumberAccessor.All[part]));
        number.IsReadOnly(() => !_panel.CanChange);
        number.OnCommitted(_ => _panel.CommitMove());
        return number;
    }

    /// <summary>Reads and writes a part, as somebody does who writes.</summary>
    private sealed class NumberAccessor(int part) : BindingAccessor<double>("Value", isReadOnly: false, isCorrected: false)
    {
        public static readonly NumberAccessor[] All = [new(0), new(1), new(2), new(3)];

        /// <inheritdoc/>
        public override double GetValue(object owner)
        {
            var rows = (ColorRows)owner;
            return rows._panel.GetPoint(rows._model).Get(part);
        }

        /// <inheritdoc/>
        public override void SetValue(object owner, double value)
        {
            var rows = (ColorRows)owner;
            using var untracked = Run.Untracked();
            var point = rows._panel.GetPoint(rows._model);
            if (point.Get(part) != value)
            {
                rows._panel.Set(point.With(part, value));
            }
        }
    }
}
