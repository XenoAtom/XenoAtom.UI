// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>A button with a color and its text. It opens a <see cref="ColorPanel"/> in which somebody chooses another one.</summary>
/// <remarks>
/// <code>
/// new ColorPicker(accent) { Name = "Accent" }
/// </code>
/// The color changes at once with each move in the panel, and <see cref="ValueCommitted"/> comes when the move has ended. Enter, Space, Up and Down open the panel, and Escape or a press
/// outside of it closes it. The color stays then: Escape takes a move back only while the hand holds the fader. Ctrl+V, or Cmd+V on a Mac, pastes a color such as <c>#4BB6FF</c>
/// also while the panel is closed, and Ctrl+C copies its text.
/// </remarks>
public sealed partial class ColorPicker : Pressable
{
    // It knows where the faders were, also while it is closed.
    private readonly ColorPanel _panel;
    private Popup? _popup;
    private ColorCommands? _commands;
    private (ThemeText Style, bool HasAlpha, double Width) _widest;

    /// <summary>Initializes a new instance of the <see cref="ColorPicker"/> class.</summary>
    public ColorPicker()
    {
        _panel = new ColorPanel(Bind.Value).HasAlpha(Bind.HasAlpha).Model(Bind.Model).Models(Bind.Models).TextFormat(Bind.TextFormat).Swatches(Bind.Swatches);
        _panel.OnValueCommitted(_ => Raise(ValueCommittedEvent));
        this.ContextMenu(() => GetCommands().CreateMenu());
        AddChild(Label = new TextBlock(() => _panel.WriteHex()) { Kind = TextKind.Numeric, Wrapping = TextWrapping.NoWrap, MaxLines = 1 });
    }

    /// <summary>Initializes a new instance of the <see cref="ColorPicker"/> class.</summary>
    /// <param name="value">The color, such as a <see cref="State{T}"/>. The user writes it.</param>
    public ColorPicker(Source<Color> value) : this() => this.Value(value);

    /// <summary>Called when somebody has finished a change, see <see cref="ColorPanel.ValueCommitted"/>.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? ValueCommitted;

    /// <summary>Gets or sets the color, as <see cref="ColorPanel.Value"/>. By default black.</summary>
    [Bindable]
    public partial Color Value { get; set; } = Color.FromSrgb(0, 0, 0);

    /// <summary>
    /// Gets or sets whether somebody can choose how much is seen through the color, as <see cref="ColorPanel.HasAlpha"/>. By default <see langword="true"/>. Turn it off where a color
    /// must be opaque.
    /// </summary>
    [Bindable]
    public partial bool HasAlpha { get; set; } = true;

    /// <summary>Gets or sets the model that the panel shows, as <see cref="ColorPanel.Model"/>. By default <see cref="ColorModel.Rgb"/>. The user changes it.</summary>
    [Bindable]
    public partial ColorModel Model { get; set; }

    /// <summary>Gets or sets the models from which the user can choose, as <see cref="ColorPanel.Models"/>. By default all.</summary>
    [Bindable]
    public partial IReadOnlyList<ColorModel> Models { get; set; } = ColorPanel.AllModels;

    /// <summary>Gets or sets how the panel writes and copies the text of the color, as <see cref="ColorPanel.TextFormat"/>. The button always shows the hex text.</summary>
    [Bindable]
    public partial ColorTextFormat TextFormat { get; set; }

    /// <summary>Gets or sets colors of the app that somebody gets with one press, as <see cref="ColorPanel.Swatches"/>. By default <see langword="null"/>.</summary>
    [Bindable]
    public partial BindableList<Color>? Swatches { get; set; }

    /// <summary>Gets whether its panel is open.</summary>
    [Bindable]
    public partial bool IsOpen { get; private set; }

    /// <summary>For a renderer: gets the visual with the text of the color.</summary>
    public Visual Label { get; }

    /// <inheritdoc/>
    protected override bool TakesEnter => true;

    /// <summary>Opens the panel. It does nothing when it is open, or while the control is disabled.</summary>
    /// <exception cref="InvalidOperationException">The control is not in a window, or this is not the UI thread.</exception>
    public void Open()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        if (IsOpen || !IsEffectivelyEnabled)
        {
            return;
        }

        if (_popup is null)
        {
            _popup = new Popup(_panel) { Kind = FloatKind.List, HasReason = () => IsEffectivelyEnabled };
            _popup.Closed += (_, _) => IsOpen = false;
        }

        _panel.BeginChoice();
        _popup.Open(this);
        IsOpen = _popup.IsOpen;
    }

    /// <summary>Closes the panel. The color stays. It does nothing when the panel is closed.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close()
    {
        VerifyAccess();
        _popup?.Close();
    }

    /// <summary>Gets how wide the text can become. So the button keeps its width, and the panel its place, while somebody changes the color.</summary>
    internal double GetWidestText(MeasureContext context)
    {
        var (style, hasAlpha) = (context.Sizes.GetText(TextKind.Numeric), HasAlpha || Value.A < 1);
        if (_widest.Style != style || _widest.HasAlpha != hasAlpha)
        {
            _widest = (style, hasAlpha, Window!.Application!.Texts.Measure(new TextParts(hasAlpha ? "#DDDDDDDD" : "#DDDDDD", style)));
        }

        return _widest.Width;
    }

    /// <inheritdoc/>
    /// <remarks>Only a button that somebody uses has the commands, and asks whether there is a pipette.</remarks>
    internal override void OnFocusGot()
    {
        GetCommands();
        ColorPipette.Prepare(Window?.Application);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _commands?.Drop();
        base.OnDetached();
    }

    /// <inheritdoc/>
    protected override void OnPress()
    {
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetColorPicker(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        var text = _panel.WriteHex();
        semantics.Role = Role.ColorPicker;
        semantics.Value = text.ToString();
        text.Dispose();
        semantics.States |= IsOpen ? SemanticStates.Expanded : SemanticStates.Collapsed;
        semantics.Actions |= IsOpen ? SemanticActions.Collapse : SemanticActions.Expand;
        if (_panel.CanChange)
        {
            semantics.Actions |= SemanticActions.SetValue;
        }
        else
        {
            semantics.States |= SemanticStates.ReadOnly;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        switch (request.Action)
        {
            case SemanticActions.Expand:
                // A panel does not stay open while its control is out of sight.
                ScrollIntoView(Motion.None);
                Open();
                return Bind.IsOpen.Peek();
            case SemanticActions.Collapse:
                Close();
                return true;
            case SemanticActions.SetValue:
                return IsEffectivelyEnabled && _panel.TakeText(request.Value);
            default:
                return base.OnAction(request);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Key is Key.Up or Key.Down && e.Modifiers is KeyModifiers.None or KeyModifiers.Alt)
        {
            e.IsHandled = true;
            if (!e.IsRepeat)
            {
                Open();
            }

            return;
        }

        base.OnKeyDown(ref e);
    }

    private ColorCommands GetCommands() => _commands ??= new ColorCommands(this, _panel);
}
