// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI;

// The text that the keyboard and an input method write. The window looks after a composition itself, so no field can get it wrong: a text in work ends with the
// focus, no key reaches a command meanwhile, and what the input method still sends for a field that has lost the keyboard is for nobody.
public partial class Window
{
    // Whether the visual with the keyboard shows a text in work.
    private bool _isComposing;

    // The last session in which a text in work ended without a result, or -1. The input method can still send the result, which is for nobody.
    private int _endedComposition = -1;

    /// <summary>Handles a text of the window system, and tells the logs that there is one. They do not get to know the text.</summary>
    /// <param name="input">The text.</param>
    /// <param name="session">The <see cref="WindowView.TextSession"/> in which it was written.</param>
    internal void HandleText(in TextInputEvent input, int session)
    {
        var application = Application!;
        application.Changes?.BeginText(this);
        Frames?.BeginInput(kind: null, input.Time);
        var actedAt = PersonActedAt;
        PersonActedAt = input.IsFromProgram ? null : input.Time;
        try
        {
            // The focus can have been hidden since the last frame. This ends its text in work, so it comes before the question whose text this is.
            ReleaseHidden();
            FocusNeighbor();
            if (session == View!.TextSession || !IsOfOldComposition(input, session))
            {
                Dispatch(input);
            }
        }
        finally
        {
            PersonActedAt = actedAt;
            Frames?.EndInput();
            application.Changes?.EndInput();
        }
    }

    /// <summary>Handles a text that is written now.</summary>
    internal void HandleText(in TextInputEvent input) => HandleText(input, View!.TextSession);

    /// <summary>Gives a text to the visual with the keyboard.</summary>
    private void Dispatch(in TextInputEvent input)
    {
        if (_isKeyUsed && !_isComposing && input.Kind == TextInputEventKind.Commit)
        {
            // The key with this character has done something else.
            return;
        }

        if (_focused is { IsEffectivelyEnabled: true } focused && GetModalWindow() is null)
        {
            _isComposing = input.Kind switch
            {
                TextInputEventKind.Composition => input.Text.Length > 0,
                TextInputEventKind.Delete => _isComposing,
                _ => false,
            };
            HideTooltip();
            focused.OnTextInput(input);
        }
    }

    /// <summary>Ends a text in work without a result. The input method begins again, for the visual that has the keyboard in the next frame.</summary>
    /// <param name="visual">The visual that shows it, or <see langword="null"/> for the one with the keyboard.</param>
    internal void EndComposition(Visual? visual = null)
    {
        if (View is not { } view)
        {
            _isComposing = false;
            return;
        }

        // The next frame tells the platform where the text goes now.
        Application!.Loop.RequestFrame();
        if (_isComposing)
        {
            _endedComposition = view.TextSession;
        }

        if (view.TakesText)
        {
            view.TextSession++;
        }

        if (_isComposing)
        {
            _isComposing = false;
            (visual ?? _focused)?.OnTextInput(new TextInputEvent { Kind = TextInputEventKind.Cancel, Time = ApplicationInfo.GetTime(Application.TimeProvider) });
        }
    }

    /// <summary>Tells the window system where the text goes. It is called after a frame, when everything has its place.</summary>
    private void UpdateTextInput()
    {
        if (View is not { } view)
        {
            return;
        }

        var request = !_isBlocked && _focused is { IsEffectivelyEnabled: true } focused ? focused.GetTextInput() : null;
        if (request is null && _isComposing)
        {
            // It cannot be used any more, and keeps the keyboard.
            EndComposition();
        }

        view.SetTextInput(request);
    }

    /// <summary>
    /// Ends what the other window has in work. Its input method can have sent the result already, and this window has another field, which may be no secret.
    /// </summary>
    private void EndCompositionOf(Window old)
    {
        _endedComposition = old._endedComposition;
        if (old._isComposing)
        {
            _endedComposition = View!.TextSession++;
        }
    }

    /// <summary>
    /// Gets whether a text from before the last <see cref="EndComposition"/> belongs to the composition that has ended. A letter that somebody has typed at once
    /// after Tab does not: it is for the next field.
    /// </summary>
    private bool IsOfOldComposition(in TextInputEvent input, int session)
    {
        switch (input.Kind)
        {
            case TextInputEventKind.Composition:
                // An empty one can come just before the result.
                _endedComposition = input.Text.Length > 0 ? session : _endedComposition;
                return true;
            case TextInputEventKind.Commit when session > _endedComposition:
                return false;
            case TextInputEventKind.Commit or TextInputEventKind.Cancel:
                _endedComposition = -1;
                return true;
            default:
                return true;
        }
    }
}
