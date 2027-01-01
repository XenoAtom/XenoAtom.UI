// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Sdl;

/// <summary>The part for a window that goes with the pointer while the user holds a button.</summary>
internal sealed partial class SdlWindow
{
    // Where it was when the user took it, in the coordinates of SDL.
    private (int X, int Y)? _taken;
    private bool _isFaded;

    // It was opened in the hand, and gets the keyboard only after it.
    private bool _refusesKeyboard;

    /// <summary>Gets whether the user holds the window.</summary>
    public bool IsHeld => _request.Grip is not null && !IsPopup && _platform.KnowsPlaces;

    /// <summary>Does what the application says of the hand that holds the window.</summary>
    private void UpdateGrip()
    {
        var isUnseen = IsHeld && _request.Grip is { IsUnseen: true };
        if (isUnseen != _isFaded)
        {
            // It is not hidden: with X11 the pointer would be free then, and the moves would go to whatever is below it.
            _isFaded = isUnseen;
            SDL_SetWindowOpacity(_handle, isUnseen ? 0 : 1);
        }

        if (!IsHeld)
        {
            FieldHelper.Clear(ref _taken);
            AcceptKeyboard();
        }
        else if (_request.Grip is { IsCanceled: true })
        {
            if (_taken is var (x, y))
            {
                SDL_SetWindowPosition(_handle, x, y);
            }
        }
        else
        {
            _taken ??= GetOrigin();
            FollowPointer();
        }
    }

    /// <summary>Brings a window that the user holds to the pointer: to where it is now, and not to where an event has seen it.</summary>
    public void FollowPointer()
    {
        if (IsHeld && _request.Grip is { IsCanceled: false } grip)
        {
            var units = UnitsPerPoint;
            SDL_GetGlobalMouseState(out var x, out var y);
            SDL_SetWindowPosition(_handle, (int)Math.Round(x - (grip.Place.X / units)), (int)Math.Round(y - (grip.Place.Y / units)));
        }
    }

    /// <summary>From now on the window can get the keyboard.</summary>
    private void AcceptKeyboard()
    {
        if (_refusesKeyboard)
        {
            _refusesKeyboard = false;
            SDL_SetWindowFocusable(_handle, true);
        }
    }

    /// <summary>Shows a window. One that the user holds comes to the front and leaves the keyboard where it is: SDL would let the pointer go together with the keyboard.</summary>
    private void ShowNative()
    {
        if (!IsHeld)
        {
            SdlException.Check(SDL_ShowWindow(_handle));
            return;
        }

        // Many window managers do not ask what SDL says with the hints. A window without a keyboard is what all of them know.
        _refusesKeyboard = true;
        SDL_SetWindowFocusable(_handle, false);
        SDL_SetHint(SDL_HINT_WINDOW_ACTIVATE_WHEN_SHOWN, "0"u8);
        SDL_SetHint(SDL_HINT_WINDOW_ACTIVATE_WHEN_RAISED, "0"u8);
        try
        {
            SdlException.Check(SDL_ShowWindow(_handle));
            SDL_RaiseWindow(_handle);
        }
        finally
        {
            SDL_ResetHint(SDL_HINT_WINDOW_ACTIVATE_WHEN_SHOWN);
            SDL_ResetHint(SDL_HINT_WINDOW_ACTIVATE_WHEN_RAISED);
        }

        // The system can have chosen another place for a new window, and the hand has gone on.
        FollowPointer();
    }
}
