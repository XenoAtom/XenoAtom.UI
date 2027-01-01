// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A color that somebody chooses in an area, with faders or with numbers, or writes and pastes. A <see cref="ColorPicker"/> has it behind a button.</summary>
/// <remarks>
/// <code>
/// var accent = new State&lt;Color&gt;(Color.FromSrgb(0x4B, 0xB6, 0xFF));
/// new ColorPanel(accent) { Name = "Accent" }.OnCommitted(_ =&gt; Save());
/// </code>
/// <para>
/// The faders and the numbers are those of a <see cref="ColorModel"/>. Another model never changes the color, and the numbers of the first one come back with it. A gray, black and
/// white keep the hue from before. When no screen shows a color of OKLCH, its place stays, and <see cref="Value"/> is the nearest color of sRGB.
/// </para>
/// <para>
/// The field takes <c>#4BB6FF</c>, <c>4BB6FF</c>, <c>#4BF</c>, <c>#4BB6FF80</c>, <c>rgb(75 182 255)</c>, <c>hsl(…)</c>, <c>hsv(…)</c>, <c>oklch(…)</c> and the names of CSS, also as they come from a
/// style sheet: <c>color: #4bb6ff;</c>. Ctrl+V, or Cmd+V on a Mac, takes such a text wherever the keyboard is in the panel, and Ctrl+C copies the text of the color.
/// </para>
/// <para>
/// Where the system has a pipette, a button takes a color from anywhere on the screen, see <see cref="Application.ColorSampler"/>.
/// </para>
/// </remarks>
public sealed partial class ColorPanel : Control, IPasteTarget
{
    /// <summary>The contrast from which a text of a usual size can be read, as WCAG 2.2 defines it for its level AA.</summary>
    internal const double ReadableContrast = 4.5;

    // The rows of each model, once somebody has seen them.
    private readonly ColorRows?[] _rows = new ColorRows?[4];
    private readonly ColorField _field;
    private readonly ColorPipette _pipette;
    private ColorCommands? _commands;

    // The place of the color of now as it was set last, and what it is in the other models, with a bit for each one that is known.
    private ColorPoint _point;
    private readonly ColorPoint[] _points = new ColorPoint[4];
    private int _known;

    // The hues of the last color that had one, or that somebody has chosen for a gray.
    private ColorHues _hues;

    // The last color of the app, and the one to which a press on the swatch goes back.
    private Color _start;
    private Color _before;

    // All of the color before a change that has not ended, or null.
    private State? _from;

    // The width of the longest contrast, with what it was made from.
    private (UIStrings? Strings, ThemeText Style, CultureInfo? Culture, double Black, double White) _contrastWidth;

    /// <summary>Initializes a new instance of the <see cref="ColorPanel"/> class.</summary>
    public ColorPanel()
    {
        // This is the order of Tab. The text is first, so that somebody can write or paste at once.
        AddChild(_field = new ColorField(this));
        _field.Name(() => UIStrings.Of(this).ColorText).OnCommitted(_ => CommitText());
        AddChild(FormatPart = new Button(new TextBlock(() => TextFormat == ColorTextFormat.Hex ? "Hex" : GetName(ShownModel))));
        FormatPart.OnClicked(_ => ToggleFormat());
        FormatPart.Tooltip(() => string.Format(null, UIStrings.Of(this).ShowColorAs, TextFormat == ColorTextFormat.Hex ? GetName(ShownModel) : "Hex"));
        _pipette = new ColorPipette(this);
        AddChild(PipettePart = new If(() => HasPipette, CreatePipette));
        AddChild(Area = new ColorArea(this));
        AddChild(HueStrip = new ColorFader(this).OnCommitted(_ => CommitMove()));
        AddChild(BeforePart = new ColorSwatch(this, () => Before, isBefore: true));
        AddChild(BlackText = CreateText(() => WriteContrast(isWhite: false)));
        BlackText.MaxLines = 2;
        BlackText.Wrapping(() => IsTranslucent ? TextWrapping.Wrap : TextWrapping.NoWrap);
        AddChild(WhiteText = CreateText(() => WriteContrast(isWhite: true)));
        AddChild(ModelsPart = new ComputedVisual(CreateModels));
        for (var i = 0; i < _rows.Length; i++)
        {
            var model = (ColorModel)i;
            AddChild(new If(() => ShownModel == model, () => _rows[(int)model] = new ColorRows(this, model)));
        }

        AddChild(SwatchesPart = new If(() => Swatches is { Count: > 0 }, CreateSwatches));
        this.ContextMenu(() => GetCommands().CreateMenu());
    }

    /// <summary>Initializes a new instance of the <see cref="ColorPanel"/> class.</summary>
    /// <param name="value">The color, such as a <see cref="State{T}"/>. The user writes it.</param>
    public ColorPanel(Source<Color> value) : this() => this.Value(value);

    /// <summary>
    /// Called when somebody has finished a change: the area, a fader or a key is up again, a text or a number was written, or a screen reader has set a value. It is not called for
    /// a color of the app.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? Committed;

    /// <summary>
    /// Gets or sets the color. By default black. What somebody chooses has 8 bits for each part of sRGB, so that its text says all of it. One of the app stays as it is, also
    /// when it is outside of sRGB.
    /// </summary>
    [Bindable]
    public partial Color Value { get; set; } = Color.FromSrgb(0, 0, 0);

    /// <summary>Gets or sets the model whose parts have faders and numbers. By default <see cref="ColorModel.Rgb"/>. The user changes it. One that <see cref="Models"/> lacks counts as its first one.</summary>
    [Bindable]
    public partial ColorModel Model { get; set; }

    /// <summary>Gets or sets the models from which the user can choose. By default all. With only one there is no choice.</summary>
    [Bindable]
    public partial IReadOnlyList<ColorModel> Models { get; set; } = AllModels;

    /// <summary>Gets or sets how the text of the color is written and copied. By default <see cref="ColorTextFormat.Hex"/>. The user changes it with a press on the label of the text.</summary>
    [Bindable]
    public partial ColorTextFormat TextFormat { get; set; }

    /// <summary>
    /// Gets or sets whether somebody can choose how much is seen through the color. By default <see langword="true"/>. Turn it off where a color must be opaque: then the alpha stays
    /// as the app has set it, and a text with an alpha is taken without it.
    /// </summary>
    [Bindable]
    public partial bool HasAlpha { get; set; } = true;

    /// <summary>Gets or sets colors of the app that somebody gets with one press, or <see langword="null"/> for none. The app can add the colors that were used last.</summary>
    [Bindable]
    public partial BindableList<Color>? Swatches { get; set; }

    /// <summary>
    /// Gets the contrast of black text on the color, from 1 to 21, or <see cref="double.NaN"/> while something can be seen through it. From 4.5 on it can be read, as WCAG 2.2
    /// says for its level AA.
    /// </summary>
    public double BlackTextContrast => GetContrast(isWhite: false);

    /// <summary>Gets the contrast of white text on the color, as <see cref="BlackTextContrast"/> has it for black text.</summary>
    public double WhiteTextContrast => GetContrast(isWhite: true);

    /// <summary>Gets all models.</summary>
    internal static IReadOnlyList<ColorModel> AllModels { get; } = [ColorModel.Rgb, ColorModel.Hsl, ColorModel.Hsv, ColorModel.Oklch];

    /// <summary>Gets whether something can be seen through the color.</summary>
    internal bool IsTranslucent => Value.A < 1;

    /// <summary>Gets the model that is shown.</summary>
    internal ColorModel ShownModel
    {
        get
        {
            var (model, models) = (Model, Models);
            for (var i = 0; i < models.Count; i++)
            {
                if (models[i] == model)
                {
                    return model;
                }
            }

            return models.Count > 0 ? models[0] : model;
        }
    }

    /// <summary>Gets the model of the area and of the strip for the hue.</summary>
    internal ColorModel AreaModel => ShownModel == ColorModel.Oklch ? ColorModel.Oklch : ColorModel.Hsv;

    /// <summary>Gets the place of the color in the model that is shown.</summary>
    internal ColorPoint Point => GetPoint(ShownModel);

    /// <summary>Gets the color with 8 bits for each part.</summary>
    internal ColorRgba8 Rgba
    {
        get
        {
            Read();
            return _point.Rgba;
        }
    }

    /// <summary>Gets the color from before: the last one of the app, or the one from when a <see cref="ColorPicker"/> has opened.</summary>
    internal Color Before
    {
        get
        {
            Read();
            return _before;
        }
    }

    /// <summary>Gets whether a person can change the color.</summary>
    internal bool CanChange => Bind.Value.CanWrite;

    internal ColorField Field => _field;

    internal Button FormatPart { get; }

    /// <summary>Gets the button for the pipette. It is empty where the system has none.</summary>
    internal Visual PipettePart { get; }

    internal ColorArea Area { get; }

    internal ColorFader HueStrip { get; }

    internal ColorSwatch BeforePart { get; }

    internal Visual ModelsPart { get; }

    internal Visual SwatchesPart { get; }

    /// <summary>Gets the rows of the model that is shown, once they are there.</summary>
    internal ColorRows? Rows => _rows[(int)ShownModel];

    internal TextBlock BlackText { get; }

    internal TextBlock WhiteText { get; }

    /// <summary>Gets or sets whether the system has a pipette. It can say so a moment after the panel is there.</summary>
    [Bindable]
    internal partial bool HasPipette { get; set; }

    // How often somebody has moved something.
    [Bindable]
    private partial int Moves { get; set; }

    /// <summary>Gets the visual with the rows of a model. It is empty while another one is shown.</summary>
    internal Visual GetRowsPart(ColorModel model) => Children[Children.IndexOf(ModelsPart) + 1 + (int)model];

    /// <summary>Gets the place of the color in a model. A function that reads it runs again when somebody moves a fader, also when the color stays the same.</summary>
    internal ColorPoint GetPoint(ColorModel model)
    {
        Read();
        var (index, bit) = ((int)model, 1 << (int)model);
        if ((_known & bit) == 0)
        {
            _points[index] = _point.In(model, _hues);
            _known |= bit;
        }

        return _points[index];
    }

    /// <summary>Changes the color, as somebody does. The change lasts until <see cref="CommitMove"/>, <see cref="CommitText"/> or <see cref="TakeBack"/>.</summary>
    /// <param name="point">The place of the color.</param>
    /// <param name="isExact">Whether it is this color and no other one, also when the one of the app has the same 8 bits.</param>
    internal void Set(ColorPoint point, bool isExact = false)
    {
        using var untracked = Run.Untracked();
        Read();
        var now = new State(_point, _hues, _start);
        var from = _from ??= now;
        if (!HasAlpha)
        {
            // Nobody can choose it here, so it stays as the app has set it.
            point = point.WithAlphaOf(now.Point);
        }

        if (!isExact && point.IsAt(from.GetPoint(point.Model)))
        {
            // Who goes back has changed nothing.
            FieldHelper.Clear(ref _from);
            Keep(from);
        }
        else
        {
            // Who goes back to the color of the app gets this one, and not the nearest one with 8 bits.
            var start = ColorPoint.Of(_start, point.Model, _hues);
            Keep(!isExact && point.IsAt(start) ? start : point);
        }

        Write(now);
    }

    /// <summary>Takes a color as it is, such as one of the app, as a change of its own.</summary>
    internal void Take(Color color)
    {
        if (CanChange)
        {
            Set(ColorPoint.Of(color, ColorModel.Rgb, _hues), isExact: true);
            CommitText();
        }
    }

    /// <summary>Says that the color of now is the one from before.</summary>
    internal void BeginChoice()
    {
        _before = Bind.Value.Peek();
        Moves++;
    }

    /// <summary>Gets whether the area, a fader or a number is at another place than before the change. The color can be the same one, such as for the hue of a gray.</summary>
    internal bool HasMoved
    {
        get
        {
            using var untracked = Run.Untracked();
            return HasNewColor || (_from is { } from && !(GetPoint(ShownModel).IsAt(from.GetPoint(ShownModel)) && GetPoint(AreaModel).IsAt(from.GetPoint(AreaModel))));
        }
    }

    private bool HasNewColor => _from is { } from && !Bind.Value.Peek().Equals(from.Point.Color);

    /// <summary>Tells the app that somebody has finished with the area, a fader or a number.</summary>
    internal void CommitMove() => Commit(HasMoved);

    /// <summary>Tells the app that somebody has finished with the text, or has taken a color.</summary>
    internal void CommitText() => Commit(HasNewColor);

    /// <summary>Ends a change, and all is as before it: also a color that 8 bits do not say, and a place that no screen shows.</summary>
    internal void TakeBack()
    {
        if (_from is not { } from)
        {
            return;
        }

        FieldHelper.Clear(ref _from);
        if (CanChange)
        {
            using var untracked = Run.Untracked();
            Read();
            var now = new State(_point, _hues, _start);
            Keep(from);
            Write(now);
        }
    }

    /// <summary>Reads what somebody has written.</summary>
    internal bool TryRead(string text, out ColorPoint value)
    {
        using var untracked = Run.Untracked();
        if (!ColorText.TryRead(text, out value))
        {
            return false;
        }

        var point = Point;
        if (!HasAlpha)
        {
            value = value.WithAlphaOf(point);
        }

        if (value.Model == ColorModel.Rgb && value.Rgba == point.Rgba)
        {
            // The text says less than the faders, which stay where they are.
            value = point;
        }

        return true;
    }

    /// <summary>Takes a text from a screen reader or from the clipboard, as a change of its own.</summary>
    /// <param name="text">The text.</param>
    /// <param name="isOfProgram">Whether a program does it, and no person.</param>
    /// <returns>Whether it is a color.</returns>
    internal bool TakeText(string? text, bool isOfProgram = false)
    {
        if (!CanChange || text is null || !TryRead(text, out var value))
        {
            return false;
        }

        using var act = ProgramAct.BeginIf(isOfProgram);
        Set(value);
        CommitText();
        return true;
    }

    /// <inheritdoc/>
    bool IPasteTarget.TakePasted(TextField field, string text, bool isOfProgram)
    {
        if (field is NumberBox<double> number && number.CanRead(text))
        {
            return false;
        }

        if (!ReferenceEquals(field, _field))
        {
            return TakeText(text, isOfProgram);
        }

        if (!TryRead(text, out var value))
        {
            return false;
        }

        // In the field it can be undone.
        using var act = ProgramAct.BeginIf(isOfProgram);
        _field.Replace(value);
        return true;
    }

    /// <summary>Writes the color as hex without making a string.</summary>
    internal UIText WriteHex()
    {
        Span<char> memory = stackalloc char[ColorText.HexLength];
        ReadOnlySpan<char> written = memory[..ColorText.Write(Rgba, memory)];
        var text = new UIText(ColorText.HexLength, 1);
        text.AppendFormatted(written);
        return text;
    }

    /// <summary>Gets the text of the color as it is shown.</summary>
    internal string GetText()
    {
        using var untracked = Run.Untracked();
        Span<char> text = stackalloc char[ColorText.MaxLength];
        return new string(text[..(TextFormat == ColorTextFormat.Hex ? ColorText.Write(Rgba, text) : ColorText.WriteModel(Point, text))]);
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

        double Measure(string words) => SystemWindow!.Application!.Texts.Measure(new TextParts(string.Format(culture, words, 20.8.ToString("0.0", culture)), style));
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

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        GetCommands();
        _pipette.Look();
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _commands?.Drop();
        _pipette.Leave();
        FieldHelper.Clear(ref _from);
        base.OnDetached();
    }

    private static string GetName(ColorModel model) => model switch { ColorModel.Rgb => "RGB", ColorModel.Hsl => "HSL", ColorModel.Hsv => "HSV", _ => "OKLCH" };

    private static TextBlock CreateText(TextSource source) => new(source) { Kind = TextKind.BodySmall, Wrapping = TextWrapping.NoWrap, MaxLines = 1, Trimming = TextTrimming.End };

    private ColorCommands GetCommands() => _commands ??= new ColorCommands(this, this);

    private Button CreatePipette()
        => new Button(new Icon(Icons.Eyedropper)).Name(() => UIStrings.Of(this).PickColor).Tooltip(() => UIStrings.Of(this).PickColor).IsEnabled(() => CanChange).Click(_pipette.Pick);

    private Visual? CreateModels()
    {
        var models = Models;
        if (models.Count < 2)
        {
            return null;
        }

        using var untracked = Run.Untracked();
        var control = new SegmentedControl<ColorModel>(new Binding<ColorModel>(this, ModelAccessor.Default), static model => GetName(model), [.. models]);
        return control.Name(() => UIStrings.Of(this).ColorModel);
    }

    // Two colors of the list can be the same one, so each has its number.
    private ForEach<(int Index, Color Color), int> CreateSwatches()
        => new(
            () => Swatches?.Select(static (color, index) => (index, color)) ?? [],
            static item => item.Index,
            item => new ColorSwatch(this, () => item.Value.Color, isBefore: false),
            new WrapStack { Spacing = 6, LineSpacing = 6, FocusScope = FocusScope.Group });

    private void ToggleFormat()
    {
        if (Bind.TextFormat.CanWrite)
        {
            TextFormat = TextFormat == ColorTextFormat.Hex ? ColorTextFormat.Model : ColorTextFormat.Hex;
        }
    }

    /// <summary>Takes the color of the app when it is another one. Who asks depends on the color and on each move.</summary>
    private void Read()
    {
        var (value, _) = (Value, Moves);
        if (!_point.Color.Equals(value))
        {
            _start = _before = value;
            Keep(ColorPoint.Of(value, ColorModel.Rgb, _hues));
        }
    }

    private void Keep(ColorPoint point)
    {
        var hues = point.GetHues(_hues, _point.IsGray);
        (_point, _points[(int)point.Model], _known, _hues) = (point, point, 1 << (int)point.Model, hues);
    }

    private void Keep(in State state)
    {
        (_point, _points[(int)state.Point.Model], _known) = (state.Point, state.Point, 1 << (int)state.Point.Model);
        (_hues, _start) = (state.Hues, state.Start);
    }

    /// <summary>Gives the color to the app, which can refuse it, or make another one of it.</summary>
    /// <param name="now">What was there until now.</param>
    private void Write(in State now)
    {
        Moves++;
        var color = _point.Color;
        Value = color;
        var after = Bind.Value.Peek();
        if (after.Equals(color))
        {
            return;
        }

        if (_from is { } from && after.Equals(from.Point.Color))
        {
            FieldHelper.Clear(ref _from);
            Keep(from);
        }
        else if (after.Equals(now.Point.Color))
        {
            Keep(now);
        }
        else
        {
            _start = after;
            Keep(ColorPoint.Of(after, ColorModel.Rgb, _hues));
        }
    }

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

    private void Commit(bool hasChanged)
    {
        FieldHelper.Clear(ref _from);
        if (hasChanged)
        {
            Raise(CommittedEvent);
        }
    }

    /// <summary>All of a color: its place, the hues for a gray, and the last color of the app.</summary>
    private readonly record struct State(ColorPoint Point, ColorHues Hues, Color Start)
    {
        /// <summary>Gets the place of the color in a model.</summary>
        public ColorPoint GetPoint(ColorModel model) => Point.In(model, Hues);
    }

    /// <summary>Reads the model that is shown, and writes the one of the app.</summary>
    private sealed class ModelAccessor() : BindingAccessor<ColorModel>("Model", isReadOnly: false, isCorrected: false)
    {
        public static readonly ModelAccessor Default = new();

        /// <inheritdoc/>
        public override ColorModel GetValue(object owner) => ((ColorPanel)owner).ShownModel;

        /// <inheritdoc/>
        public override void SetValue(object owner, ColorModel value)
        {
            var panel = (ColorPanel)owner;
            if (panel.Bind.Model.CanWrite)
            {
                panel.Model = value;
            }
        }
    }
}
