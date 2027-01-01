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

    // Whether there was one since the last key. What comes now can be its result, also when an empty text has ended it before.
    private bool _hasComposed;

    // The last session that was left with such a text, or -1. What the input method still sends for it is for nobody: it can be a part of a password.
    private int _endedComposition = -1;

    // Whether the last event was an empty text in work. On a Mac, the key that confirms a text comes directly after it, and then the result.
    private bool _isResultNext;

    // While a visual gives the keyboard and the text in work to another one, and the kind of text that the input method has begun with.
    private bool _isHandingOver;
    private (TextInputKind Kind, bool IsMultiline)? _handedOver;

    /// <summary>Handles a text of the window system, and tells the logs that there is one. They do not get to know the text.</summary>
    /// <param name="input">The text.</param>
    /// <param name="session">The <see cref="WindowView.TextSession"/> in which it was written.</param>
    /// <param name="writer">The only visual that may get it, or <see langword="null"/> for the one with the keyboard.</param>
    /// <returns><see langword="true"/> when a control accepted the text.</returns>
    internal bool HandleText(in TextInputEvent input, int session, Visual? writer = null)
    {
        var application = Application!;

        // The focus can have been hidden since the last frame. This ends its text in work, so it comes before the question whose text this is, and before the logs
        // ask whether the text is a secret.
        if (!SettleFocus() || (writer is not null && !ReferenceEquals(writer, _focused)) || (input.Target != 0 && input.Target != _focused?.Number))
        {
            return false;
        }

        application.Changes?.BeginText(this);
        Frames?.BeginInput(kind: null, input.Time, input.Time);
        var actedAt = PersonActedAt;
        PersonActedAt = input.IsFromProgram ? null : input.Time;
        var isHandled = false;
        try
        {
            if (session == View!.TextSession || !IsOfOldComposition(input, session))
            {
                isHandled = Dispatch(input);
            }

            _isResultNext = input is { Kind: TextInputEventKind.Composition, Text.Length: 0 };
        }
        finally
        {
            PersonActedAt = actedAt;
            Frames?.EndInput();
            application.Changes?.EndInput();
        }

        return isHandled;
    }

    /// <summary>Handles a text that is written now.</summary>
    internal void HandleText(in TextInputEvent input) => HandleText(input, View!.TextSession);

    /// <summary>Gives a text to the visual with the keyboard.</summary>
    private bool Dispatch(in TextInputEvent input)
    {
        if (_isKeyUsed && !_isComposing && input.Kind == TextInputEventKind.Commit)
        {
            // The key with this character has done something else.
            return false;
        }

        // Also when nobody takes it now: its result can come after the next one has got the keyboard.
        _hasComposed |= input is { Kind: TextInputEventKind.Composition, Text.Length: > 0 };
        if (_focused is { IsEffectivelyEnabled: true } focused && CanUse(focused))
        {
            var canAcceptText = focused.CanAcceptText || focused.GetTextInput() is not null;
            _isComposing = input.Kind switch
            {
                TextInputEventKind.Composition => input.Text.Length > 0,
                TextInputEventKind.Delete => _isComposing,
                _ => false,
            };
            HideTooltip();
            focused.OnTextInput(input);
            return canAcceptText;
        }

        return false;
    }

    /// <summary>Gets the visual that takes a letter now, or <see langword="null"/>. A field that has just come has no place yet, and so no request.</summary>
    private Visual? FindWriter()
        => !_isComposing && _focused is { IsEffectivelyEnabled: true } focused && CanUse(focused) && (focused.CanAcceptText || focused.GetTextInput() is not null) ? focused : null;

    /// <summary>
    /// Gives the keyboard to a visual that goes on with the text of the one that has it, such as the field that a cell gets with the first letter. The input method does not hear of it, so a text in work
    /// goes on in the new one.
    /// </summary>
    /// <param name="next">The visual, or one around it.</param>
    /// <returns>Whether it has the keyboard.</returns>
    internal bool HandTextOver(Visual next)
    {
        var request = _focused?.GetTextInput();
        _isHandingOver = true;
        bool hasKeyboard;
        try
        {
            hasKeyboard = next.FocusFirst();
        }
        finally
        {
            _isHandingOver = false;
        }

        if (!hasKeyboard || !next.IsSelfOrAround(_focused))
        {
            EndComposition();
            return false;
        }

        _handedOver = request is { } before ? (before.Kind, before.IsMultiline) : null;
        return true;
    }

    /// <summary>Gets whether a text that comes now can be the result of a text in work. Otherwise it is a letter of the keyboard.</summary>
    internal bool HasComposed => _hasComposed;

    /// <summary>
    /// A key has come that is not for the input method. The events are in order, so all of an earlier text in work was before it, and what comes next is a letter
    /// for the visual that has the keyboard now.
    /// </summary>
    /// <param name="isDown">Whether the key goes down.</param>
    private void EndResults(bool isDown)
    {
        if (isDown && !_isResultNext)
        {
            (_hasComposed, _endedComposition) = (false, -1);
        }

        _isResultNext = false;
    }

    /// <summary>Ends a text in work without a result. The input method begins again, for the visual that has the keyboard in the next frame.</summary>
    /// <param name="visual">The visual that shows it, or <see langword="null"/> for the one with the keyboard.</param>
    internal void EndComposition(Visual? visual = null)
    {
        if (_isHandingOver)
        {
            return;
        }

        if (View is not { } view)
        {
            _isComposing = false;
            return;
        }

        // The next frame tells the platform where the text goes now.
        Application!.Loop.RequestFrame();
        if (_hasComposed)
        {
            (_hasComposed, _endedComposition) = (false, view.TextSession);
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

        if (request is null && view.TakesText)
        {
            // What was written until now is not for the next visual that takes text.
            view.TextSession++;
        }

        if (_handedOver is var (kind, isMultiline))
        {
            if (request is { } next && (_isComposing || _hasComposed))
            {
                // With another kind of text the system would begin again, and lose what is in work.
                request = next with { Kind = kind, IsMultiline = isMultiline };
            }
            else
            {
                _handedOver = null;
            }
        }

        view.SetTextInput(request);
    }

    /// <summary>
    /// Ends what the other window has in work. Its input method can have sent the result already, and this window has another field, which may be no secret.
    /// </summary>
    private void EndCompositionOf(Window old)
    {
        var view = View!;
        (_endedComposition, _isResultNext) = (old._hasComposed ? view.TextSession : old._endedComposition, old._isResultNext);
        if (view.TakesText)
        {
            // Also without one: it can be on its way.
            view.TextSession++;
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
                // An empty one comes just before the result.
                _endedComposition = session;
                return true;
            case TextInputEventKind.Commit:
                return session <= _endedComposition;
            default:
                return true;
        }
    }
}
