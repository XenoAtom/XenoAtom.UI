// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A color that somebody chooses with faders for its lightness, chroma and hue, or writes. A <see cref="ColorPicker"/> has it behind a button.</summary>
/// <remarks>
/// <code>
/// var accent = new State&lt;Color&gt;(Color.FromSrgb(0x4B, 0xB6, 0xFF));
/// new ColorPanel(accent) { Name = "Accent" }.OnValueCommitted(_ =&gt; Save());
/// </code>
/// <para>
/// The faders stay where somebody has put them. When no screen shows this color, their tracks have lines there, and <see cref="Value"/> is the nearest color of sRGB.
/// A gray keeps the hue from before. A color of the app moves the faders to its place.
/// </para>
/// <para>
/// The field takes <c>#4BB6FF</c>, <c>#4BF</c>, <c>#4BB6FF80</c>, <c>rgb(75 182 255)</c>, <c>oklch(0.75 0.15 242)</c> and the names of CSS. Below it stands how well black and
/// white text can be read on the color.
/// </para>
/// </remarks>
public sealed partial class ColorPanel : Control
{
    /// <summary>The contrast from which a text of a usual size can be read, as WCAG 2.2 defines it for its level AA.</summary>
    internal const double ReadableContrast = 4.5;

    // The faders of all kinds have the same order here and in the enumeration.
    private readonly ColorFader[] _faders = new ColorFader[4];
    private readonly TextBlock[] _labels = new TextBlock[4];
    private readonly TextBlock[] _values = new TextBlock[4];
    private readonly ColorField _field;

    // The place of the color, and the last one that came from the app. They are the value of now only while they have its color.
    private ColorPoint _point;
    private ColorPoint _start;

    // Whether the text has changed the color since it was committed, and whether a fader has.
    private bool _isWritten;
    private bool _isMoved;

    // The width of the longest contrast, with what it was made from.
    private (UIStrings? Strings, ThemeText Style, CultureInfo? Culture, double Black, double White) _contrastWidth;

    /// <summary>Initializes a new instance of the <see cref="ColorPanel"/> class.</summary>
    public ColorPanel()
    {
        AddChild(_field = new ColorField(this));
        _field.Name(() => UIStrings.Of(this).ColorText).OnCommitted(_ => Commit(ref _isWritten));
        AddChild(BlackText = CreateText(TextKind.BodySmall, () => WriteContrast(isWhite: false)));
        AddChild(WhiteText = CreateText(TextKind.BodySmall, () => WriteContrast(isWhite: true)));
        for (var i = 0; i < _faders.Length; i++)
        {
            var kind = (ColorFaderKind)i;
            _labels[i] = new TextBlock(kind switch { ColorFaderKind.Lightness => "L", ColorFaderKind.Chroma => "C", ColorFaderKind.Hue => "H", _ => "A" }) { Kind = TextKind.Overline, Color = ThemeColor.InkFaint };
            _faders[i] = new ColorFader(this, kind).OnValueCommitted(_ => Commit(ref _isMoved));
            _values[i] = CreateText(TextKind.Numeric, kind switch
            {
                ColorFaderKind.Lightness => () => $"{Point.Lightness:0.000}",
                ColorFaderKind.Chroma => () => $"{Point.Chroma:0.000}",
                ColorFaderKind.Hue => () => $"{Point.Hue:0}°",
                _ => () => $"{Point.Alpha:P0}",
            });
            AddChild(_labels[i]);
            AddChild(_faders[i]);
            AddChild(_values[i]);
            if (kind == ColorFaderKind.Alpha)
            {
                _labels[i].IsVisible(() => HasAlpha);
                _faders[i].IsVisible(() => HasAlpha);
                _values[i].IsVisible(() => HasAlpha);
            }
        }
    }

    /// <summary>Initializes a new instance of the <see cref="ColorPanel"/> class.</summary>
    /// <param name="value">The color, such as a <see cref="State{T}"/>. The user writes it.</param>
    public ColorPanel(Source<Color> value) : this() => this.Value(value);

    /// <summary>
    /// Called when somebody has finished a change: a fader is up again, a text was written, or a screen reader has set a value. It is not called for a color of the app.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? ValueCommitted;

    /// <summary>
    /// Gets or sets the color. By default black. What somebody chooses has 8 bits for each part of sRGB, so that its text says all of it. One of the app stays as it is, also
    /// when it is outside of sRGB.
    /// </summary>
    [Bindable]
    public partial Color Value { get; set; } = Color.FromSrgb(0, 0, 0);

    /// <summary>Gets or sets whether somebody can choose how much is seen through the color. By default <see langword="false"/>: the alpha stays as the app has set it.</summary>
    [Bindable]
    public partial bool HasAlpha { get; set; }

    /// <summary>
    /// Gets the contrast of black text on the color, from 1 to 21, or <see cref="double.NaN"/> while something can be seen through it. From 4.5 on it can be read, as WCAG 2.2
    /// says for its level AA.
    /// </summary>
    public double BlackTextContrast => GetContrast(isWhite: false);

    /// <summary>Gets the contrast of white text on the color, as <see cref="BlackTextContrast"/> has it for black text.</summary>
    public double WhiteTextContrast => GetContrast(isWhite: true);

    /// <summary>Gets whether something can be seen through the color.</summary>
    internal bool IsTranslucent => Value.A < 1;

    /// <summary>Gets the place of the color. A function that reads it runs again when somebody moves a fader, also when the color stays the same.</summary>
    internal ColorPoint Point
    {
        get
        {
            // Both are read each time, so that who asks depends on both.
            var (value, _) = (Value, Moves);
            if (!_point.Color.Equals(value))
            {
                // It comes from the app.
                _start = _point = ColorPoint.Of(value, _point.Hue);
            }

            return _point;
        }
    }

    /// <summary>Gets whether a person can change the color.</summary>
    internal bool CanChange => ((Binding)Bind.Value).CanBeWritten();

    internal ColorField Field => _field;

    internal ReadOnlySpan<ColorFader> Faders => _faders.AsSpan(0, HasAlpha ? 4 : 3);

    internal ReadOnlySpan<TextBlock> Labels => _labels;

    internal ReadOnlySpan<TextBlock> Values => _values;

    internal TextBlock BlackText { get; }

    internal TextBlock WhiteText { get; }

    // How often somebody has moved a fader.
    [Bindable]
    private partial int Moves { get; set; }

    /// <summary>Changes the color, as somebody does.</summary>
    internal void Set(ColorPoint point, bool isWritten = false)
    {
        // Who goes back to the color of the app gets this one, and not the nearest one with 8 bits.
        _point = point.IsAt(_start) ? _start : point;
        Moves++;
        var (before, color) = (Bind.Value.Peek(), _point.Color);
        Value = color;

        // The app can refuse it. A fader can move without another color, such as the hue of a gray.
        var after = Bind.Value.Peek();
        _isWritten |= isWritten && !after.Equals(before);
        _isMoved |= !isWritten && (after.Equals(color) || !after.Equals(before));
    }

    /// <summary>Reads what somebody has written.</summary>
    internal bool TryRead(string text, out ColorPoint value)
    {
        using var untracked = Run.Untracked();
        var point = Point;
        if (!ColorText.TryRead(text, point.Hue, out value) || (value.Alpha < 1 && value.Alpha != point.Alpha && value.Rgba.A != point.Rgba.A && !HasAlpha))
        {
            return false;
        }

        if (!HasAlpha && value.Alpha != point.Alpha)
        {
            // Nobody can choose it here, so it stays as the app has set it.
            value = value with { Alpha = point.Alpha, Color = (ColorRgba8)value.Color.WithAlpha(point.Alpha) };
        }

        if (value.Rgba == point.Rgba && !text.Contains('('))
        {
            // The text says less than the faders, which stay where they are.
            value = point;
        }

        return true;
    }

    /// <summary>Takes a text from a screen reader, as a change of its own.</summary>
    internal bool TakeText(string? text)
    {
        if (!CanChange || text is null || !TryRead(text, out var value))
        {
            return false;
        }

        Set(value, isWritten: true);
        Commit(ref _isWritten);
        return true;
    }

    /// <summary>Writes the color without making a string.</summary>
    internal UIText WriteText()
    {
        Span<char> memory = stackalloc char[ColorText.MaxLength];
        ReadOnlySpan<char> written = memory[..ColorText.Write(Point.Rgba, memory)];
        var text = new UIText(ColorText.MaxLength, 1);
        text.AppendFormatted(written);
        return text;
    }

    /// <summary>Gets how wide the two contrasts can become. So nothing moves while they change.</summary>
    internal (double Black, double White) GetContrastWidth(MeasureContext context)
    {
        var (strings, style, culture) = (UIStrings.Of(this), context.Sizes.GetText(TextKind.BodySmall), CultureInfo.CurrentCulture);
        if (!ReferenceEquals(_contrastWidth.Strings, strings) || _contrastWidth.Style != style || !ReferenceEquals(_contrastWidth.Culture, culture))
        {
            _contrastWidth = (strings, style, culture, Measure(strings.BlackTextContrast), Measure(strings.WhiteTextContrast));
        }

        return (_contrastWidth.Black, _contrastWidth.White);

        double Measure(string words) => Window!.Application!.Texts.Measure(new TextParts(string.Format(culture, words, 20.8.ToString("0.0", culture)), style));
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetColorPanel(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Group;
        semantics.Help = IsTranslucent ? null : UIStrings.Of(this).GetReadableText(BlackTextContrast >= ReadableContrast, WhiteTextContrast >= ReadableContrast);
    }

    private static TextBlock CreateText(TextKind kind, TextSource source) => new(source) { Kind = kind, Wrapping = TextWrapping.NoWrap, MaxLines = 1, Trimming = TextTrimming.End };

    private double GetContrast(bool isWhite)
    {
        var value = Value;
        if (value.A < 1)
        {
            return double.NaN;
        }

        // What the text says is what counts, so it is rounded down: 4.49 is not 4.5.
        var light = isWhite ? (byte)255 : (byte)0;
        return Math.Floor((ThemeColors.GetContrast(Color.FromSrgb(light, light, light), (ColorRgba8)value) * 10) + 1e-6) / 10;
    }

    private UIText WriteContrast(bool isWhite)
    {
        var strings = UIStrings.Of(this);
        return IsTranslucent ? isWhite ? "" : strings.ContrastDepends : UIText.Fill(isWhite ? strings.WhiteTextContrast : strings.BlackTextContrast, GetContrast(isWhite), "0.0");
    }

    private void Commit(ref bool hasChanged)
    {
        if (hasChanged)
        {
            hasChanged = false;
            Raise(ValueCommittedEvent);
        }
    }
}
