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
/// It stands in the lower corner of the window for four seconds, and longer while the pointer or the keyboard is on it. F6 goes to its button. The three newest
/// messages are shown, and older ones wait for their place. An error does not belong here: it stays where it has happened.
/// </remarks>
public sealed class Toast
{
    // The time to read it. It is no motion, so the speed of these does not count.
    private static readonly TimeSpan s_time = TimeSpan.FromSeconds(4);

    private readonly ToastPanel _panel;
    private readonly Layer _layer;
    private readonly UITimer _timer;
    private bool _isSeen;

    private Toast(ToastPanel panel, Layer layer)
    {
        (_panel, _layer) = (panel, layer);
        _timer = new UITimer(s_time, OnTime);
    }

    /// <summary>Gets whether it can be seen.</summary>
    public bool IsOpen => _panel.SystemWindow is not null;

    /// <summary>
    /// Gets or sets whether it stays until <see cref="Close"/>, such as for a copy that is at work. When this ends, the message has its four seconds again. By default
    /// <see langword="false"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool StaysOpen
    {
        get;
        set
        {
            _panel.VerifyAccess();
            if (field == value)
            {
                return;
            }

            field = value;
            StartTime();
        }
    }

    /// <summary>Shows a text, at most four lines of it.</summary>
    /// <param name="owner">The window, or a visual in it. The message stays when the visual goes away.</param>
    /// <param name="text">The text.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static Toast Show(Visual owner, string text) => Show(owner, text, action: null);

    /// <summary>Shows a text, at most four lines of it, with a button, such as one that undoes what has ended.</summary>
    /// <param name="owner">The window, or a visual in it. The message stays when the visual goes away.</param>
    /// <param name="text">The text.</param>
    /// <param name="action">The command of the button, or <see langword="null"/>. The button shows its keys too. The message closes when the command has run, also with its keys.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> or <paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static Toast Show(Visual owner, string text, Command? action)
    {
        ArgumentNullException.ThrowIfNull(text);

        // The text can hold a name of any length, and the button must stay in the window.
        return Show(owner, new TextBlock(text) { MaxWidth = 420, MaxLines = 4 }, action);
    }

    /// <summary>Shows something else than a text alone, such as a <see cref="Lamp"/> with its word.</summary>
    /// <param name="owner">The window, or a visual in it. The message stays when the visual goes away.</param>
    /// <param name="content">What it says.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, the content is in a visual already, or this is not the UI thread.</exception>
    public static Toast Show(Visual owner, Visual content) => Show(owner, content, action: null);

    /// <summary>Shows something else than a text alone, with a button.</summary>
    /// <param name="owner">The window, or a visual in it. The message stays when the visual goes away.</param>
    /// <param name="content">What it says.</param>
    /// <param name="action">The command of the button, or <see langword="null"/>. The button shows its keys too. The message closes when the command has run, also with its keys.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> or <paramref name="content"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, the content is in a visual already, or this is not the UI thread.</exception>
    public static Toast Show(Visual owner, Visual content, Command? action)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(content);
        owner.VerifyAccess();
        if (owner.SystemWindow is not { Application: { } application } window)
        {
            throw new InvalidOperationException($"{owner} is not in a window.");
        }

        var keys = action is { Gesture.IsEmpty: false } ? action.Gesture.ToString(application.KeyboardStyle, UIStrings.Of(owner)) : null;
        var panel = new ToastPanel(content, action, keys, isSecret: Secrets.Find(owner) is not null);
        if (FindLayer(window) is { } layer)
        {
            // The newest one is next to the edge.
            var stack = (VStack)layer.Content;
            MakeRoom(window, stack, window.ControlMotions.Open);
            stack.Add(panel);
        }
        else
        {
            var stack = new VStack(panel) { Spacing = 8, Margin = new InsetsF64(16, 16, 16, 40) }.FocusScope(Input.FocusScope.Pane);
            layer = Layer.CreateToasts(stack);
            layer.Open(window);
        }

        var toast = new Toast(panel, layer);
        panel.Ended = toast.Close;
        if (toast.IsOpen)
        {
            panel.IsVisible(panel.IsAmongNewest);
            var seen = new SeenRun(panel, toast.OnSeen).Start();
            panel.Left = () =>
            {
                toast._timer.Stop();
                seen.Dispose();
            };
        }

        return toast;
    }

    /// <summary>Closes the message. It does nothing when this has closed already.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close()
    {
        _panel.VerifyAccess();
        if (!IsOpen)
        {
            return;
        }

        var stack = (VStack)_layer.Content;
        var window = _panel.SystemWindow!;
        if (stack.Children.Length > 1 && _panel.IsSelfOrAround(window.FocusedVisual))
        {
            // It goes to where the user was. When this has gone too, nobody has it, and not the next message.
            if (!_layer.GiveKeyboardBack())
            {
                window.SetFocus(null);
            }

            // Who hears of it can close messages too, also this one.
            if (!IsOpen)
            {
                return;
            }
        }

        if (stack.Children.Length == 1)
        {
            _layer.Close();
        }
        else
        {
            MakeRoom(window, stack, window.ControlMotions.Close);
            stack.Remove(_panel);
        }
    }

    // The new one is complete in the first frame, and comes up together with the others.
    private static void MakeRoom(Window window, VStack stack, Motion motion) => window.Motions.Room.Keep(stack.Children[0], motion, cuts: false);

    /// <summary>Sets what a screen reader says instead of the texts in the message, when these change all the time.</summary>
    internal void SetName(Func<string?> getName) => _panel.Name(getName);

    /// <summary>Finds the message in which a visual is.</summary>
    internal static ToastPanel? FindPanel(Visual? visual)
    {
        while (visual is not null and not ToastPanel)
        {
            visual = visual.Parent;
        }

        return visual as ToastPanel;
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

    // Nobody has read a hidden one, so its time begins when it is seen.
    private void OnSeen(bool isSeen)
    {
        _isSeen = isSeen;
        StartTime();
    }

    private void StartTime()
    {
        _timer.Stop();
        if (_isSeen && !StaysOpen && IsOpen)
        {
            _timer.Interval = s_time;
            _timer.Start();
        }
    }

    private void OnTime()
    {
        if (_panel.SystemWindow is { } window && (_panel.IsHovered || _panel.IsSelfOrAround(window.FocusedVisual) || window.IsBehindModalLayer(_panel)))
        {
            // The user reads it, or has to answer something else first.
            _timer.Interval = s_time / 2;
            _timer.Start();
            return;
        }

        Close();
    }
}
