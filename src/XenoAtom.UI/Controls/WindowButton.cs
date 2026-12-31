// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A button of a <see cref="TitleBar"/>, which makes it: it minimizes, maximizes or closes the window.</summary>
/// <remarks>The keyboard never comes here, as in the titles of all systems: they have keys of their own for it.</remarks>
public sealed partial class WindowButton : Pressable
{
    private readonly WindowPart _part;
    private bool _wasRestoring;

    internal WindowButton(WindowPart part) => _part = part;

    /// <summary>
    /// Gets what it does: <see cref="Hosting.WindowPart.Minimize"/>, <see cref="Hosting.WindowPart.Maximize"/> or <see cref="Hosting.WindowPart.Close"/>. Windows 11 shows
    /// its layouts at the second one.
    /// </summary>
    public WindowPart Part => _part;

    /// <summary>Gets whether the window fills the display, so that the button for it brings the window back to its own size.</summary>
    public bool IsRestoring => _part == Hosting.WindowPart.Maximize && ((Window?.State ?? 0) & (WindowState.Maximized | WindowState.FullScreen)) != 0;

    /// <summary>Gets whether it is on the lower title of a window with tools, see <see cref="Window.IsTool"/>.</summary>
    public bool IsOnToolTitle => Window is { IsTool: true };

    /// <summary>Gets whether the user works with the window. The buttons of another one are quieter.</summary>
    public bool IsWindowActive => Window is { IsActive: true };

    /// <inheritdoc/>
    protected internal override bool IsFocusable => false;

    /// <inheritdoc/>
    protected internal override WindowPart? WindowPart => _part;

    /// <inheritdoc/>
    /// <remarks><see cref="IsWindowActive"/> has the bit 4. A pointer that goes along the row leaves no trail.</remarks>
    protected override int FadingStates => IsWindowActive ? 4 : 0;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetWindowButton(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        var words = UIStrings.Of(this);
        semantics.Role = Role.Button;
        semantics.Actions |= SemanticActions.Press;
        semantics.Name = _part switch
        {
            Hosting.WindowPart.Minimize => words.Minimize,
            Hosting.WindowPart.Maximize => IsRestoring ? words.Restore : words.Maximize,
            _ => words.Close,
        };
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (!IsPressed)
        {
            _wasRestoring = IsRestoring;
        }

        base.OnPointerPressed(ref e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (IsRestoring != _wasRestoring)
        {
            // The system has changed the window meanwhile, and the user did not mean the opposite.
            CancelPress();
        }

        base.OnPointerReleased(ref e);
    }

    /// <inheritdoc/>
    protected override void OnPress()
    {
        if (Window is not { } window)
        {
            return;
        }

        switch (_part)
        {
            case Hosting.WindowPart.Minimize:
                window.State = WindowState.Hidden;
                break;
            case Hosting.WindowPart.Maximize:
                window.State = IsRestoring ? WindowState.None : WindowState.Maximized;
                break;
            default:
                window.RequestClose();
                break;
        }
    }
}
