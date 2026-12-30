// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;

namespace XenoAtom.UI.Sdl;

/// <summary>Finds the characters of the keys for which SDL gives no text, because the window did not take any yet.</summary>
internal struct EarlyKeys
{
    // The key that repeats without a text, or none.
    private SDL_Scancode _silent;

    /// <summary>Gets the character of a key, or 0 when SDL gives its text or it has none. It is called at the moment in which SDL makes the event.</summary>
    /// <param name="e">The key.</param>
    /// <param name="takesText">Whether the window takes texts at this moment.</param>
    /// <param name="keepsText">
    /// Whether SDL repeats a key with the text that it had when it went down. It does with Wayland: a key from before the window took texts repeats without one, until a
    /// modifier gives it a new text.
    /// </param>
    /// <param name="isMacOS">Whether this is macOS.</param>
    public Rune Find(in SDL_KeyboardEvent e, bool takesText, bool keepsText, bool isMacOS)
    {
        var isModifier = e.scancode is >= SDL_Scancode.SDL_SCANCODE_LCTRL and <= SDL_Scancode.SDL_SCANCODE_RGUI;
        if (!e.down)
        {
            _silent = isModifier || e.scancode == _silent ? default : _silent;
            return default;
        }

        if (!e.repeat)
        {
            _silent = keepsText && !takesText && !isModifier ? e.scancode : default;
        }

        return !takesText || (e.repeat && e.scancode == _silent && _silent != default) ? SdlKeys.GetCharacter(e, isMacOS) : default;
    }
}
