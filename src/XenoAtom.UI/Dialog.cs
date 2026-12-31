// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>Asks the user something, and waits for the answer without blocking the UI thread.</summary>
/// <remarks>
/// <code>
/// var answer = await Dialog.AskAsync(window, "Save the changes?", DialogButton.Save, DialogButton.Discard, DialogButton.Cancel);
/// </code>
/// <para>
/// With an owner it stands above the window of the owner, and nothing behind it can be used. All menus and popups of the window close before. Without one it is a
/// window of its own, as large as its content.
/// </para>
/// <para>
/// The answer is always one of the buttons, and comes once. The first control of the content has the keyboard, or the safe button when there is none. Escape gives the
/// safe answer, and so does an owner that goes away.
/// </para>
/// </remarks>
public sealed class Dialog
{
    private readonly DialogButton[] _buttons;
    private readonly DialogButton _safe;
    private readonly DialogPanel _panel;

    private TaskCompletionSource<DialogButton>? _answer;
    private DialogButton? _chosen;
    private bool _isChosenByPerson;
    private Action? _close;

    // Takes the content out of what has shown it the last time.
    private Action? _release;

    /// <summary>Initializes a new instance of the <see cref="Dialog"/> class.</summary>
    /// <param name="title">The question, or what the dialog is for.</param>
    /// <param name="content">What is below the title, such as a form, or <see langword="null"/>. It stays in the dialog while this is closed.</param>
    /// <param name="buttons">The answers in their order. Without one there is <see cref="DialogButton.Ok"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="title"/> or a button is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Two buttons are equal. Or none has <see cref="DialogButton.IsSafe"/>, and there are several or the only one has a <see cref="DialogButton.Check"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="content"/> is in a visual already.</exception>
    public Dialog(string title, Visual? content, params ReadOnlySpan<DialogButton> buttons)
    {
        ArgumentNullException.ThrowIfNull(title);
        _buttons = buttons.IsEmpty ? [DialogButton.Ok] : buttons.ToArray();
        for (var i = 0; i < _buttons.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(_buttons[i], nameof(buttons));
            if (Array.IndexOf(_buttons, _buttons[i]) != i)
            {
                throw new ArgumentException($"The button \"{_buttons[i].Text}\" is there twice.", nameof(buttons));
            }
        }

        Title = title;
        _safe = Array.FindLast(_buttons, static button => button.IsSafe) ?? (_buttons is [{ Check: null } only] ? only
            : throw new ArgumentException($"No button is safe, so nobody knows what Escape means. Add {nameof(DialogButton)}.{nameof(DialogButton.Cancel)}, or set {nameof(DialogButton.IsSafe)} of the one with which nothing happens.", nameof(buttons)));
        _panel = new DialogPanel(title, content, _buttons, _safe, Choose);
        _panel.Left = End;
    }

    /// <summary>Gets the question.</summary>
    public string Title { get; }

    /// <summary>Gets whether it is open.</summary>
    public bool IsOpen => _answer is not null;

    /// <summary>
    /// Gets whether a person has given the last answer with one of the buttons or with Escape. It is <see langword="false"/> after a test, an agent or code, and when
    /// the dialog has closed because its owner has gone.
    /// </summary>
    public bool IsAnsweredByPerson { get; private set; }

    /// <summary>Asks a question.</summary>
    /// <param name="owner">The window, or a visual in it.</param>
    /// <param name="question">The question.</param>
    /// <param name="buttons">The answers in their order. Without one there is <see cref="DialogButton.Ok"/>.</param>
    /// <returns>The button that was chosen.</returns>
    /// <exception cref="ArgumentNullException">An argument or a button is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Two buttons are equal. Or none has <see cref="DialogButton.IsSafe"/>, and there are several or the only one has a <see cref="DialogButton.Check"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static Task<DialogButton> AskAsync(Visual owner, string question, params ReadOnlySpan<DialogButton> buttons)
        => new Dialog(question, content: null, buttons).ShowAsync(owner);

    /// <summary>Asks a question, and says more about it.</summary>
    /// <param name="owner">The window, or a visual in it.</param>
    /// <param name="question">The question.</param>
    /// <param name="details">What the user needs to know for the answer.</param>
    /// <param name="buttons">The answers in their order. Without one there is <see cref="DialogButton.Ok"/>.</param>
    /// <returns>The button that was chosen.</returns>
    /// <exception cref="ArgumentNullException">An argument or a button is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Two buttons are equal. Or none has <see cref="DialogButton.IsSafe"/>, and there are several or the only one has a <see cref="DialogButton.Check"/>.</exception>
    /// <exception cref="InvalidOperationException">The owner is not in a window, or this is not the UI thread.</exception>
    public static Task<DialogButton> AskAsync(Visual owner, string question, string details, params ReadOnlySpan<DialogButton> buttons)
    {
        ArgumentNullException.ThrowIfNull(details);
        return new Dialog(question, new TextBlock(details) { Color = ThemeColor.InkSoft, MaxWidth = 420 }, buttons).ShowAsync(owner);
    }

    /// <summary>Opens the dialog above a window.</summary>
    /// <param name="owner">The window, or a visual in it. When the visual goes away, the dialog closes.</param>
    /// <returns>The button that was chosen.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The dialog is open already, the owner is not in a window, or this is not the UI thread.</exception>
    public Task<DialogButton> ShowAsync(Visual owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        owner.VerifyAccess();
        VerifyIsClosed();

        // After a menu has closed, nobody knows any more that it was the one of a secret.
        var isOfSecret = Secrets.Find(owner) is not null;

        // What was opened in a menu goes away with it, so the dialog belongs to the owner of the menu.
        for (var visual = owner; visual is not null; visual = visual.Parent)
        {
            if (visual is Layer { IsModal: false, Parent: { } around })
            {
                owner = around;
            }
        }

        // One with a window of its own would lie over the dialog.
        owner.SystemWindow?.CloseFloats();

        // Who hears that a menu has closed can open this dialog too.
        VerifyIsClosed();
        var answer = Begin();
        var plate = new FloatPlate(_panel);
        _release = () => plate.Content = null;
        return Show(answer, () => Layer.OpenDialog(Title, plate, owner, isOfSecret, layer => _close = layer.Close));
    }

    /// <summary>Opens the dialog as a window of its own, as large as its content. The other windows can still be used.</summary>
    /// <returns>The button that was chosen.</returns>
    /// <exception cref="InvalidOperationException">The dialog is open already, or this is not the UI thread of an application.</exception>
    public Task<DialogButton> ShowAsync()
    {
        var application = Application.Current;
        VerifyIsClosed();
        var answer = Begin();
        var window = new Window(Title) { SizeToContent = true, Content = _panel };
        (_close, _release) = (window.Close, () => window.Content = null);
        return Show(answer, () => application.Show(window));
    }

    /// <summary>Gives an answer from code, such as after a double click in the content. It does nothing while the dialog is closed.</summary>
    /// <param name="button">One of the buttons.</param>
    /// <exception cref="ArgumentNullException"><paramref name="button"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The dialog has no such button.</exception>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Answer(DialogButton button)
    {
        ArgumentNullException.ThrowIfNull(button);
        if (Array.IndexOf(_buttons, button) < 0)
        {
            throw new ArgumentException($"The dialog has no button \"{button.Text}\".", nameof(button));
        }

        Choose(button, isPerson: false);
    }

    /// <summary>Closes the dialog with the safe answer. It does nothing while the dialog is closed.</summary>
    /// <exception cref="InvalidOperationException">This is not the UI thread.</exception>
    public void Close() => Choose(_safe, isPerson: false);

    private void Choose(DialogButton button, bool isPerson)
    {
        _panel.VerifyAccess();
        if (_close is { } close && _chosen is null)
        {
            (_chosen, _isChosenByPerson) = (button, isPerson);
            close();
        }
    }

    private void VerifyIsClosed()
    {
        if (IsOpen)
        {
            throw new InvalidOperationException("The dialog is open already.");
        }
    }

    private TaskCompletionSource<DialogButton> Begin()
    {
        _release?.Invoke();
        (_release, _chosen, _isChosenByPerson, IsAnsweredByPerson) = (null, null, false, false);

        return _answer = new TaskCompletionSource<DialogButton>();
    }

    private Task<DialogButton> Show(TaskCompletionSource<DialogButton> answer, Action open)
    {
        try
        {
            open();
            if (ReferenceEquals(answer, _answer))
            {
                _panel.TakeKeyboard();
            }
        }
        catch when (ReferenceEquals(answer, _answer))
        {
            // Nobody waits for this answer. When it has closed and is open again meanwhile, that one stays.
            var (close, release) = (_close, _release);
            (_answer, _close, _release) = (null, null, null);
            try
            {
                close?.Invoke();
                release?.Invoke();
            }
            catch
            {
                // The first error says what has happened.
            }

            throw;
        }

        return answer.Task;
    }

    /// <summary>The content has left the window, whatever the reason is.</summary>
    private void End()
    {
        if (_answer is not { } answer)
        {
            return;
        }

        (_answer, _close) = (null, null);
        var release = _release;
        var (chosen, isPerson) = (_chosen ?? _safe, _isChosenByPerson);
        if (SynchronizationContext.Current is { } loop)
        {
            // Who waits goes on when the dialog has gone and the keyboard is back. This also works while the application ends: see UILoop.RunLast.
            loop.Post(_ => Tell(), null);
            return;
        }

        Tell();

        void Tell()
        {
            // The dialog can be open again, with another answer. Who waits for this one goes on at once, and reads who has given it.
            IsAnsweredByPerson = isPerson;
            try
            {
                if (ReferenceEquals(release, _release))
                {
                    // A dialog that is kept for later does not keep its last window.
                    _release = null;
                    release?.Invoke();
                }
            }
            finally
            {
                answer.TrySetResult(chosen);
            }
        }
    }
}
