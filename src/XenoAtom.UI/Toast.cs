// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

/// <summary>Says that something has ended, and goes by itself. Nobody has to do anything.</summary>
/// <remarks>
/// <code>
/// Toast.Show(window, "3 files are in the trash", undoCommand);
/// </code>
/// It stands at the lower edge of the window for eight beats of the theme, and longer while the pointer or the keyboard is on it. F6 goes to its button. An error does not
/// belong here: it stays where it has happened.
/// </remarks>
public sealed class Toast
{
    private const int Beats = 8;

    private readonly ToastPanel _panel;
    private readonly Layer _layer;
    private UITimer? _timer;

    private Toast(ToastPanel panel, Layer layer) => (_panel, _layer) = (panel, layer);

    /// <summary>Gets whether it can be seen.</summary>
    public bool IsOpen => _panel.Window is not null;

    /// <summary>Shows a text.</summary>
    /// <param name="owner">The window, or a visual in it. The message stays when the visual goes away.</param>
    /// <param name="text">The text.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static Toast Show(Visual owner, string text) => Show(owner, text, action: null);

    /// <summary>Shows a text with a button, such as one that undoes what has ended.</summary>
    /// <param name="owner">The window, or a visual in it. The message stays when the visual goes away.</param>
    /// <param name="text">The text.</param>
    /// <param name="action">The command of the button, or <see langword="null"/>. The message closes when the button has run it.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> or <paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static Toast Show(Visual owner, string text, Command? action)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(text);
        owner.VerifyAccess();
        if (owner.Window is not { Application: not null } window)
        {
            throw new InvalidOperationException($"{owner} is not in a window.");
        }

        var isSecret = Secrets.Find(owner) is not null;
        var panel = new ToastPanel(text, action, isSecret);
        if (FindLayer(window) is { } layer)
        {
            // The newest one is next to the edge.
            ((VStack)layer.Content).Add(panel);
        }
        else
        {
            var stack = new VStack(panel) { Spacing = 8, Margin = new InsetsF64(16, 16, 16, 40) }.FocusScope(Input.FocusScope.Pane);
            layer = Layer.CreateToasts(stack);
            layer.Open(window);
        }

        if (!isSecret && !string.IsNullOrWhiteSpace(text))
        {
            window.Announce(text);
        }

        var toast = new Toast(panel, layer);
        panel.Ended = toast.Close;
        if (toast.IsOpen)
        {
            var beat = TimeSpan.FromMinutes(1 / window.Scope!.Theme.Tempo);
            toast._timer = new UITimer(beat * Beats, () => toast.OnTime(beat));
            toast._timer.Start();
            panel.Left = toast._timer.Stop;
        }

        return toast;
    }

    /// <summary>Closes the message. It does nothing when this has closed already.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close()
    {
        _timer?.Stop();
        if (!IsOpen)
        {
            return;
        }

        var stack = (VStack)_layer.Content;
        if (stack.Children.Length == 1)
        {
            _layer.Close();
        }
        else
        {
            if (_panel.IsSelfOrAround(_panel.Window!.FocusedVisual))
            {
                // It goes to where the user was, and not to the next message.
                _layer.GiveKeyboardBack();
            }

            stack.Remove(_panel);
        }
    }

    private static Layer? FindLayer(Window window)
    {
        foreach (var layer in window.Layers)
        {
            if (layer.Content is VStack { Children: [ToastPanel, ..] })
            {
                return layer;
            }
        }

        return null;
    }

    private void OnTime(TimeSpan beat)
    {
        if (_panel.Window is { } window && (_panel.IsHovered || _panel.IsSelfOrAround(window.FocusedVisual) || window.IsBehindModalLayer(_panel)))
        {
            // The user reads it, or has to answer something else first.
            _timer!.Interval = beat * (Beats / 2);
            _timer.Start();
            return;
        }

        Close();
    }
}
