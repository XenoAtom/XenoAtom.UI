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

    // The same for the input method of a session that has ended. Its result can still be on its way.
    private bool _isComposingForNobody;

    /// <summary>Handles a text of the window system, and tells the logs that there is one. They do not get to know the text.</summary>
    /// <param name="input">The text.</param>
    /// <param name="session">The <see cref="WindowView.TextSession"/> in which it was written.</param>
    internal void HandleText(in TextInputEvent input, int session)
    {
        if (session == View!.TextSession || !IsOfOldComposition(input))
        {
            HandleText(input);
        }
    }

    /// <summary>Handles a text of the window system, and tells the logs that there is one. They do not get to know the text.</summary>
    internal void HandleText(in TextInputEvent input)
    {
        var application = Application!;
        application.Changes?.BeginText(this);
        Frames?.BeginInput(kind: null, input.Time);
        var actedAt = PersonActedAt;
        PersonActedAt = input.IsFromProgram ? null : input.Time;
        try
        {
            Dispatch(input);
        }
        finally
        {
            PersonActedAt = actedAt;
            Frames?.EndInput();
            application.Changes?.EndInput();
        }
    }

    /// <summary>Gives a text to the visual with the keyboard.</summary>
    internal void Dispatch(in TextInputEvent input)
    {
        // It can have been hidden since the last frame.
        ReleaseHidden();
        FocusNeighbor();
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
        if (view.TakesText)
        {
            view.TextSession++;
        }

        if (_isComposing)
        {
            (_isComposing, _isComposingForNobody) = (false, true);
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

        var request = _focused is { IsEffectivelyEnabled: true } focused ? focused.GetTextInput() : null;
        if (request is null && _isComposing)
        {
            // It cannot be used any more, and keeps the keyboard.
            EndComposition();
        }

        view.SetTextInput(request);
    }

    /// <summary>
    /// Gets whether a text from before the last <see cref="EndComposition"/> belongs to the composition that has ended. A letter that somebody has typed at once
    /// after Tab does not: it is for the next field.
    /// </summary>
    private bool IsOfOldComposition(in TextInputEvent input)
    {
        switch (input.Kind)
        {
            case TextInputEventKind.Composition:
                _isComposingForNobody = input.Text.Length > 0;
                return true;
            case TextInputEventKind.Commit when !_isComposingForNobody:
                return false;
            case TextInputEventKind.Commit or TextInputEventKind.Cancel:
                _isComposingForNobody = false;
                return true;
            default:
                return true;
        }
    }
}
