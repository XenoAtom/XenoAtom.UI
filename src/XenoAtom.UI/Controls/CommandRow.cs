// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A command in a <see cref="CommandPalette"/>. The palette makes it, and <see cref="Skin.GetCommandRow"/> draws it. When it is scrolled away it gets another command.</summary>
public sealed class CommandRow : ItemRow
{
    private readonly PaletteList _list;
    private readonly State<PaletteEntry> _entry;
    private readonly TextBlock _keys = new();

    internal CommandRow(PaletteList list, State<PaletteEntry> entry) : base(list)
    {
        (_list, _entry) = (list, entry);
        SetContent(new TextBlock(() => _entry.Value.Text).Trimming(TextTrimming.End));
        AddChild(_keys);
        this.IsEnabled(() => _entry.Value.Command.IsEnabled);
    }

    /// <summary>Gets the command.</summary>
    public Command Command => _entry.Value.Command;

    /// <summary>Gets what a user reads.</summary>
    public string Text => _entry.Value.Text;

    /// <summary>Gets the icon in front of the text, or <see langword="null"/>.</summary>
    public IconData? Icon => _entry.Value.Icon;

    /// <summary>Gets whether what the command turns on and off is on, or <see langword="null"/> when it turns nothing on.</summary>
    public bool? IsChecked => Command.IsChecked;

    /// <summary>Gets whether the command does something that cannot be undone, see <see cref="MenuItem.IsDanger"/>.</summary>
    public bool IsDanger => _entry.Value.IsDanger;

    /// <summary>Gets the visual with <see cref="Text"/>. A renderer gives it its place and draws it.</summary>
    public Visual Label => Content!;

    /// <summary>Gets the visual with the keys of the command, which is empty without any. A renderer gives it its place and draws it.</summary>
    public Visual Keys => _keys;

    internal PaletteEntry Entry => _entry.Peek();

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        var style = Window!.Application!.KeyboardStyle;
        _keys.Text(() => Command.Gesture.ToString(style, UIStrings.Of(this)));
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCommandRow(this);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Button == PointerButton.Left)
        {
            _list.Go(this);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        e.IsHandled = true;
        if (e is { Button: PointerButton.Left, IsInside: true })
        {
            _list.Choose(this);
        }
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Name = Text;
        semantics.Help = Command.Description;
        semantics.Toggle = IsChecked switch
        {
            true => SemanticToggle.On,
            false => SemanticToggle.Off,
            _ => SemanticToggle.None,
        };
    }
}
